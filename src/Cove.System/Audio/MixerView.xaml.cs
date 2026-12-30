using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Cove.UI.Kit;

namespace Cove.SystemModules.Audio;

/// <summary>
/// The Mixer tab's view. The code here only handles the M and Esc keys, dragging and focus; see
/// <see cref="MixerViewModel"/>.
/// </summary>
public sealed partial class MixerView : UserControl
{
    public MixerView()
    {
        InitializeComponent();
    }

    // M mutes or unmutes the row the keyboard is in. Esc folds an open device list away, before it
    // would close the panel.
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.IsRepeat || e.KeyboardDevice.Modifiers != ModifierKeys.None)
        {
            return;
        }

        if (e.Key == Key.M && (e.OriginalSource as FrameworkElement)?.DataContext is MixerRow row)
        {
            e.Handled = true;
            row.ToggleMuteCommand.Execute(null);
        }
        else if (e.Key == Key.Escape && DataContext is MixerViewModel model && model.CloseDevicePickers())
        {
            e.Handled = true;
            FocusPickerButton(e.OriginalSource as DependencyObject);
        }
    }

    // Puts focus on the button of the picker that <paramref name="from"/> is in.
    private static void FocusPickerButton(DependencyObject? from)
    {
        for (var node = from; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is StackPanel panel
                && panel.Children.Count > 0
                && panel.Children[0] is ListRow { Content: IconButton button })
            {
                button.Focus();
                return;
            }
        }
    }

    private static void SetDragging(object sender, bool dragging)
    {
        if (sender is FrameworkElement { DataContext: MixerRow row })
        {
            row.IsDragging = dragging;
        }
    }

    // Picking a device folds the list away, taking focus with it, so hand it to the row's button. Later,
    // because the click comes before the command that folds the list.
    private void OnDeviceClick(object sender, RoutedEventArgs e) =>
        Dispatcher.InvokeAsync(() => FocusPickerButton(sender as DependencyObject));

    private void OnDragStarted(object sender, DragStartedEventArgs e) => SetDragging(sender, true);

    private void OnDragCompleted(object sender, DragCompletedEventArgs e) => SetDragging(sender, false);
}
