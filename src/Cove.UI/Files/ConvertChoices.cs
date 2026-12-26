using CommunityToolkit.Mvvm.ComponentModel;

namespace Cove.UI.Files;

/// <summary>
/// The formats offered for the files in the panel: one row of buttons per kind of file, so a photo
/// and a video can be converted together (Lead, 2026-12-25).
/// </summary>
public sealed partial class ConvertChoices : ObservableObject
{
    // What the user picked for each kind, kept while files come and go.
    private readonly Dictionary<FileKind, FormatChoice> _picked = new();

    [ObservableProperty]
    private IReadOnlyList<FormatGroup> _groups = [];

    /// <summary>Raised when the user picks another format.</summary>
    internal event EventHandler? Changed;

    /// <summary>The format picked for a kind of file, or null if it can't be converted.</summary>
    public FormatChoice? FormatFor(FileKind kind) => Groups.FirstOrDefault(group => group.Kind == kind)?.Selected;

    /// <summary>Offers the formats that suit <paramref name="files"/>.</summary>
    internal void Update(IReadOnlyCollection<FileItem> files)
    {
        var kinds = files.Select(file => file.Kind).Distinct().Where(kind => FileActions.FormatsFor(kind).Count > 0).Order().ToList();
        var rows = kinds.ConvertAll(kind => (Kind: kind, Label: LabelFor(kind, kinds.Count), Choices: ChoicesFor(kind, files)));

        // Rebuilding the buttons would take keyboard focus off them, so only do it when they differ.
        if (rows.Count == Groups.Count
            && rows.Zip(Groups).All(pair => pair.First.Label == pair.Second.Label && pair.First.Choices.SequenceEqual(pair.Second.Choices)))
        {
            return;
        }

        foreach (var group in Groups)
        {
            group.Picked -= OnPicked;
        }

        Groups = rows.ConvertAll(row =>
        {
            var selected = _picked.TryGetValue(row.Kind, out var picked) && row.Choices.Contains(picked) ? picked : row.Choices[0];
            var group = new FormatGroup(row.Kind, row.Label, row.Choices, selected);
            group.Picked += OnPicked;
            return group;
        });
    }

    // A format every file of that kind already has isn't worth offering.
    private static List<FormatChoice> ChoicesFor(FileKind kind, IReadOnlyCollection<FileItem> files) =>
        FileActions.FormatsFor(kind)
            .Where(choice => files.Any(file => file.Kind == kind && file.Format != choice.Format))
            .ToList();

    private static string LabelFor(FileKind kind, int kindCount) => (kindCount, kind) switch
    {
        (1, _) => "To",
        (_, FileKind.Photo) => "Photos to",
        (_, FileKind.Video) => "Videos to",
        _ => "Audio to",
    };

    private void OnPicked(object? sender, EventArgs e)
    {
        if (sender is FormatGroup group)
        {
            _picked[group.Kind] = group.Selected;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
