using System.Windows;
using System.Windows.Controls;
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

    private void OnBrowseClick(object sender, RoutedEventArgs e) => FilePicker.AddFiles(this);
}
