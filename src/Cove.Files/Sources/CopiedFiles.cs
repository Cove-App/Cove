using Serilog;

namespace Cove.Files.Sources;

/// <summary>
/// Reports the files and folders on the clipboard to the Files panel's drop zone, at once and each time
/// something new is copied, until disposed (card F-07). The panel only watches while the drop zone shows.
/// </summary>
/// <remarks>
/// Copied files are offered by the drop zone ("Paste 2 copied files"), never loaded by themselves, and
/// aren't part of <see cref="Cove.Core.Contracts.IFileSource"/> (team decision, F-07). It never throws:
/// when the clipboard can't be read, there are no copied files to offer.
/// </remarks>
public sealed class CopiedFiles : IDisposable
{
    /// <summary>How many times to try a busy clipboard before giving up.</summary>
    public const int Attempts = 3;

    /// <summary>
    /// The wait between tries. Apps hold the clipboard only while they put something on it, which takes
    /// a few milliseconds, so 3 tries 50 ms apart are plenty.
    /// </summary>
    public static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(50);

    private readonly IClipboardReader _clipboard;
    private readonly Func<TimeSpan, Task> _delay;
    private readonly Func<ILogger> _log;
    private readonly Action<IReadOnlyList<string>> _report;
    private readonly IDisposable _listening;

    // Counts the reads started; a read that is no longer the latest stops, so an old copy never
    // replaces a newer one. Only used on the thread the clipboard changes are reported on.
    private int _latestRead;
    private bool _disposed;

    /// <summary>
    /// Starts watching the Windows clipboard, for the Files panel's drop zone. Call it on the UI thread:
    /// <paramref name="report"/> runs there too.
    /// </summary>
    /// <param name="report">Gets the copied files and folders, or an empty list.</param>
    /// <returns>Dispose it to stop watching.</returns>
    public static IDisposable Watch(Action<IReadOnlyList<string>> report) =>
        // Serilog's logger is looked up at each use, as in CurrentFileSource.
        new CopiedFiles(new WindowsClipboardReader(), ClipboardListener.Listen, Task.Delay, () => Log.Logger, report);

    /// <summary>Starts watching, with a custom clipboard. Tests use this.</summary>
    /// <param name="clipboard">Reads what's on the clipboard.</param>
    /// <param name="listen">Calls its action each time the clipboard changes, until disposed.</param>
    /// <param name="delay">Waits between tries without blocking, like <see cref="Task.Delay(TimeSpan)"/>.</param>
    /// <param name="log">Returns where to log, each time something is logged.</param>
    /// <param name="report">Gets the copied files and folders, or an empty list.</param>
    public CopiedFiles(
        IClipboardReader clipboard,
        Func<Action, IDisposable> listen,
        Func<TimeSpan, Task> delay,
        Func<ILogger> log,
        Action<IReadOnlyList<string>> report)
    {
        ArgumentNullException.ThrowIfNull(clipboard);
        ArgumentNullException.ThrowIfNull(listen);
        ArgumentNullException.ThrowIfNull(delay);
        ArgumentNullException.ThrowIfNull(log);
        ArgumentNullException.ThrowIfNull(report);
        _clipboard = clipboard;
        _delay = delay;
        _log = log;
        _report = report;

        // Listen first, so something copied while the first read runs isn't missed.
        _listening = listen(OnClipboardChanged);
        OnClipboardChanged();
    }

    /// <summary>Stops watching. Nothing is reported after this.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _listening.Dispose();
    }

    // Returns at once (it may be called from a Windows message), and the read carries on by itself.
    private void OnClipboardChanged() => _ = ReadAndReportAsync(++_latestRead);

    private async Task ReadAndReportAsync(int read)
    {
        try
        {
            for (var attempt = 1; ; attempt++)
            {
                if (_disposed || read != _latestRead)
                {
                    return;
                }

                if (_clipboard.TryRead(out var paths))
                {
                    Report(paths);
                    return;
                }

                if (attempt == Attempts)
                {
                    _log().Warning("The clipboard stayed busy, so no copied files are offered");
                    Report([]);
                    return;
                }

                await _delay(RetryDelay);
            }
        }
        catch (Exception ex)
        {
            // Nobody awaits this read, so nothing else would see the error. The type only: the
            // message could name a copied file (CLAUDE.md 10.3).
            _log().Error("Couldn't check the copied files ({Error})", ex.GetType().Name);
        }
    }

    private void Report(IReadOnlyList<string> paths)
    {
        // Explorer can put the same file on the clipboard twice; keep its order.
        var files = paths
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        // A count only: file names stay out of logs below Debug, and this is Debug anyway.
        _log().Debug("Copied files: {Count}", files.Count);
        _report(files);
    }
}
