using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Serilog;

namespace Cove.UI.Kit;

/// <summary>
/// A button that shows only an icon. Its <see cref="Label"/> is what screen readers say and what the
/// tooltip shows, because an icon alone says nothing to someone who can't see or recognise it.
/// </summary>
public sealed class IconButton : Button
{
    /// <summary>Identifies the <see cref="Glyph"/> property.</summary>
    public static readonly DependencyProperty GlyphProperty = DependencyProperty.Register(
        nameof(Glyph), typeof(string), typeof(IconButton), new PropertyMetadata(string.Empty));

    /// <summary>Identifies the <see cref="Label"/> property.</summary>
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label),
        typeof(string),
        typeof(IconButton),
        new PropertyMetadata(string.Empty, (button, e) => ((IconButton)button).OnLabelChanged((string?)e.NewValue)));

    public IconButton()
    {
        Loaded += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(Label))
            {
                Log.Warning("An icon button has no Label, so screen readers can't name it");
            }
        };
    }

    /// <summary>The icon, from <see cref="Glyphs"/>.</summary>
    public string Glyph
    {
        get => (string)GetValue(GlyphProperty);
        set => SetValue(GlyphProperty, value);
    }

    /// <summary>What the button does, in a word or two: "Pause", "Remove IMG_2041.heic". Always set it.</summary>
    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    private void OnLabelChanged(string? label)
    {
        AutomationProperties.SetName(this, label ?? string.Empty);
        ToolTip = string.IsNullOrWhiteSpace(label) ? null : label;
    }
}
