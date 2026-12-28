using Wpf.Ui.Controls;

namespace Cove.SystemModules.Settings;

/// <summary>The Settings window. Open it with <see cref="SettingsWindowOpener"/>.</summary>
public sealed partial class SettingsWindow : FluentWindow
{
    public SettingsWindow(ModulesViewModel modules, ShortcutsViewModel shortcuts)
    {
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(shortcuts);

        // Set first: the pages read these when they load.
        Modules = modules;
        Shortcuts = shortcuts;
        InitializeComponent();

        // The side menu can only show a page once the window is loaded.
        Loaded += (_, _) => Navigation.Navigate(typeof(ModulesPage), modules);
    }

    /// <summary>The Modules page's data.</summary>
    public ModulesViewModel Modules { get; }

    /// <summary>The Shortcuts page's data.</summary>
    public ShortcutsViewModel Shortcuts { get; }
}
