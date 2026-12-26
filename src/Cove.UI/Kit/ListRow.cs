using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace Cove.UI.Kit;

/// <summary>
/// One row in a panel: an icon, a title with an optional second line, and anything on the right (a
/// toggle, a button, a slider). The row itself can't be clicked; for rows to pick from, put them in a
/// ListBox with <c>RowListStyle</c>.
/// </summary>
public sealed class ListRow : ContentControl
{
    /// <summary>Identifies the <see cref="Glyph"/> property.</summary>
    public static readonly DependencyProperty GlyphProperty = DependencyProperty.Register(
        nameof(Glyph), typeof(string), typeof(ListRow), new PropertyMetadata(string.Empty));

    /// <summary>Identifies the <see cref="Icon"/> property.</summary>
    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(
        nameof(Icon), typeof(object), typeof(ListRow));

    /// <summary>Identifies the <see cref="Title"/> property.</summary>
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(ListRow), new PropertyMetadata(string.Empty));

    /// <summary>Identifies the <see cref="Subtitle"/> property.</summary>
    public static readonly DependencyProperty SubtitleProperty = DependencyProperty.Register(
        nameof(Subtitle), typeof(string), typeof(ListRow), new PropertyMetadata(string.Empty));

    /// <summary>Identifies the <see cref="ContentFills"/> property.</summary>
    public static readonly DependencyProperty ContentFillsProperty = DependencyProperty.Register(
        nameof(ContentFills), typeof(bool), typeof(ListRow), new PropertyMetadata(false));

    /// <summary>The icon at the start, from <see cref="Glyphs"/>. Use this or <see cref="Icon"/>.</summary>
    public string Glyph
    {
        get => (string)GetValue(GlyphProperty);
        set => SetValue(GlyphProperty, value);
    }

    /// <summary>An element at the start instead, such as a <see cref="RoundedImage"/> with an app's icon.</summary>
    public object? Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    /// <summary>The row's main text. Too long is cut with "…".</summary>
    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>A second, quieter line under the title. Leave it out for a one-line row.</summary>
    public string Subtitle
    {
        get => (string)GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }

    /// <summary>
    /// False (the default): the title takes the space and the content sits at the right. True: the
    /// title has a fixed width and the content takes the rest, like the Mixer's sliders.
    /// </summary>
    public bool ContentFills
    {
        get => (bool)GetValue(ContentFillsProperty);
        set => SetValue(ContentFillsProperty, value);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new RowPeer(this);

    // Screen readers skip text that's part of a control's template, so the row gives its text as its name.
    private sealed class RowPeer(ListRow owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override string GetClassNameCore() => nameof(ListRow);

        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;

        protected override string GetNameCore()
        {
            var name = base.GetNameCore();
            if (!string.IsNullOrEmpty(name))
            {
                return name;
            }

            var row = (ListRow)Owner;
            return string.IsNullOrEmpty(row.Subtitle) ? row.Title : $"{row.Title}, {row.Subtitle}";
        }
    }
}
