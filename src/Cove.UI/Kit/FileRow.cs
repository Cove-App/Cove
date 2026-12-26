using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Cove.UI.Kit;

/// <summary>
/// One file in a panel (SPEC.md §9): its type's icon, its name, its size, and a button that takes it
/// off the list. It never touches the file itself.
/// </summary>
public sealed class FileRow : Control
{
    /// <summary>Identifies the <see cref="FileName"/> property.</summary>
    public static readonly DependencyProperty FileNameProperty = DependencyProperty.Register(
        nameof(FileName),
        typeof(string),
        typeof(FileRow),
        new PropertyMetadata(string.Empty, (row, _) => ((FileRow)row).Update()));

    /// <summary>Identifies the <see cref="Details"/> property.</summary>
    public static readonly DependencyProperty DetailsProperty = DependencyProperty.Register(
        nameof(Details),
        typeof(string),
        typeof(FileRow),
        new PropertyMetadata(string.Empty, (row, _) => ((FileRow)row).Update()));

    /// <summary>Identifies the <see cref="RemoveCommand"/> property.</summary>
    public static readonly DependencyProperty RemoveCommandProperty = DependencyProperty.Register(
        nameof(RemoveCommand), typeof(ICommand), typeof(FileRow));

    /// <summary>Identifies the <see cref="RemoveCommandParameter"/> property.</summary>
    public static readonly DependencyProperty RemoveCommandParameterProperty = DependencyProperty.Register(
        nameof(RemoveCommandParameter), typeof(object), typeof(FileRow));

    private static readonly DependencyPropertyKey GlyphPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(Glyph), typeof(string), typeof(FileRow), new PropertyMetadata(Glyphs.OtherFile));

    private static readonly DependencyPropertyKey SummaryPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(Summary), typeof(string), typeof(FileRow), new PropertyMetadata(string.Empty));

    private static readonly DependencyPropertyKey RemoveLabelPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(RemoveLabel), typeof(string), typeof(FileRow), new PropertyMetadata("Remove"));

    /// <summary>Identifies the <see cref="Glyph"/> property.</summary>
    public static readonly DependencyProperty GlyphProperty = GlyphPropertyKey.DependencyProperty;

    /// <summary>Identifies the <see cref="Summary"/> property.</summary>
    public static readonly DependencyProperty SummaryProperty = SummaryPropertyKey.DependencyProperty;

    /// <summary>Identifies the <see cref="RemoveLabel"/> property.</summary>
    public static readonly DependencyProperty RemoveLabelProperty = RemoveLabelPropertyKey.DependencyProperty;

    /// <summary>The file's name with its extension, without its folder: "IMG_2041.heic".</summary>
    public string FileName
    {
        get => (string)GetValue(FileNameProperty);
        set => SetValue(FileNameProperty, value);
    }

    /// <summary>What's shown at the right: a size ("3.2 MB"), or an estimate ("61.4 MB → about 9.6 MB").</summary>
    public string Details
    {
        get => (string)GetValue(DetailsProperty);
        set => SetValue(DetailsProperty, value);
    }

    /// <summary>Takes the file off the list. Without it there's no remove button.</summary>
    public ICommand? RemoveCommand
    {
        get => (ICommand?)GetValue(RemoveCommandProperty);
        set => SetValue(RemoveCommandProperty, value);
    }

    /// <summary>Passed to <see cref="RemoveCommand"/>, usually the item this row shows.</summary>
    public object? RemoveCommandParameter
    {
        get => GetValue(RemoveCommandParameterProperty);
        set => SetValue(RemoveCommandParameterProperty, value);
    }

    /// <summary>The icon for the file's type (<see cref="FileTypeGlyphs"/>).</summary>
    public string Glyph => (string)GetValue(GlyphProperty);

    /// <summary>What screen readers say for the row: "IMG_2041.heic, 3.2 MB".</summary>
    public string Summary => (string)GetValue(SummaryProperty);

    /// <summary>The remove button's name: "Remove IMG_2041.heic".</summary>
    public string RemoveLabel => (string)GetValue(RemoveLabelProperty);

    private void Update()
    {
        SetValue(GlyphPropertyKey, FileTypeGlyphs.For(FileName));
        SetValue(SummaryPropertyKey, string.IsNullOrEmpty(Details) ? FileName : $"{FileName}, {Details}");
        SetValue(RemoveLabelPropertyKey, $"Remove {FileName}".TrimEnd());
    }
}
