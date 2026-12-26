using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Cove.UI.Files;

/// <summary>The sizes offered for Compress: two presets and Custom (SPEC.md §9).</summary>
public sealed class CompressChoices : ObservableObject
{
    // A custom size outside this is most likely a slip, such as MB meant as KB.
    private const double SmallestCustomMb = 0.1;
    private const double LargestCustomMb = 10_000;

    private static readonly SizeChoice[] UsualSizes = [new("10 MB", 10), new("25 MB", 25), SizeChoice.Custom];

    // Most photos are already under 10 MB, so photos alone get a web size instead (card F-12).
    private static readonly SizeChoice[] PhotoSizes = [new("500 KB", 500.0 / 1024), new("25 MB", 25), SizeChoice.Custom];

    private IReadOnlyList<SizeChoice> _sizes = UsualSizes;
    private SizeChoice _selected = UsualSizes[0];
    private string _customText = string.Empty;

    /// <summary>Raised when the user picks another size or types one.</summary>
    internal event EventHandler? Changed;

    public IReadOnlyList<SizeChoice> Sizes
    {
        get => _sizes;
        private set => SetProperty(ref _sizes, value);
    }

    /// <summary>The picked size. One is always picked.</summary>
    public SizeChoice Selected
    {
        get => _selected;
        set
        {
            // A list being taken off screen sets this to null; keep the last choice.
            if (value is not null && SetProperty(ref _selected, value))
            {
                OnPropertyChanged(nameof(IsCustom));
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    /// <summary>Whether the user types the size.</summary>
    public bool IsCustom => Selected == SizeChoice.Custom;

    /// <summary>The typed size in MB, used while <see cref="IsCustom"/>.</summary>
    public string CustomText
    {
        get => _customText;
        set
        {
            if (SetProperty(ref _customText, value ?? string.Empty))
            {
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    /// <summary>The size to fit under in MB, or null while the typed one isn't a usable number.</summary>
    public double? TargetMb => IsCustom ? ParseCustom() : Selected.TargetMb;

    /// <summary>That size in words: "10 MB".</summary>
    public string TargetLabel => IsCustom && ParseCustom() is { } mb
        ? $"{mb.ToString("0.##", CultureInfo.CurrentCulture)} MB"
        : Selected.Label;

    /// <summary>Offers the sizes that suit <paramref name="files"/>.</summary>
    internal void Update(IReadOnlyCollection<FileItem> files)
    {
        var compressible = files.Where(file => file.Kind is FileKind.Photo or FileKind.Video).ToList();
        var sizes = compressible.Count > 0 && compressible.TrueForAll(file => file.Kind == FileKind.Photo) ? PhotoSizes : UsualSizes;
        if (ReferenceEquals(sizes, Sizes))
        {
            return;
        }

        _selected = sizes.Contains(_selected) ? _selected : sizes[0];
        Sizes = sizes;

        // The list on screen drops its selection when its items change, so say again what's picked,
        // even if it's the same as before.
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(IsCustom));
    }

    // Typed by the user, so "2,5" works where the comma is the decimal sign.
    private double? ParseCustom() =>
        double.TryParse(CustomText, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, CultureInfo.CurrentCulture, out var mb)
        && mb is >= SmallestCustomMb and <= LargestCustomMb
            ? mb
            : null;
}
