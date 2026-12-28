using System.IO;
using System.Windows;
using System.Windows.Threading;
using Cove.Core.Contracts;
using Cove.Core.Events;
using Cove.Core.Modules;
using Cove.Core.Settings;
using Cove.Files;
using Cove.Files.Convert;
using Cove.Files.Jobs;
using Cove.Files.Sources;
using Cove.SystemModules.Quiet;
using Cove.SystemModules.Shortcuts;
using Cove.UI.Files;
using Cove.UI.Pill;
using H.NotifyIcon;
using Microsoft.Win32;
using Serilog;
using Wpf.Ui.Appearance;
#if DEBUG
using System.Windows.Input;
using Cove.UI.DevTools;
using Cove.UI.Kit.Gallery;
#endif

namespace Cove.App;

/// <summary>
/// Cove's entry point. Starts as a tray icon only: no main window and no taskbar button.
/// </summary>
public partial class App : Application
{
    // Shared by every copy of Cove. The GUID keeps it from clashing with another app called "Cove".
    private const string AppId = "Cove-99b2b746-87d8-442a-a7d4-cdd7a6077ca3";

    // One log file per day; a week is enough for a bug report without filling the disk.
    private const int LogFilesToKeep = 7;

    // Cancelling usually takes a moment; a job that hangs mustn't keep Cove from quitting.
    private static readonly TimeSpan JobStopLimit = TimeSpan.FromSeconds(3);

    // The files selected in the Explorer window in front, which the Files panel opens with (F-06).
    private readonly CurrentFileSource _fileSource = new();

    // Fields, not locals: both must live as long as the app. If the guard were garbage-collected,
    // its mutex would close and the next launch would wrongly think it was the first copy.
    private SingleInstanceGuard? _singleInstance;
    private TaskbarIcon? _trayIcon;
    private PillWindow? _pill;
    private PillController? _pillController;
    private FilesPanel? _filesPanel;
    private EventBus? _bus;
    private AlertQueue? _alertQueue;
    private RunningJobs? _runningJobs;
    private JsonSettingsStore? _settings;
    private ModuleLoader? _modules;
    private Win32HotKeyRegistrar? _hotKeys;
    private ShortcutService? _shortcuts;
    private bool _quitting;
#if DEBUG
    private DebugHotKey? _kitPanelShortcut;
#endif

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstance = new SingleInstanceGuard(AppId);
        if (!_singleInstance.IsFirstInstance)
        {
            // Cove is already running: ask that copy to open the Menu, then quit without showing anything.
            _singleInstance.SignalFirstInstance();
            Shutdown();
            return;
        }

        StartLogging();
        Log.Information("Cove started");

        // Match Windows' light or dark mode and accent colour before any window is created, and keep
        // matching it when the user switches.
        ApplicationThemeManager.ApplySystemTheme();
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

        _trayIcon = (TaskbarIcon)FindResource("TrayIcon");

        // false = leave Windows Efficiency Mode off. H.NotifyIcon turns it on by default, which drops
        // the whole process (and child processes such as ffmpeg) to idle priority.
        _trayIcon.ForceCreate(false);

        // The pill starts hidden: nothing is on screen until it's called or an event needs the user.
        _pill = new PillWindow();

        // WPF makes the first window an app creates its MainWindow, and WPF-UI restyles MainWindow's
        // background on every theme change, which paints the pill's see-through corners. The pill is
        // never a main window; the next real window (such as Settings) becomes MainWindow instead.
        MainWindow = null;
        _pillController = new PillController(_pill, CreatePanels());

        // Every event handler runs on the UI thread; the alert queue turns events that carry a
        // message into alerts on the pill.
        var uiThread = new DispatcherSynchronizationContext(Dispatcher);
        _bus = new EventBus(uiThread);
        _alertQueue = new AlertQueue(_bus, _pillController, uiThread);

        // The file engine. After the alert queue, which has to hear first that a job ended (RunningJobs).
        // A failed job's Retry goes through RunningJobs too, so the new try shows on the pill, can be
        // cancelled, and stops when Cove quits.
        var jobs = new JobService(_bus, CreateJobRunners(), retry: job => _runningJobs?.Start([job]));
        _runningJobs = new RunningJobs(jobs, _bus, _pillController);

        // Modules start from their saved on/off switches, once the pill and the alert queue can
        // take their events. One that fails is switched off and logged; the rest carry on (C-03).
        _settings = new JsonSettingsStore(JsonSettingsStore.DefaultFilePath, _bus);
        _modules = new ModuleLoader(CreateModules(_bus), _settings, _bus);
        StartModules(_modules);

        // Global shortcuts, with the user's own keys if they changed them. If another app already has
        // the keys, the service shows an alert.
        _hotKeys = new Win32HotKeyRegistrar();
        _shortcuts = new ShortcutService(_hotKeys, _settings, _bus);
        _shortcuts.Register("menu", DefaultShortcuts.Menu, ToggleMenu);
        _shortcuts.Register("files", DefaultShortcuts.Files, () => TogglePanel(FilesPanel.PanelId, _fileSource.GetCurrentFiles));
#if DEBUG
        AddTestAlertsMenuItem();

        // Opens the UI kit's panel, for teammates to copy from.
        _kitPanelShortcut = new DebugHotKey(
            ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift, Key.P, () => TogglePanel(KitPanel.PanelId));
#endif

        // The guard raises this on a thread-pool thread, so hop to the UI thread before doing anything.
        _singleInstance.ShowMenuRequested += (_, _) => Dispatcher.InvokeAsync(ShowMenu);
        _singleInstance.StartListening();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // Modules were already turned off by Quit (OnQuitClick). If Windows ends the session
        // instead, they end with the process.

        // Stop listening first, so a Menu request can't arrive halfway through shutting down.
        _singleInstance?.Dispose();

        // A static event: unsubscribing lets the app be cleaned up properly.
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;

        _shortcuts?.Dispose();
        _hotKeys?.Dispose();
#if DEBUG
        _kitPanelShortcut?.Dispose();
#endif

        // Stop alerts first, then close an open panel, so its module hears OnClosed.
        _alertQueue?.Dispose();
        _runningJobs?.Dispose();
        _pillController?.ClosePanel();
        _pill?.Close();

        // Removes the icon now; otherwise a "ghost" icon stays in the tray until the mouse passes over it.
        _trayIcon?.Dispose();

        // Writes any setting still waiting for its delayed save.
        _settings?.Dispose();

        Log.Information("Cove stopped");
        Log.CloseAndFlush();
        base.OnExit(e);
    }

    private void ShowMenu()
    {
        // TODO(C-12): open the Cove key Menu. Until then, the log line shows the request arrived.
        Log.Information("Menu requested by a second launch");
    }

    // Every module Cove runs. Now Playing (S-01) joins with its song alerts in S-06.
    private static IModule[] CreateModules(IEventBus bus) => [new FilesModule(bus), new QuietModule(bus)];

    // What the file engine can do so far. A card that adds an action adds its runner here (and in
    // Cove.Cli), and switches it on in the Files panel in CanDo, just below.
    private static IJobRunner[] CreateJobRunners() => [new ConvertJobRunner([new ImageConverter(), new MediaConverter()])];

    // Without ffmpeg every video would fail, and Retry could never help, so the panel doesn't offer them.
    // Looked up once: the panel asks about every file, each time something changes.
    private static readonly Lazy<bool> HasFfmpeg = new(() =>
    {
        var found = FfmpegLocator.Find() is not null;
        if (!found)
        {
            Log.Warning("ffmpeg wasn't found, so video and audio can't be converted (see tools/README.md)");
        }

        return found;
    });

    // Everything else is greyed out in the panel, or says "Can't convert".
    private static bool CanDo(JobKind action, FileKind kind) => (action, kind) switch
    {
        (JobKind.Convert, FileKind.Photo) => true,
        (JobKind.Convert, FileKind.Video or FileKind.Audio) => HasFfmpeg.Value,
        _ => false,
    };

    // async void: called once from OnStartup, so everything in it is caught and logged (CLAUDE.md 10.2).
    private static async void StartModules(ModuleLoader modules)
    {
        try
        {
            await modules.StartAsync();
        }
        catch (Exception ex)
        {
            Log.Error("Starting modules failed ({Error})", ex.GetType().Name);
            Log.Debug(ex, "Module start failure");
        }
    }

    // Cancels running jobs, so they delete their half-written files, then turns every module off (each
    // within the loader's time limit), so watchers, hooks and the mic are released before Cove exits.
    // async void: an event handler, so all errors are caught.
    private async void OnQuitClick(object sender, RoutedEventArgs e)
    {
        if (_quitting)
        {
            return;
        }

        _quitting = true;
        Log.Information("Quit chosen from the tray menu");
        try
        {
            if (_runningJobs is not null)
            {
                await _runningJobs.StopAsync(JobStopLimit);
            }

            if (_modules is not null)
            {
                await _modules.StopAsync();
            }
        }
        catch (Exception ex)
        {
            Log.Error("Stopping jobs or modules failed ({Error})", ex.GetType().Name);
            Log.Debug(ex, "Stop failure");
        }

        Shutdown();
    }

    // Switching Windows between light and dark arrives as a "General" preference change.
    private void OnUserPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category != UserPreferenceCategory.General)
        {
            return;
        }

        // SystemEvents may raise this off the UI thread; the theme has to change on it.
        Dispatcher.InvokeAsync(() => ApplicationThemeManager.ApplySystemTheme());
    }

    // TODO(C-12): add the panels of switched-on modules, following them as modules turn on and off.
    private IPanel[] CreatePanels()
    {
        // F-07: the drop zone follows the clipboard live, only while it shows.
        _filesPanel = new FilesPanel(RunJobs, CanDo, ExpandDrop, CopiedFiles.Watch);
#if DEBUG
        return [_filesPanel, new KitPanel()];
#else
        return [_filesPanel];
#endif
    }

    // The panel shrinks into the progress pill: started first, progress is ready to take its place.
    private void RunJobs(IReadOnlyList<Job> jobs)
    {
        _runningJobs?.Start(jobs);
        _pillController?.ClosePanel();
    }

    // F-08: a dropped folder adds its files. The setting is read at each drop, so a change applies at once.
    private IReadOnlyList<string> ExpandDrop(IReadOnlyList<string> paths) =>
        DroppedFiles.Expand(paths, _settings?.Get<FilesSettings>(FilesSettings.SectionId).IncludeSubfolders ?? false);

    // Ctrl+Alt+Space: opens the Menu, also in place of an open panel, or closes it. What Files opens with
    // is read first: afterwards its open list is gone, and Explorer is no longer in front.
    private void ToggleMenu()
    {
        if (_pillController?.State == PillState.Menu)
        {
            _pillController.CloseMenu();
        }
        else
        {
            _pillController?.OpenMenu(new Dictionary<string, object?>
            {
                [FilesPanel.PanelId] = _filesPanel?.FilesForMenu(_fileSource),
            });
        }
    }

    // What a panel's shortcut does: opens it, or closes whatever panel is open. The parameter is read
    // before the panel opens, because then Explorer is no longer in front.
    private void TogglePanel(string panelId, Func<object?>? readParameter = null)
    {
        if (_pillController is null)
        {
            return;
        }

        if (_pillController.State == PillState.Panel)
        {
            _pillController.ClosePanel();
        }
        else if (_pillController.State == PillState.Menu)
        {
            // The same as its tile: the Menu has the files that were read before it opened.
            _pillController.ChooseFromMenu(panelId);
        }
        else
        {
            _pillController.OpenPanel(panelId, readParameter?.Invoke());
        }
    }

#if DEBUG
    // TODO(C-12): remove the test alerts once real modules and the Menu show the pill. The delay
    // leaves time to click into another app first, to check that alerts don't take focus when they
    // appear (clicking the tray menu itself always does).
    private const string TestSource = "debug";
    private static readonly TimeSpan TestAlertDelay = TimeSpan.FromSeconds(3);

    private void AddTestAlertsMenuItem()
    {
        var item = new System.Windows.Controls.MenuItem { Header = "Show 10 test alerts in 3 s" };
        item.Click += (_, _) => RunAfter(TestAlertDelay, PublishTestAlerts);
        _trayIcon?.ContextMenu?.Items.Insert(0, item);
        _trayIcon?.ContextMenu?.Items.Insert(1, new System.Windows.Controls.Separator());
    }

    // C-11's done-when: ten mixed alerts at once. They show as six, the most important first: the mic, the
    // timer and the failure for 8 s each, then "Saved 2 files", "3 files downloaded" and the second song for
    // 4 s each. Retry opens the Files panel, to try a button (C-07).
    private void PublishTestAlerts()
    {
        if (_bus is null)
        {
            return;
        }

        var retry = new CoveAction("Retry", () =>
        {
            _pillController?.OpenPanel(FilesPanel.PanelId);
            return Task.CompletedTask;
        });
        CoveEvent[] burst =
        [
            new(CoveEventTypes.SongChanged, TestSource, AlertPriority.SongChanged, "Low Tide · Marlow Bay"),
            new(CoveEventTypes.FileArrived, TestSource, AlertPriority.DownloadFinished, "IMG_2041.heic downloaded"),
            TestSave("Essay.pdf"),
            new(CoveEventTypes.FileArrived, TestSource, AlertPriority.DownloadFinished, "IMG_2042.heic downloaded"),
            new(CoveEventTypes.TimerFinished, TestSource, AlertPriority.TimerFinished, "Focus done"),
            new(CoveEventTypes.SongChanged, TestSource, AlertPriority.SongChanged, "Night Drive · Marlow Bay"),
            new(JobEventTypes.Failed, TestSource, AlertPriority.JobFailed, "Couldn't convert notes.png") { Actions = [retry] },
            TestSave("photo.jpg"),
            new(CoveEventTypes.MicStateChanged, TestSource, AlertPriority.MicInUse, "Mic on · Discord"),
            new(CoveEventTypes.FileArrived, TestSource, AlertPriority.DownloadFinished, "IMG_2043.heic downloaded"),
        ];
        foreach (var alert in burst)
        {
            _bus.Publish(alert);
        }
    }

    // The alert queue counts a finished job's files from its result, so a test one needs a result too.
    private static CoveEvent TestSave(string fileName) =>
        new(
            JobEventTypes.Completed,
            TestSource,
            AlertPriority.JobCompleted,
            $"Saved {fileName}",
            new JobResult(Guid.NewGuid(), true, [fileName], null, null, null));

    private static void RunAfter(TimeSpan delay, Action action)
    {
        var timer = new DispatcherTimer { Interval = delay };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            action();
        };
        timer.Start();
    }
#endif

    private static void StartLogging()
    {
        string logFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Cove", "logs");

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                Path.Combine(logFolder, "cove-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: LogFilesToKeep)
            .CreateLogger();
    }
}
