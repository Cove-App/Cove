using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Cove.UI.Kit;

namespace Cove.UI.Files;

/// <summary>The Files panel's view. Layout and keyboard focus only; see <see cref="FilesPanelViewModel"/>.</summary>
public sealed partial class FilesPanelView : UserControl
{
    public FilesPanelView()
    {
        InitializeComponent();
    }

    // Focus starts on Convert, or on the action the user just came back from.
    private void OnStripLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not KeyTipStrip strip || DataContext is not FilesPanelViewModel panel)
        {
            return;
        }

        var tiles = strip.Items.OfType<KeyTipTile>().Where(tile => tile.IsEnabled).ToList();
        (tiles.Find(tile => Equals(tile.CommandParameter, panel.Action)) ?? tiles.FirstOrDefault())?.Focus();
    }

    // The paste link goes away when something else is copied. If it had keyboard focus, that falls back
    // to the window, where Esc would close the panel instead of going back a step. So Browse takes it,
    // once WPF has moved it.
    private void OnPasteVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is false && sender is FrameworkElement { Parent: UIElement links })
        {
            Dispatcher.InvokeAsync(
                () =>
                {
                    if (Keyboard.FocusedElement is Window)
                    {
                        links.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
                    }
                },
                DispatcherPriority.ContextIdle);
        }
    }

    private void OnBrowseClick(object sender, RoutedEventArgs e) => FilePicker.AddFiles(this);
}
