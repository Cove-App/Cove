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
/// Screenshots publish straight away, with no alert: Windows' Snipping Tool already shows one.
/// </para>
/// </remarks>
public sealed class FilesModule : IModule
{
    /// <summary>This module's id, also the <see cref="CoveEvent.Source"/> of its events.</summary>
    public const string ModuleId = "files";

    private readonly IEventBus _bus;
    private readonly Func<(string Downloads, string Screenshots)> _findFolders;
    private readonly Func<string, FileArrivalKind, IArrivalSource?> _watch;
    private readonly object _lock = new();
    private IArrivalSource? _downloads;
    private IArrivalSource? _screenshots;
    private bool _on;

    /// <summary>Creates the module, watching the user's real Downloads and Screenshots folders.</summary>
    public FilesModule(IEventBus bus)
        : this(bus, () => (KnownFolders.FindDownloads(), KnownFolders.FindScreenshots()), WatchIfItExists)
    {
    }

    /// <summary>
    /// Creates the module with custom folders and watchers. Tests use this, so they need no real folders.
    /// </summary>
    /// <param name="bus">Where file arrivals are published.</param>
    /// <param name="findFolders">Finds the Downloads and Screenshots folders, each time the module is turned on.</param>
    /// <param name="watch">Starts watching a folder, or returns null if it can't be watched.</param>
    public FilesModule(
        IEventBus bus,
        Func<(string Downloads, string Screenshots)> findFolders,
        Func<string, FileArrivalKind, IArrivalSource?> watch)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(findFolders);
        ArgumentNullException.ThrowIfNull(watch);
        _bus = bus;
        _findFolders = findFolders;
        _watch = watch;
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

    // No alert: Windows' Snipping Tool already shows one. TODO(S-16): a per-event setting
    // (Alert / Peek only / Off), off by default.
    private void OnScreenshotArrived(object? sender, string path)
    {
        lock (_lock)
        {
            if (!_on)
            {
                return;
            }
        }

        Publish(path, FileArrivalKind.Screenshot, AlertPriority.ScreenshotSaved, message: null);
    }

    private void Publish(string path, FileArrivalKind kind, AlertPriority priority, string? message)
    {
        // Kind and extension only: file names stay out of logs below Debug (CLAUDE.md 10.3).
        // This line is what the card's done-when check looks for.
        Log.Information("{Kind} arrived ({Extension})", kind, Path.GetExtension(path));
        Log.Debug("{Kind} arrived: {Path}", kind, path);
        _bus.Publish(new CoveEvent(CoveEventTypes.FileArrived, ModuleId, priority, message, new FileArrival(path, kind)));
    }
}
