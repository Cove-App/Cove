using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Cove.SystemModules.Settings;

/// <summary>
/// The Shortcuts page. The code here only passes keys on while recording and ends the recording when
/// the user leaves; see <see cref="ShortcutsViewModel"/>.
/// </summary>
public sealed partial class ShortcutsPage : Page
{
    private Window? _window;

    public ShortcutsPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private ShortcutsViewModel? Model => DataContext as ShortcutsViewModel;

    // Preview, so the keys are seen before any button on the page uses them.
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Handled || Model is not { IsRecording: true } model)
        {
            return;
        }

        // With Alt held, WPF reports the key as SystemKey.
        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        // KeyboardDevice.Modifiers leaves out the Windows key, so it's checked on its own.
        var modifiers = e.KeyboardDevice.Modifiers;
        if (e.KeyboardDevice.IsKeyDown(Key.LWin) || e.KeyboardDevice.IsKeyDown(Key.RWin))
        {
            modifiers |= ModifierKeys.Windows;
        }

        // Tab still moves on, so the keyboard can always leave.
        if (key == Key.Tab && modifiers is ModifierKeys.None or ModifierKeys.Shift)
        {
            model.CancelRecording();
            return;
        }

        e.Handled = true;
        if (key == Key.Escape && modifiers == ModifierKeys.None)
        {
            model.CancelRecording();
        }
        else if (!e.IsRepeat && !IsModifier(key))
        {
            model.Press(modifiers, key);
        }
    }

    private static bool IsModifier(Key key) => key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt
        or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin;

    // Each time the page is shown: the side menu makes pages without their data.
    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is not SettingsWindow window)
        {
            return;
        }

        DataContext = window.Shortcuts;
        if (_window is null)
        {
            _window = window;
            _window.Deactivated += OnWindowDeactivated;
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        Model?.CancelRecording();
        if (_window is not null)
        {
            _window.Deactivated -= OnWindowDeactivated;
            _window = null;
        }
    }

    // Moving to another app ends recording, so Cove's shortcuts come back.
    private void OnWindowDeactivated(object? sender, EventArgs e) => Model?.CancelRecording();
}
