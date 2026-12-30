using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

namespace Cove.SystemModules.Media;

/// <summary>
/// The Now Playing tab's view. The code here only handles dragging, focus and the clock that moves the
/// seek bar; see <see cref="NowPlayingViewModel"/>. Its keys are handled by <see cref="MediaView"/>.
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

    private void OnSeekDragStarted(object sender, DragStartedEventArgs e) => Model?.StartDrag();

    private void OnSeekDragCompleted(object sender, DragCompletedEventArgs e) => Model?.EndDrag();

    // Focus starts on play/pause rather than the switcher above it.
    private void OnPlayPauseLoaded(object sender, RoutedEventArgs e) => ((UIElement)sender).Focus();
}
