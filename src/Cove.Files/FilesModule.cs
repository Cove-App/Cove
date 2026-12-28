using System.IO;
using Cove.Core.Contracts;
using Cove.Files.Sources;
using Serilog;

namespace Cove.Files;

/// <summary>
/// The Files module, the design's "Files" card in Settings. For now it watches Downloads and
/// Screenshots and publishes <see cref="CoveEventTypes.FileArrived"/> for each new file (card S-03).
/// The Files panel, jobs and commands join it in later cards.
/// </summary>
/// <remarks>
/// <para>
/// Each download publishes its own event and alert straight away. The alert queue merges ones that arrive
/// close together into "3 files downloaded" (card C-11).
/// </para>
/// <para>
/// Screenshots alert too (card S-07), although Windows' Snipping Tool may show its own popup.
/// </para>
/// <para>
/// A download's alert offers an action only when Cove can do it. For now that's Convert, on HEIC photos.
/// </para>
/// </remarks>
public sealed class FilesModule : IModule
{
    /// <summary>This module's id, also the <see cref="CoveEvent.Source"/> of its events.</summary>
    public const string ModuleId = "files";

    private readonly IEventBus _bus;
    private readonly Func<(string Downloads, string Screenshots)> _findFolders;
    private readonly Func<string, FileArrivalKind, IArrivalSource?> _watch;
    private readonly Action<string>? _convert;
    private readonly object _lock = new();
    private IArrivalSource? _downloads;
    private IArrivalSource? _screenshots;
    private bool _on;

    /// <summary>Creates the module, watching the user's real Downloads and Screenshots folders.</summary>
    /// <param name="bus">Where file arrivals are published.</param>
    /// <param name="convert">
    /// Opens the Files panel to convert a file, given its full path. Runs on the UI thread. Left out,
    /// alerts have no Convert button.
    /// </param>
    public FilesModule(IEventBus bus, Action<string>? convert = null)
        : this(bus, () => (KnownFolders.FindDownloads(), KnownFolders.FindScreenshots()), WatchIfItExists, convert)
    {
    }

    /// <summary>
    /// Creates the module with custom folders and watchers. Tests use this, so they need no real folders.
    /// </summary>
    /// <param name="bus">Where file arrivals are published.</param>
    /// <param name="findFolders">Finds the Downloads and Screenshots folders, each time the module is turned on.</param>
    /// <param name="watch">Starts watching a folder, or returns null if it can't be watched.</param>
    /// <param name="convert">Opens the Files panel to convert a file; left out, there's no Convert button.</param>
    public FilesModule(
        IEventBus bus,
        Func<(string Downloads, string Screenshots)> findFolders,
        Func<string, FileArrivalKind, IArrivalSource?> watch,
        Action<string>? convert = null)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(findFolders);
        ArgumentNullException.ThrowIfNull(watch);
        _bus = bus;
        _findFolders = findFolders;
        _watch = watch;
        _convert = convert;
    }

    /// <inheritdoc />
    public string Id => ModuleId;

    /// <inheritdoc />
    public string DisplayName => "Files";

    /// <inheritdoc />
    public string Description => "Convert, compress, upload and pull text out of files.";

    /// <inheritdoc />
    public Task EnableAsync(CancellationToken cancellationToken)
    {
        // Looked up each time the module is turned on, in case a folder has moved.
        var (downloadsFolder, screenshotsFolder) = _findFolders();
        IArrivalSource? downloads = null;
        try
        {
            downloads = _watch(downloadsFolder, FileArrivalKind.Download);
            var screenshots = _watch(screenshotsFolder, FileArrivalKind.Screenshot);
            lock (_lock)
            {
                _on = true;
                _downloads = downloads;
                _screenshots = screenshots;
            }

            if (downloads is not null)
            {
                downloads.Arrived += OnDownloadArrived;
            }

            if (screenshots is not null)
            {
                screenshots.Arrived += OnScreenshotArrived;
            }
        }
        catch
        {
            // Didn't start: release what was made, then let the module loader log it and switch us off.
            downloads?.Dispose();
            throw;
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task DisableAsync()
    {
        IArrivalSource? downloads;
        IArrivalSource? screenshots;
        lock (_lock)
        {
            _on = false;
            downloads = _downloads;
            screenshots = _screenshots;
            _downloads = null;
            _screenshots = null;
        }

        if (downloads is not null)
        {
            downloads.Arrived -= OnDownloadArrived;
            downloads.Dispose();
        }

        if (screenshots is not null)
        {
            screenshots.Arrived -= OnScreenshotArrived;
            screenshots.Dispose();
        }

        return Task.CompletedTask;
    }

    private static IArrivalSource? WatchIfItExists(string folder, FileArrivalKind kind)
    {
        if (!Directory.Exists(folder))
        {
            // Windows creates Screenshots the first time Win+PrtScn is used; until then there's nothing to watch.
            Log.Information("The {Folder} folder doesn't exist, so it isn't watched", FolderName(kind));
            return null;
        }

        return new FolderWatcher(folder, new FileProbe());
    }

    private static string FolderName(FileArrivalKind kind) => kind == FileArrivalKind.Download ? "Downloads" : "Screenshots";

    // Raised on a background thread by the folder watcher.
    private void OnDownloadArrived(object? sender, string path)
    {
        lock (_lock)
        {
            if (!_on)
            {
                return;
            }
        }

        // The design's wording (SPEC.md §7).
        Publish(path, FileArrivalKind.Download, AlertPriority.DownloadFinished, $"{Path.GetFileName(path)} downloaded");
    }

    // TODO(F-14): a "Copy text" button. TODO(S-16): a per-event setting (Alert / Peek only / Off).
    private void OnScreenshotArrived(object? sender, string path)
    {
        lock (_lock)
        {
            if (!_on)
            {
                return;
            }
        }

        Publish(path, FileArrivalKind.Screenshot, AlertPriority.ScreenshotSaved, "Screenshot saved");
    }

    // The alert's button for a download, or none if Cove can't do anything with that type yet.
    // TODO(F-19): Convert to PDF for documents. TODO(F-11): Compress for videos over 25 MB.
    private IReadOnlyList<CoveAction> ActionsFor(string path, FileArrivalKind kind)
    {
        if (kind != FileArrivalKind.Download
            || _convert is not { } convert
            || !Path.GetExtension(path).Equals(".heic", StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        return
        [
            new CoveAction("Convert", () =>
            {
                convert(path);
                return Task.CompletedTask;
            }),
        ];
    }

    private void Publish(string path, FileArrivalKind kind, AlertPriority priority, string message)
    {
        // Kind and extension only: file names stay out of logs below Debug (CLAUDE.md 10.3).
        // This line is what the card's done-when check looks for.
        Log.Information("{Kind} arrived ({Extension})", kind, Path.GetExtension(path));
        Log.Debug("{Kind} arrived: {Path}", kind, path);
        _bus.Publish(new CoveEvent(CoveEventTypes.FileArrived, ModuleId, priority, message, new FileArrival(path, kind))
        {
            Actions = ActionsFor(path, kind),
        });
    }
}
