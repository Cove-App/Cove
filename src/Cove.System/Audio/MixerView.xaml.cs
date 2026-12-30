using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Cove.SystemModules.Audio;

/// <summary>
/// The Mixer tab's view. The code here only handles the M key and dragging; see
/// <see cref="MixerViewModel"/>.
/// </summary>
public sealed partial class MixerView : UserControl
{
    public MixerView()
    {
        InitializeComponent();
    }

    // M mutes or unmutes the row the keyboard is in.
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled
            && !e.IsRepeat
            && e.Key == Key.M
            && e.KeyboardDevice.Modifiers == ModifierKeys.None
            && (e.OriginalSource as FrameworkElement)?.DataContext is MixerRow row)
        {
            e.Handled = true;
            row.ToggleMuteCommand.Execute(null);
        }
    }

    private static void SetDragging(object sender, bool dragging)
    {
        if (sender is FrameworkElement { DataContext: MixerRow row })
        {
            row.IsDragging = dragging;
        }
    }

    private void OnDragStarted(object sender, DragStartedEventArgs e) => SetDragging(sender, true);

    private void OnDragCompleted(object sender, DragCompletedEventArgs e) => SetDragging(sender, false);
}
