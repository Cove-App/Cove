using System.Windows;
using Microsoft.Win32;

namespace Cove.UI.Files;

/// <summary>Windows' own file picker, for the "Browse" and "Add files" links.</summary>
internal static class FilePicker
{
    /// <summary>Lets the user pick files, and adds them to the panel <paramref name="view"/> belongs to.</summary>
    public static void AddFiles(FrameworkElement view)
    {
        // Owned by the pill, so it opens in front of it and focus comes back to it afterwards.
        var dialog = new OpenFileDialog { Title = "Add files", Multiselect = true };
        if (dialog.ShowDialog(Window.GetWindow(view)) == true && view.DataContext is FilesPanelViewModel panel)
        {
            panel.AddFilesCommand.Execute(dialog.FileNames);
        }
    }
}
