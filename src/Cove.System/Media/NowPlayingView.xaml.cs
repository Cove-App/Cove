using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace Cove.SystemModules.Media;

/// <summary>
/// The Now Playing panel's view. The code here only handles keys, dragging, focus and the clock that
/// moves the seek bar; see <see cref="NowPlayingViewModel"/>.
/// </summary>
public sealed partial class NowPlayingView : UserControl
{
    // Often enough that the time never looks a second late.
    private static readonly TimeSpan ClockInterval = TimeSpan.FromMilliseconds(500);

    private readonly DispatcherTimer _clock = new() { Interval = ClockInterval };

    public NowPlayingView()
    {
        InitializeComponent();
        _clock.Tick += (_, _) => Model?.UpdatePosition();
        Loaded += (_, _) => _clock.Start();
        Unloaded += (_, _) => _clock.Stop();
    }

    private NowPlayingViewModel? Model => DataContext as NowPlayingViewModel;

    // Preview, so Space and the arrows work whichever button has focus.
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Handled || e.KeyboardDevice.Modifiers != ModifierKeys.None || Model is not { } model)
        {
            return;
        }

        // The seek bar and the app switcher use Left and Right themselves.
        var arrowsTaken = e.OriginalSource is Slider or ListBoxItem;
        var command = e.Key switch
        {
            Key.Space => model.PlayPauseCommand,
            Key.Left when !arrowsTaken => model.PreviousCommand,
            Key.Right when !arrowsTaken => model.NextCommand,
            _ => (ICommand?)null,
        };

        if (command is null)
        {
            return;
        }

        e.Handled = true;

        // Holding a key down does it once.
        if (!e.IsRepeat && command.CanExecute(null))
        {
            command.Execute(null);
        }
    }

    private void OnSeekDragStarted(object sender, DragStartedEventArgs e) => Model?.StartDrag();

    private void OnSeekDragCompleted(object sender, DragCompletedEventArgs e) => Model?.EndDrag();

    // Focus starts on play/pause rather than the switcher above it.
    private void OnPlayPauseLoaded(object sender, RoutedEventArgs e) => ((UIElement)sender).Focus();
}
