using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Cove.UI.Files;

/// <summary>
/// The Files panel's last step. The code here only moves keyboard focus, so the panel works without
/// Tab: Up and Down go between the files and the options, Left and Right pick an option, Delete takes
/// a file off the list. Enter (the default button) and Esc (<see cref="Kit.PanelFrame"/>) need no code here.
/// </summary>
public sealed partial class FilesStepView : UserControl
{
    public FilesStepView()
    {
        InitializeComponent();

        // Start on the options, as on the design's board: Enter runs with the defaults. Raised here
        // before it reaches PanelFrame, which would otherwise start on the first file.
        Loaded += (_, _) => FocusOptions();
    }

    // The file whose row, or remove button, has keyboard focus.
    private FileItem? FocusedFile =>
        FileList.IsKeyboardFocusWithin ? (Keyboard.FocusedElement as FrameworkElement)?.DataContext as FileItem : null;

    // Preview, so it comes before the lists: each one stops the arrow keys at its own edge.
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (!e.Handled && e.Key is Key.Up or Key.Down && e.KeyboardDevice.Modifiers == ModifierKeys.None)
        {
            e.Handled = e.Key == Key.Down ? MoveDown() : MoveUp();
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && e.Key == Key.Delete && FocusedFile is { } file && DataContext is FilesPanelViewModel panel)
        {
            e.Handled = true;
            var index = panel.Files.IndexOf(file);
            panel.RemoveFileCommand.Execute(file);
            FocusFile(index);
        }
    }

    private static bool FocusChoice(ListBox choices) =>
        choices.ItemContainerGenerator.ContainerFromItem(choices.SelectedItem) is ListBoxItem picked && picked.Focus();

    private static T? FindChild<T>(DependencyObject parent)
        where T : DependencyObject
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if ((child as T ?? FindChild<T>(child)) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    // From the last file or "Add files" to the options, then down through their rows.
    private bool MoveDown()
    {
        if (FileList.IsKeyboardFocusWithin)
        {
            return FocusedFile is { } file && FileList.Items.IndexOf(file) == FileList.Items.Count - 1 && FocusOptions();
        }

        if (AddFilesLink.IsKeyboardFocused)
        {
            return FocusOptions();
        }

        var rows = ChoiceRows();
        var row = rows.FindIndex(choices => choices.IsKeyboardFocusWithin);
        return row >= 0 && row < rows.Count - 1 && FocusChoice(rows[row + 1]);
    }

    // The same way back. The file list moves between its own rows.
    private bool MoveUp()
    {
        if (FileList.IsKeyboardFocusWithin)
        {
            return false;
        }

        var rows = ChoiceRows();
        var row = rows.FindIndex(choices => choices.IsKeyboardFocusWithin);
        return row > 0 ? FocusChoice(rows[row - 1]) : FocusFile(FileList.Items.Count - 1);
    }

    // The rows of buttons on screen, top to bottom.
    private List<ListBox> ChoiceRows()
    {
        if (SizeList.IsVisible)
        {
            return [SizeList];
        }

        return FormatRows.IsVisible
            ? FormatRows.Items.Cast<object>()
                .Select(row => FormatRows.ItemContainerGenerator.ContainerFromItem(row))
                .Select(row => row is null ? null : FindChild<ListBox>(row))
                .OfType<ListBox>()
                .ToList()
            : [];
    }

    // The first row of buttons, or the main button for an action without options.
    private bool FocusOptions() => ChoiceRows() is [var first, ..] ? FocusChoice(first) : MainButton.Focus();

    private bool FocusFile(int index)
    {
        // The list still has to catch up when a file was just added or removed.
        FileList.UpdateLayout();
        var last = FileList.Items.Count - 1;
        if (last < 0 || FileList.ItemContainerGenerator.ContainerFromIndex(Math.Clamp(index, 0, last)) is not ListBoxItem row)
        {
            return false;
        }

        row.IsSelected = true;
        return row.Focus();
    }

    // A remove button takes focus away with it, so hand focus to the next file. Click comes before
    // the button's command, so the file is still there now.
    private void OnRemoveClick(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is FrameworkElement { DataContext: FileItem file })
        {
            var index = FileList.Items.IndexOf(file);
            Dispatcher.InvokeAsync(() => FocusFile(index), DispatcherPriority.Loaded);
        }
    }

    // A row left highlighted would look as if Delete still worked on it.
    private void OnFileListFocusChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is false)
        {
            FileList.SelectedIndex = -1;
        }
    }

    private void OnAddFilesClick(object sender, RoutedEventArgs e) => FilePicker.AddFiles(this);
}
