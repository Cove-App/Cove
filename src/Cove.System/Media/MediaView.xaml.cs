using System.Windows.Controls;
using System.Windows.Input;

namespace Cove.SystemModules.Media;

/// <summary>
/// The Media and Mixer panel's view. The code here only handles the Now Playing tab's keys; see
/// <see cref="MediaPanelViewModel"/>.
/// </summary>
public sealed partial class MediaView : UserControl
{
    public MediaView()
    {
        InitializeComponent();
    }

    private MediaPanelViewModel? Model => DataContext as MediaPanelViewModel;

    // Preview, so Space and the arrows work whichever button has focus, on the Now Playing tab.
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Handled
            || e.KeyboardDevice.Modifiers != ModifierKeys.None
            || Model is not { SelectedTab: 0 } model)
        {
            return;
        }

        // The seek bar, the app switcher and the tabs use the arrows themselves.
        var arrowsTaken = e.OriginalSource is Slider or ListBoxItem;

        // Holding Up or Down keeps changing the volume.
        if (!arrowsTaken && e.Key is Key.Up or Key.Down)
        {
            e.Handled = true;
            model.ChangePlayingVolume(up: e.Key == Key.Up);
            return;
        }

        var command = e.Key switch
        {
            Key.Space => model.NowPlaying.PlayPauseCommand,
            Key.Left when !arrowsTaken => model.NowPlaying.PreviousCommand,
            Key.Right when !arrowsTaken => model.NowPlaying.NextCommand,
            _ => (ICommand?)null,
        };

        if (command is null)
        {
            return;
        }

        e.Handled = true;

        // Holding one of these down does it once.
        if (!e.IsRepeat && command.CanExecute(null))
        {
            command.Execute(null);
        }
    }
}
