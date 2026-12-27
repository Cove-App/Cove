using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Ole;
using Windows.Win32.UI.Shell;

namespace Cove.Files.Sources;

/// <summary>
/// Reads the list of files Explorer puts on the clipboard (the CF_HDROP format) with the Win32
/// clipboard functions, not WPF's Clipboard class (team decision, F-07).
/// </summary>
/// <remarks>
/// WPF's Clipboard waits on the UI thread, up to about a second, while another app has the clipboard
/// open. OpenClipboard returns at once instead, so <see cref="CopiedFiles"/> can try again later without
/// freezing Cove. Docs: learn.microsoft.com/windows/win32/dataxchg/using-the-clipboard.
/// </remarks>
public sealed class WindowsClipboardReader : IClipboardReader
{
    // DragQueryFile's way of asking how many files there are.
    private const uint FileCount = 0xFFFFFFFF;

    /// <inheritdoc />
    public bool TryRead(out IReadOnlyList<string> paths)
    {
        paths = [];

        // Checks the formats without opening the clipboard, so copied text is never read.
        if (!PInvoke.IsClipboardFormatAvailable((uint)CLIPBOARD_FORMAT.CF_HDROP))
        {
            return true;
        }

        // Fails while another app has the clipboard open.
        if (!PInvoke.OpenClipboard(HWND.Null))
        {
            return false;
        }

        try
        {
            var data = PInvoke.GetClipboardData((uint)CLIPBOARD_FORMAT.CF_HDROP);
            if (data.IsNull)
            {
                // The app that copied the files can withdraw them meanwhile.
                return true;
            }

            paths = ReadPaths(new HDROP((nint)data));
            return true;
        }
        finally
        {
            PInvoke.CloseClipboard();
        }
    }

    // The clipboard owns the list: Cove reads it and never frees it.
    private static List<string> ReadPaths(HDROP drop)
    {
        var count = PInvoke.DragQueryFile(drop, FileCount, Span<char>.Empty);
        var paths = new List<string>((int)count);
        for (uint i = 0; i < count; i++)
        {
            var length = PInvoke.DragQueryFile(drop, i, Span<char>.Empty);
            var buffer = new char[length + 1]; // room for the ending null
            var written = PInvoke.DragQueryFile(drop, i, buffer);
            if (written > 0)
            {
                paths.Add(new string(buffer, 0, (int)written));
            }
        }

        return paths;
    }
}
