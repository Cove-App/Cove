using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Cove.UI.Kit;

/// <summary>
/// A tile with an icon, a word under it and the key that presses it: "Convert", 1 (SPEC.md §6, §9).
/// Put tiles in a <see cref="KeyTipStrip"/>, which listens for the keys.
/// </summary>
public sealed class KeyTipTile : Button
{
    /// <summary>Identifies the <see cref="Glyph"/> property.</summary>
    public static readonly DependencyProperty GlyphProperty = DependencyProperty.Register(
        nameof(Glyph), typeof(string), typeof(KeyTipTile), new PropertyMetadata(string.Empty));

    /// <summary>Identifies the <see cref="Label"/> property.</summary>
    public static readonly DependencyProperty LabelProperty = DependencyProperty.Register(
        nameof(Label),
        typeof(string),
        typeof(KeyTipTile),
        new PropertyMetadata(string.Empty, (tile, e) => AutomationProperties.SetName(tile, (string?)e.NewValue ?? string.Empty)));

    /// <summary>Identifies the <see cref="KeyTip"/> property.</summary>
    public static readonly DependencyProperty KeyTipProperty = DependencyProperty.Register(
        nameof(KeyTip),
        typeof(string),
        typeof(KeyTipTile),
        new PropertyMetadata(string.Empty, (tile, e) => AutomationProperties.SetAcceleratorKey(tile, (string?)e.NewValue ?? string.Empty)));

    /// <summary>The icon, from <see cref="Glyphs"/>.</summary>
    public string Glyph
    {
        get => (string)GetValue(GlyphProperty);
        set => SetValue(GlyphProperty, value);
    }

    /// <summary>The word under the icon, also what screen readers say.</summary>
    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    /// <summary>The key that presses this tile, shown in its corner: "1" or "D".</summary>
    public string KeyTip
    {
        get => (string)GetValue(KeyTipProperty);
        set => SetValue(KeyTipProperty, value);
    }

    /// <summary>Does what a click does.</summary>
    internal void Press() => OnClick();
}
