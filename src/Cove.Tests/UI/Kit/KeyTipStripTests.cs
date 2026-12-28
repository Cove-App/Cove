using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Interop;
using Cove.Tests.TestSupport;
using Cove.UI.Kit;

namespace Cove.Tests.UI.Kit;

public sealed class KeyTipStripTests
{
    [Theory]
    [InlineData(Key.D1, "Convert")]
    [InlineData(Key.NumPad1, "Convert")]
    [InlineData(Key.M, "Media")]
    [InlineData(Key.OemComma, "Settings")]
    [InlineData(Key.OemQuestion, "Type")]
    [InlineData(Key.Divide, "Type")]
    public void ATilesKey_PressesIt(Key key, string expected)
    {
        var (pressed, handled) = Press(key);

        Assert.Equal(new[] { expected }, pressed);
        Assert.True(handled);
    }

    [Theory]
    [InlineData(Key.D5)] // the Shelf tile, which is off
    [InlineData(Key.D9)] // no tile has it
    [InlineData(Key.Escape)]
    [InlineData(Key.Enter)]
    public void AnyOtherKey_IsLeftAlone(Key key)
    {
        var (pressed, handled) = Press(key);

        Assert.Empty(pressed);
        Assert.False(handled);
    }

    [Fact]
    public void ScreenReaders_GetTheTilesNameAndKey()
    {
        var result = (Name: string.Empty, Key: string.Empty);
        StaThread.Run(() =>
        {
            var tile = new KeyTipTile { Label = "Copy text", KeyTip = "4" };
            result = (AutomationProperties.GetName(tile), AutomationProperties.GetAcceleratorKey(tile));
        });

        Assert.Equal(("Copy text", "4"), result);
    }

    private static (List<string> Pressed, bool Handled) Press(Key key)
    {
        var pressed = new List<string>();
        var handled = false;
        StaThread.Run(() =>
        {
            var strip = new KeyTipStrip();
            foreach (var tile in new[]
            {
                new KeyTipTile { Label = "Convert", KeyTip = "1" },
                new KeyTipTile { Label = "Media", KeyTip = "M" },
                new KeyTipTile { Label = "Settings", KeyTip = "," },
                new KeyTipTile { Label = "Type", KeyTip = "/" },
                new KeyTipTile { Label = "Shelf", KeyTip = "5", IsEnabled = false },
            })
            {
                tile.Click += (_, _) => pressed.Add(tile.Label);
                strip.Items.Add(tile);
            }

            // A key event has to name the window it came from; this one is never shown.
            using var window = new HwndSource(new HwndSourceParameters("KeyTipStripTests"));
            var press = new KeyEventArgs(Keyboard.PrimaryDevice, window, timestamp: 0, key)
            {
                RoutedEvent = Keyboard.KeyDownEvent,
            };
            strip.RaiseEvent(press);
            handled = press.Handled;
        });

        return (pressed, handled);
    }
}
