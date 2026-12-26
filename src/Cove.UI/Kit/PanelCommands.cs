using System.Windows.Input;

namespace Cove.UI.Kit;

/// <summary>Commands a panel's controls can send up to the pill.</summary>
public static class PanelCommands
{
    /// <summary>
    /// Closes the panel and gives focus back to the app that had it. <see cref="PanelFrame"/>'s close
    /// button sends it; a "Done" button can too, with <c>Command="{x:Static kit:PanelCommands.Close}"</c>.
    /// </summary>
    public static readonly RoutedUICommand Close = new("Close", nameof(Close), typeof(PanelCommands));
}
