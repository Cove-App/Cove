using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;

namespace Cove.UI.Menu;

/// <summary>
/// The command bar's view. The code here passes the field's keys on to <see cref="CommandBarViewModel"/>,
/// keeps focus and the caret in the field, and tells screen readers what changed below it.
/// </summary>
public sealed partial class CommandBarView : UserControl
{
    // Tells screen readers which announcements replace each other.
    private const string AnnouncementId = "command-bar";

    private readonly CommandBarViewModel _bar;

    public CommandBarView(CommandBarViewModel bar)
    {
        ArgumentNullException.ThrowIfNull(bar);
        _bar = bar;
        DataContext = bar;
        InitializeComponent();
        bar.TextReplaced += (_, _) => MoveCaretToEnd();
        bar.PropertyChanged += OnBarChanged;
    }

    // Preview, so these come before the field's own use of the arrow keys and Tab.
    private void OnFieldKeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyboardDevice.Modifiers != ModifierKeys.None)
        {
            return;
        }

        switch (e.Key)
        {
            // Held down, Enter still counts once.
            case Key.Enter:
                if (!e.IsRepeat)
                {
                    _bar.RunCommand.Execute(null);
                }

                e.Handled = true;
                break;
            case Key.Tab:
                e.Handled = _bar.Complete();
                break;
            case Key.Up:
                _bar.MoveUp();
                e.Handled = true;
                break;
            case Key.Down:
                _bar.MoveDown();
                e.Handled = true;
                break;
        }
    }

    // The bar already shows a "/". One more is the key that opened it, still held down, or a habit.
    private void OnFieldTextInput(object sender, TextCompositionEventArgs e)
    {
        if (e.Text == "/" && Field.Text.Length == 0)
        {
            e.Handled = true;
        }
    }

    // Rows can't take focus, so the list doesn't select them on a click by itself.
    private void OnRowListClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source
            && ItemsControl.ContainerFromElement(RowList, source) is ListBoxItem { DataContext: CommandBarRow row })
        {
            _bar.RunTextCommand.Execute(row.Text);
        }
    }

    private void MoveCaretToEnd()
    {
        // Focus may be on a "did you mean" button that has just gone.
        Field.Focus();
        Field.CaretIndex = Field.Text.Length;
    }

    private void OnBarChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CommandBarViewModel.Announcement) && _bar.Announcement.Length > 0)
        {
            // Null unless something such as Narrator is listening.
            UIElementAutomationPeer.FromElement(Field)?.RaiseNotificationEvent(
                AutomationNotificationKind.Other,
                AutomationNotificationProcessing.MostRecent,
                _bar.Announcement,
                AnnouncementId);
        }
    }
}
