using System.Windows.Controls;
using System.Windows.Input;

namespace Cove.UI.Kit;

/// <summary>
/// A row of <see cref="KeyTipTile"/>s: the Files actions and the Menu. A tile's key presses it wherever
/// focus is in the row, and the arrow keys move between tiles. A panel that shows only a strip also
/// sets <see cref="PanelShape.IsStripProperty"/>.
/// </summary>
public sealed class KeyTipStrip : ItemsControl
{
    /// <summary>The key tip a key stands for: "1" for 1 on either side of the keyboard, "D" for D. Null for any other key.</summary>
    /// <remarks>
    /// It goes by the key, not the character it types, so 1 also works where a digit needs Shift,
    /// as on French keyboards. "/" is the key that types it on a US keyboard, or the number pad's.
    /// </remarks>
    public static string? KeyTipFor(Key key) => key switch
    {
        >= Key.D0 and <= Key.D9 => ((char)('0' + (key - Key.D0))).ToString(),
        >= Key.NumPad0 and <= Key.NumPad9 => ((char)('0' + (key - Key.NumPad0))).ToString(),
        >= Key.A and <= Key.Z => ((char)('A' + (key - Key.A))).ToString(),
        Key.OemComma => ",",
        Key.OemQuestion or Key.Divide => "/",
        _ => null,
    };

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        // Shortcuts such as Ctrl+1 belong to someone else, and a held key shouldn't press again.
        if (e.Handled || e.IsRepeat || e.KeyboardDevice.Modifiers != ModifierKeys.None || KeyTipFor(e.Key) is not { } keyTip)
        {
            return;
        }

        if (Items.OfType<KeyTipTile>().FirstOrDefault(tile => tile.IsEnabled && tile.KeyTip == keyTip) is { } pressed)
        {
            e.Handled = true;
            pressed.Press();
        }
    }
}
