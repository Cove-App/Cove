using System.Windows.Input;
using System.Windows.Interop;
using Cove.Tests.TestSupport;
using Cove.UI.Kit;

namespace Cove.Tests.UI.Kit;

public sealed class PanelFrameTests
{
    [Fact]
    public void Escape_GoesBack_AndStopsThere()
    {
        var back = new FakeCommand();

        var handled = Press(Key.Escape, back);

        Assert.Equal(1, back.Runs);
        Assert.True(handled); // so the pill doesn't close the panel as well
    }

    [Fact]
    public void Escape_WithNoBackCommand_IsLeftForThePill()
    {
        Assert.False(Press(Key.Escape, back: null));
    }

    [Fact]
    public void Escape_WhenItCannotGoBack_IsLeftForThePill()
    {
        var back = new FakeCommand { CanRun = false };

        var handled = Press(Key.Escape, back);

        Assert.Equal(0, back.Runs);
        Assert.False(handled);
    }

    [Fact]
    public void OtherKeys_DoNotGoBack()
    {
        var back = new FakeCommand();

        var handled = Press(Key.Enter, back);

        Assert.Equal(0, back.Runs);
        Assert.False(handled);
    }

    private static bool Press(Key key, ICommand? back)
    {
        var handled = false;
        StaThread.Run(() =>
        {
            var frame = new PanelFrame { BackCommand = back };

            // A key event has to name the window it came from; this one is never shown.
            using var window = new HwndSource(new HwndSourceParameters("PanelFrameTests"));
            var press = new KeyEventArgs(Keyboard.PrimaryDevice, window, timestamp: 0, key)
            {
                RoutedEvent = Keyboard.KeyDownEvent,
            };
            frame.RaiseEvent(press);
            handled = press.Handled;
        });

        return handled;
    }

    private sealed class FakeCommand : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanRun { get; init; } = true;

        public int Runs { get; private set; }

        public bool CanExecute(object? parameter) => CanRun;

        public void Execute(object? parameter) => Runs++;
    }
}
