using System.Windows;
using System.Windows.Controls;

namespace Cove.SystemModules.Settings;

/// <summary>The Modules page. Its data context is a <see cref="ModulesViewModel"/>.</summary>
public sealed partial class ModulesPage : Page
{
    public ModulesPage()
    {
        InitializeComponent();

        // Each time the page is shown: the side menu makes pages without their data.
        Loaded += (_, _) =>
        {
            if (Window.GetWindow(this) is SettingsWindow window)
            {
                DataContext = window.Modules;
            }
        };
    }
}
