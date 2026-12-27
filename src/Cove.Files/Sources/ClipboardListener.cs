using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using Serilog;
using Windows.Win32;
using Windows.Win32.Foundation;

namespace Cove.Files.Sources;

/// <summary>
/// Tells Cove each time anything is copied, using a hidden message-only window that Windows sends
/// WM_CLIPBOARDUPDATE to (AddClipboardFormatListener, card F-07). Nothing on the clipboard is read here.
/// </summary>
/// <remarks>Docs: learn.microsoft.com/windows/win32/dataxchg/using-the-clipboard#creating-a-clipboard-format-listener.</remarks>
public static class ClipboardListener
{
    // Makes the window message-only: never shown, and gets no broadcasts (docs: "Message-Only Windows").
    private static readonly nint MessageOnlyParent = new(-3);

    /// <summary>Starts listening on the current (UI) thread. Never throws.</summary>
    /// <param name="changed">Runs on this thread, soon after each change.</param>
    /// <returns>Dispose it to stop listening and close the window.</returns>
    public static IDisposable Listen(Action changed)
    {
        ArgumentNullException.ThrowIfNull(changed);
        var window = new HwndSource(new HwndSourceParameters("Cove clipboard listener")
        {
            ParentWindow = MessageOnlyParent,
            WindowStyle = 0,
        });
        var handle = new HWND(window.Handle);
        var dispatcher = Dispatcher.CurrentDispatcher;

        window.AddHook((nint _, int message, nint _, nint _, ref bool handled) =>
        {
            if (message == PInvoke.WM_CLIPBOARDUPDATE)
            {
                // Return at once, and read once the app that copied has closed the clipboard.
                dispatcher.BeginInvoke(changed, DispatcherPriority.Background);
                handled = true;
            }

            return 0;
        });

        if (!PInvoke.AddClipboardFormatListener(handle))
        {
            // Cove still reads the clipboard once when the drop zone opens; it just won't follow changes.
            Log.Warning("Couldn't listen for copied files (error {Error})", Marshal.GetLastWin32Error());
        }

        return new Listening(window, handle);
    }

    private sealed class Listening(HwndSource window, HWND handle) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            PInvoke.RemoveClipboardFormatListener(handle);
            window.Dispose();
        }
    }
}
