using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Cove.Core.Contracts;

namespace Cove.UI.Files;

/// <summary>
/// The Files panel's logic (card C-09): pick an action, add files, choose its options, run. It only
/// describes the work as <see cref="Job"/>s; it never opens or changes a file.
/// </summary>
/// <remarks>
/// Files the action can't work on stay in the list, say why, and are left out of the job. Files are
/// kept when the user goes back to pick another action.
/// </remarks>
public sealed partial class FilesPanelViewModel : ObservableObject
{
    /// <summary>A job's option for the format to convert to, as <see cref="Job.Options"/> documents it.</summary>
    public const string FormatOption = "format";

    /// <summary>A job's option for the size to compress under, in MB, as <see cref="Job.Options"/> documents it.</summary>
    public const string TargetMbOption = "targetMb";

    // The engine aims about 5% under the target, to be sure it fits (CLAUDE.md 11.3).
    private const double ExpectedShareOfTarget = 0.95;

    private readonly Action<IReadOnlyList<Job>> _run;
    private readonly Func<string, long?> _readSize;
    private readonly Func<IReadOnlyList<string>, IReadOnlyList<string>> _expandDrop;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    [NotifyCanExecuteChangedFor(nameof(BackCommand), nameof(RunCommand))]
    private FilesStep _step = FilesStep.Actions;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(ActionName))]
    private JobKind _action = JobKind.Convert;

    // Why the action has nothing to work on, shown in place of its options; null when it has.
    [ObservableProperty]
    private string? _problem;

    /// <param name="run">Starts the jobs the user asked for: more than one when kinds of files are mixed.</param>
    /// <param name="readSize">Reads a file's size, off the UI thread. Tests and fake files pass their own.</param>
    /// <param name="expandDrop">
    /// Turns dropped paths into the files to add, off the UI thread; the app passes the File engine's rules
    /// (F-08). Left out, dropped files are kept and folders are left out.
    /// </param>
    public FilesPanelViewModel(
        Action<IReadOnlyList<Job>> run,
        Func<string, long?>? readSize = null,
        Func<IReadOnlyList<string>, IReadOnlyList<string>>? expandDrop = null)
    {
        ArgumentNullException.ThrowIfNull(run);
        _run = run;
        _readSize = readSize ?? FileSizes.Read;
        _expandDrop = expandDrop ?? (paths => paths.Where(File.Exists).ToList());
        Convert.Changed += (_, _) => Refresh();
        Compress.Changed += (_, _) => Refresh();
    }

    public ObservableCollection<FileItem> Files { get; } = new();

    /// <summary>The formats for Convert.</summary>
    public ConvertChoices Convert { get; } = new();

    /// <summary>The sizes for Compress.</summary>
    public CompressChoices Compress { get; } = new();

    /// <summary>The action's name, also the main button's text.</summary>
    public string ActionName => FileActions.NameOf(Action);

    /// <summary>The step's title: "Convert", then "Convert 3 files".</summary>
    public string Title => Step switch
    {
        FilesStep.Actions => "Files",
        FilesStep.DropZone => ActionName,
        _ => $"{(Action == JobKind.CopyText ? "Copy text from" : ActionName)} {Files.Count} {(Files.Count == 1 ? "file" : "files")}",
    };

    private bool CanGoBack => Step != FilesStep.Actions;

    private bool CanRun =>
        Step == FilesStep.Files
        && Files.Any(file => !file.IsSkipped)
        && (Action != JobKind.Compress || Compress.TargetMb is not null);

    // With files already here, only offer what works for at least one of them.
    private bool CanChooseAction(JobKind action) =>
        Files.Count == 0 || Files.Any(file => FileActions.Supports(action, file.Kind));

    [RelayCommand(CanExecute = nameof(CanChooseAction))]
    private void ChooseAction(JobKind action)
    {
        Action = action;
        Refresh();
        Step = Files.Count == 0 ? FilesStep.DropZone : FilesStep.Files;
    }

    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private void Back() => Step = FilesStep.Actions;

    // Several drops can overlap while sizes are still being read.
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task AddFilesAsync(IReadOnlyList<string> paths)
    {
        var added = paths
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(path => !Files.Any(file => string.Equals(file.FullPath, path, StringComparison.OrdinalIgnoreCase)))
            .Select(path => new FileItem(path))
            .ToList();
        if (added.Count == 0)
        {
            return;
        }

        foreach (var file in added)
        {
            Files.Add(file);
        }

        Refresh();
        if (Step == FilesStep.DropZone)
        {
            Step = FilesStep.Files;
        }

        // The rows show at once; sizes follow, since a network drive can be slow.
        var sizes = await Task.Run(() => added.ConvertAll(file => _readSize(file.FullPath)));
        for (var i = 0; i < added.Count; i++)
        {
            added[i].Size = sizes[i];
        }

        Refresh();
    }

    // A dropped folder becomes the files inside it, by the File engine's rules (F-08).
    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task AddDroppedFilesAsync(IReadOnlyList<string> paths) =>
        await AddFilesAsync(await Task.Run(() => _expandDrop(paths)));

    // Takes the file off the list only; the file itself is never touched.
    [RelayCommand]
    private void RemoveFile(FileItem file)
    {
        Files.Remove(file);
        Refresh();
        if (Files.Count == 0 && Step == FilesStep.Files)
        {
            Step = FilesStep.DropZone;
        }
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private void Run() => _run(BuildJobs());

    private List<Job> BuildJobs()
    {
        var files = Files.Where(file => !file.IsSkipped).ToList();
        return Action switch
        {
            // A job has one format, so each kind of file gets its own job.
            JobKind.Convert => files
                .GroupBy(file => file.Kind)
                .Select(group => NewJob(group, FormatOption, Convert.FormatFor(group.Key)?.Format))
                .ToList(),
            JobKind.Compress => [NewJob(files, TargetMbOption, Compress.TargetMb?.ToString("0.###", CultureInfo.InvariantCulture))],
            _ => [NewJob(files)],
        };
    }

    private Job NewJob(IEnumerable<FileItem> files, string? option = null, string? value = null)
    {
        var options = new Dictionary<string, string>();
        if (option is not null && value is not null)
        {
            options[option] = value;
        }

        return new Job(Action, files.Select(file => file.FullPath).ToList(), options);
    }

    // Works out everything that depends on the files, the action and its options.
    private void Refresh()
    {
        Convert.Update(Files);
        Compress.Update(Files);
        foreach (var file in Files)
        {
            var reason = WhySkipped(file);
            file.IsSkipped = reason is not null;
            file.Details = reason ?? SizeText(file);
        }

        Problem = Files.Count == 0 || Files.Any(file => FileActions.Supports(Action, file.Kind)) ? null : Action switch
        {
            JobKind.CopyText => "Cove can't read text from these files",
            _ => $"Cove can't {ActionName.ToLowerInvariant()} these files",
        };

        OnPropertyChanged(nameof(Title));
        RunCommand.NotifyCanExecuteChanged();
        ChooseActionCommand.NotifyCanExecuteChanged();
    }

    private string? WhySkipped(FileItem file)
    {
        if (!FileActions.Supports(Action, file.Kind))
        {
            return Action == JobKind.CopyText ? "Can't read text" : $"Can't {ActionName.ToLowerInvariant()}";
        }

        if (Action == JobKind.Convert && Convert.FormatFor(file.Kind) is { } format && format.Format == file.Format)
        {
            return $"Already {format.Label}";
        }

        return Action == JobKind.Compress && TargetBytes is { } target && file.Size <= target
            ? $"Already under {Compress.TargetLabel}"
            : null;
    }

    // "3.2 MB", or what Compress should make of it: "61.4 MB → about 9.5 MB".
    private string SizeText(FileItem file)
    {
        if (file.Size is not { } size)
        {
            return string.Empty;
        }

        return Action == JobKind.Compress && TargetBytes is { } target
            ? $"{FileSizes.Format(size)} → about {FileSizes.Format(target * ExpectedShareOfTarget)}"
            : FileSizes.Format(size);
    }

    private double? TargetBytes => Compress.TargetMb * FileSizes.BytesPerMegabyte;
}
