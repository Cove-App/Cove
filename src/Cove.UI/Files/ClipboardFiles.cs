using System.Runtime.InteropServices;
using System.Windows;
using Cove.UI.Kit;
using Serilog;

namespace Cove.UI.Files;

/// <summary>
/// The files on the Windows clipboard, such as after Ctrl+C in File Explorer, for the drop zone's
/// "Paste 2 copied files". Nothing else on the clipboard is read.
/// </summary>
internal static class ClipboardFiles
{
    /// <summary>
    /// Reports the copied files and folders now, and each time the user comes back to Cove, since they
    /// may have copied something meanwhile. The list is empty when the clipboard holds anything else.
    /// TODO(F-07): report every change to the clipboard as it happens.
    /// </summary>
    /// <returns>Dispose it to stop.</returns>
    public static IDisposable Watch(Action<IReadOnlyList<string>> report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var app = Application.Current;
        EventHandler check = (_, _) => report(Read());
        app.Activated += check;
        report(Read());
        return new Watcher(() => app.Activated -= check);
    }

    private static IReadOnlyList<string> Read()
    {
        try
        {
            return Clipboard.GetDataObject() is { } data ? DropZone.FilesIn(data) : [];
        }
        catch (COMException ex)
        {
            // Only one app can use the clipboard at a time, and another one was.
            Log.Warning("Couldn't read the clipboard ({Error})", ex.GetType().Name);
            return [];
        }
    }

    private sealed class Watcher(Action stop) : IDisposable
    {
        public void Dispose() => stop();
    }
}
