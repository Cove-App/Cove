using CommunityToolkit.Mvvm.ComponentModel;

namespace Cove.UI.Files;

/// <summary>One row of format buttons: "To" for one kind of file, or "Photos to" when kinds are mixed.</summary>
public sealed class FormatGroup : ObservableObject
{
    private FormatChoice _selected;

    internal FormatGroup(FileKind kind, string label, IReadOnlyList<FormatChoice> choices, FormatChoice selected)
    {
        Kind = kind;
        Label = label;
        Choices = choices;
        _selected = selected;
    }

    /// <summary>Raised when the user picks another format.</summary>
    internal event EventHandler? Picked;

    public FileKind Kind { get; }

    public string Label { get; }

    public IReadOnlyList<FormatChoice> Choices { get; }

    /// <summary>The picked format. One is always picked.</summary>
    public FormatChoice Selected
    {
        get => _selected;
        set
        {
            // A list being taken off screen sets this to null; keep the last choice.
            if (value is not null && SetProperty(ref _selected, value))
            {
                Picked?.Invoke(this, EventArgs.Empty);
            }
        }
    }
}
