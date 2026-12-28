using Wpf.Ui.Controls;

namespace Cove.SystemModules.Settings;

/// <summary>The Settings window. Open it with <see cref="SettingsWindowOpener"/>.</summary>
public sealed partial class SettingsWindow : FluentWindow
{
    public SettingsWindow(ModulesViewModel modules)
    {
        ArgumentNullException.ThrowIfNull(modules);
        InitializeComponent();

        // The side menu can only show a page once the window is loaded.
        Loaded += (_, _) => Navigation.Navigate(typeof(ModulesPage), modules);
    }
}
