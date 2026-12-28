using System.Windows;
using Cove.Core.Contracts;
using Cove.Core.Modules;
using Cove.SystemModules.Shortcuts;

namespace Cove.SystemModules.Settings;

/// <summary>
/// Opens the Settings window, or brings the open one to the front, and remembers its size and position.
/// Use on the UI thread.
/// </summary>
public sealed class SettingsWindowOpener(
    ModuleLoader modules,
    ISettingsStore settings,
    IEventBus bus,
    ShortcutService shortcuts)
{
    private SettingsWindow? _window;

    public void Show()
    {
        if (_window is null)
        {
            _window = Create();
            _window.Show();
        }
        else if (_window.WindowState == WindowState.Minimized)
        {
            _window.WindowState = WindowState.Normal;
        }

        _window.Activate();
    }

    private SettingsWindow Create()
    {
        var modulesPage = new ModulesViewModel(modules.Modules, settings, modules.GetState, bus);
        var shortcutsPage = new ShortcutsViewModel(shortcuts, settings, bus);
        var window = new SettingsWindow(modulesPage, shortcutsPage);

        var saved = settings.Get<WindowPlacementSettings>(WindowPlacementSettings.SectionId);
        var screen = new Rect(
            SystemParameters.VirtualScreenLeft,
            SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth,
            SystemParameters.VirtualScreenHeight);
        if (WindowPlacement.Restore(saved, screen) is { } place)
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Left = place.Left;
            window.Top = place.Top;
            window.Width = place.Width;
            window.Height = place.Height;
        }

        if (saved.Maximized)
        {
            window.WindowState = WindowState.Maximized;
        }

        window.Closing += (_, _) => SavePlacement(window);
        window.Closed += (_, _) =>
        {
            modulesPage.Dispose();
            shortcutsPage.Dispose();
            _window = null;
        };
        return window;
    }

    private void SavePlacement(Window window)
    {
        // A maximised or minimised window reports its normal place separately.
        var bounds = window.WindowState == WindowState.Normal
            ? new Rect(window.Left, window.Top, window.ActualWidth, window.ActualHeight)
            : window.RestoreBounds;
        if (bounds.IsEmpty)
        {
            return;
        }

        settings.Save(WindowPlacementSettings.SectionId, new WindowPlacementSettings
        {
            Left = bounds.Left,
            Top = bounds.Top,
            Width = bounds.Width,
            Height = bounds.Height,
            Maximized = window.WindowState == WindowState.Maximized,
        });
    }
}
