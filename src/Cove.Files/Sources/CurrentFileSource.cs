using System.IO;
using System.Runtime.InteropServices;
using Cove.Core.Contracts;
using Microsoft.CSharp.RuntimeBinder;
using Serilog;

namespace Cove.Files.Sources;

/// <summary>
/// The files the Files panel opens with: the files selected in the Explorer window (or on the desktop)
/// that was in front when the shortcut was pressed (card F-06). Any other app gives an empty list.
/// </summary>
/// <remarks>
/// Selected folders are skipped, as are items that aren't files on disk, such as "This PC" or a file
/// inside a zip (team decision, F-06). Copied files aren't used here: the Files panel's drop zone offers
/// them instead (<see cref="CopiedFiles"/>, team decision, F-07).
/// </remarks>
public sealed class CurrentFileSource : IFileSource
{
    private readonly Func<nint> _foregroundWindow;
    private readonly IExplorerSelection _explorer;
    private readonly Func<string, bool> _isFile;
    private readonly Func<ILogger> _log;

    /// <summary>Creates the source, reading the real Explorer windows and disk.</summary>
    public CurrentFileSource()
        // Serilog's logger is looked up at each use: this source can be made before the app sets it up.
        : this(ShellExplorerSelection.GetForegroundWindow, new ShellExplorerSelection(), File.Exists, () => Log.Logger)
    {
    }

    /// <summary>Creates the source with a custom window, Explorer and disk. Tests use this.</summary>
    /// <param name="foregroundWindow">Returns the handle of the window in front, or 0 if there is none.</param>
    /// <param name="explorer">Reads the selection in a window.</param>
    /// <param name="isFile">True if a path is a file that exists (not a folder).</param>
    /// <param name="log">Returns where to log, each time something is logged.</param>
    public CurrentFileSource(Func<nint> foregroundWindow, IExplorerSelection explorer, Func<string, bool> isFile, Func<ILogger> log)
    {
        ArgumentNullException.ThrowIfNull(foregroundWindow);
        ArgumentNullException.ThrowIfNull(explorer);
        ArgumentNullException.ThrowIfNull(isFile);
        ArgumentNullException.ThrowIfNull(log);
        _foregroundWindow = foregroundWindow;
        _explorer = explorer;
        _isFile = isFile;
        _log = log;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> GetCurrentFiles()
    {
        // Read straight away: once Cove's panel takes focus, Explorer is no longer in front.
        var window = _foregroundWindow();
        if (window == 0)
        {
            return [];
        }

        IReadOnlyList<string> selected;
        try
        {
            selected = _explorer.GetSelectedPaths(window);
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or RuntimeBinderException)
        {
            // The contract never throws: no files is the right answer when the Shell can't be read.
            _log().Warning(ex, "Couldn't read the Explorer selection");
            return [];
        }

        // Explorer can list the same file twice (e.g. two tabs on one folder); keep Explorer's order.
        var files = selected
            .Where(path => !string.IsNullOrWhiteSpace(path) && _isFile(path))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        // A count only: file names stay out of logs below Debug (CLAUDE.md 10.3).
        _log().Information("Explorer selection: {Count} files", files.Count);
        return files;
    }
}
