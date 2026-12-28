using Cove.Core.Contracts;

namespace Cove.UI.Files;

/// <summary>
/// The Files panel (SPEC.md §9): convert, compress, upload or copy text from files. Open it with a
/// list of full paths to load those files, a <see cref="FilesPanelRequest"/> to also pick the action,
/// or nothing to start empty.
/// </summary>
/// <param name="run">Starts the jobs the user asked for and closes the panel, as <see cref="RunningJobs"/> takes over.</param>
/// <param name="canDo">Whether the file engine can do an action with a kind of file yet; the rest is greyed out.</param>
/// <param name="expandDrop">Turns dropped or pasted files and folders into the files to add (F-08).</param>
/// <param name="watchCopiedFiles">
/// Reports the copied files and folders now and as they change, until disposed. It only runs while the
/// drop zone is showing. The app passes the File engine's clipboard listener (F-07); left out, no
/// copied files are offered.
/// </param>
public sealed class FilesPanel(
    Action<IReadOnlyList<Job>> run,
    Func<JobKind, FileKind, bool> canDo,
    Func<IReadOnlyList<string>, IReadOnlyList<string>>? expandDrop = null,
    Func<Action<IReadOnlyList<string>>, IDisposable>? watchCopiedFiles = null) : IPanel
{
    /// <summary>The panel's id, for <see cref="IPanelHost.OpenPanel"/>.</summary>
    public const string PanelId = "files";

    // The open panel's state; each opening starts afresh.
    private FilesPanelViewModel? _open;

    public string Id => PanelId;

    public string Title => "Files";

    public char MenuLetter => 'D';

    // The strip is a quick choice, like the Menu. The later steps wait for files to be dragged in
    // from another window, so they stay.
    public bool ClosesOnOutsideClick => _open is null or { Step: FilesStep.Actions };

    /// <summary>
    /// What the panel opens with if the user picks it in the Menu: the files it already has, if it's open
    /// with any, so going by way of the Menu doesn't lose the list. Only otherwise the files selected in
    /// Explorer. Call this before the Menu opens, since that closes the panel and takes focus.
    /// </summary>
    /// <param name="selection">Reads the files selected in Explorer. Null leaves Explorer out.</param>
    public IReadOnlyList<string> FilesForMenu(IFileSource? selection) =>
        _open is { Files.Count: > 0 } open
            ? open.Files.Select(file => file.FullPath).ToList()
            : selection?.GetCurrentFiles() ?? [];

    public object CreateView()
    {
        _open = new FilesPanelViewModel(run, null, expandDrop, canDo, watchCopiedFiles);
        return new FilesPanelView { DataContext = _open };
    }

    public void OnOpened(object? parameter)
    {
        if (parameter is IReadOnlyList<string> paths)
        {
            _open?.AddFilesCommand.Execute(paths);
        }
        else if (parameter is FilesPanelRequest request)
        {
            // The files first, so choosing the action goes straight to its options.
            _open?.AddFilesCommand.Execute(request.Paths);
            _open?.ChooseActionCommand.Execute(request.Action);
        }
    }

    public void OnClosed()
    {
        _open?.Dispose();
        _open = null;
    }
}
