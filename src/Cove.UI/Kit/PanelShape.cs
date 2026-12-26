using System.Windows;

namespace Cove.UI.Kit;

/// <summary>
/// Lets a panel's view choose the pill's shape around it. The pill reads it from the element that
/// <see cref="Core.Contracts.IPanel.CreateView"/> returned, and follows it when it changes.
/// </summary>
public static class PanelShape
{
    /// <summary>
    /// True while the panel is only a <see cref="KeyTipStrip"/>: the pill is 64 px tall, rounder, and
    /// as wide as its tiles (SPEC.md §4, §5). False, the default, is an ordinary panel.
    /// </summary>
    public static readonly DependencyProperty IsStripProperty = DependencyProperty.RegisterAttached(
        "IsStrip", typeof(bool), typeof(PanelShape), new PropertyMetadata(false));

    /// <summary>Gets <see cref="IsStripProperty"/>.</summary>
    public static bool GetIsStrip(DependencyObject element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return (bool)element.GetValue(IsStripProperty);
    }

    /// <summary>Sets <see cref="IsStripProperty"/>.</summary>
    public static void SetIsStrip(DependencyObject element, bool value)
    {
        ArgumentNullException.ThrowIfNull(element);
        element.SetValue(IsStripProperty, value);
    }
}
