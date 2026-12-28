using System.Runtime.InteropServices;
using Serilog;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Ole;
using ComServiceProvider = Windows.Win32.System.Com.IServiceProvider;

namespace Cove.Files.Sources;

/// <summary>
/// Reads the selection in Explorer and on the desktop through the Windows Shell's list of open
/// Explorer windows (Shell.Application's <c>Windows()</c>, an IShellWindows object).
/// </summary>
/// <remarks>
/// <para>
/// Docs: "IShellWindows interface", "ShellWindows.FindWindowSW" and "ShellFolderView.SelectedItems"
/// on Microsoft Learn. The Shell objects are reached through <c>dynamic</c> (late-bound COM): they are
/// IDispatch objects, so no interop library is needed.
/// </para>
/// <para>
/// Windows 11 Explorer tabs all share one window handle. The active tab is the first
/// "ShellTabWindowClass" child of that window, and each Shell window reports its own tab through
/// IServiceProvider and IOleWindow, the same way PowerToys does.
/// </para>
/// <para>Call it on an STA thread, such as the UI thread, so the Shell objects need no marshalling.</para>
/// </remarks>
public sealed class ShellExplorerSelection : IExplorerSelection
{
    // Window class names Explorer uses (seen with Spy++; also in PowerToys' Explorer helpers).
    private const string ExplorerWindowClass = "CabinetWClass";
    private const string ExplorerTabClass = "ShellTabWindowClass";
    private const string DesktopClass = "Progman";
    private const string DesktopWorkerClass = "WorkerW";
    private const string FolderViewClass = "SHELLDLL_DefView";

    // Longest window class name Windows allows (WNDCLASS docs).
    private const int MaxClassNameLength = 256;

    // ShellWindows.FindWindowSW values, from exdisp.h and shlobj.h.
    private const int CsidlDesktop = 0;        // CSIDL_DESKTOP
    private const int SwcDesktop = 8;          // SWC_DESKTOP
    private const int SwfoNeedDispatch = 1;    // SWFO_NEEDDISPATCH

    // SID_STopLevelBrowser, from shlguid.h: the service that is an Explorer tab's own browser.
    private static readonly Guid TopLevelBrowserService = new("4C96BE40-915C-11CF-99D3-00AA004AE837");

    /// <summary>The handle of the window in front, or 0 if there is none.</summary>
    public static nint GetForegroundWindow() => (nint)PInvoke.GetForegroundWindow();

    /// <inheritdoc />
    public IReadOnlyList<string> GetSelectedPaths(nint window)
    {
        if (window == 0)
        {
            return [];
        }

        var className = ClassNameOf(window);
        if (className == ExplorerWindowClass)
        {
            return WithShellWindows(windows => ReadExplorerWindow(windows, window));
        }

        // The desktop is Progman, or a WorkerW when a wallpaper slideshow is on. WorkerW is used for
        // other things too, so it only counts if it holds the desktop's file view.
        if ((className == DesktopClass || className == DesktopWorkerClass) && HasFolderView(window))
        {
            return WithShellWindows(ReadDesktop);
        }

        return [];
    }

    private static string ClassNameOf(nint window)
    {
        Span<char> buffer = stackalloc char[MaxClassNameLength];
        var length = PInvoke.GetClassName((HWND)window, buffer);
        return length > 0 ? new string(buffer[..length]) : string.Empty;
    }

    private static bool HasFolderView(nint window) =>
        PInvoke.FindWindowEx((HWND)window, HWND.Null, FolderViewClass, null) != HWND.Null;

    private static IReadOnlyList<string> WithShellWindows(Func<dynamic, IReadOnlyList<string>> read)
    {
        var shellType = Type.GetTypeFromProgID("Shell.Application");
        if (shellType is null)
        {
            Log.Warning("The Windows Shell isn't available, so the Explorer selection can't be read");
            return [];
        }

        dynamic? shell = null;
        dynamic? windows = null;
        try
        {
            shell = Activator.CreateInstance(shellType);
            windows = shell?.Windows();
            if (windows is null)
            {
                return [];
            }

            return read(windows);
        }
        finally
        {
            Release(windows);
            Release(shell);
        }
    }

    private static IReadOnlyList<string> ReadExplorerWindow(dynamic windows, nint window)
    {
        // 0 on Windows 10, which has no tabs: then the window's only Shell window is the one.
        var activeTab = (nint)PInvoke.FindWindowEx((HWND)window, HWND.Null, ExplorerTabClass, null);

        int count = windows.Count;
        for (var i = 0; i < count; i++)
        {
            dynamic? shellWindow = windows.Item(i);
            if (shellWindow is null)
            {
                continue;
            }

            try
            {
                // HWND is a 32- or 64-bit number depending on Windows' build, so widen it.
                if ((nint)global::System.Convert.ToInt64(shellWindow.HWND) != window)
                {
                    continue;
                }

                if (activeTab != 0 && TabOf(shellWindow) != activeTab)
                {
                    continue;
                }

                return ReadSelection(shellWindow.Document);
            }
            finally
            {
                Release(shellWindow);
            }
        }

        return [];
    }

    private static IReadOnlyList<string> ReadDesktop(dynamic windows)
    {
        object location = CsidlDesktop;
        object? root = null;
        dynamic? desktop = windows.FindWindowSW(ref location, ref root, SwcDesktop, out int _, SwfoNeedDispatch);
        if (desktop is null)
        {
            return [];
        }

        try
        {
            return ReadSelection(desktop.Document);
        }
        finally
        {
            Release(desktop);
        }
    }

    // The tab a Shell window belongs to, or 0 if it can't say (then it isn't the active tab).
    private static nint TabOf(object shellWindow)
    {
        if (shellWindow is not ComServiceProvider services)
        {
            return 0;
        }

        IOleWindow? browser = null;
        try
        {
            services.QueryService(TopLevelBrowserService, out browser);
            browser.GetWindow(out var tab);
            return (nint)tab;
        }
        catch (COMException ex)
        {
            // A window that's still opening can refuse; it's skipped, and the active tab still answers.
            Log.Debug(ex, "An Explorer window couldn't say which tab it is");
            return 0;
        }
        finally
        {
            Release(browser);
        }
    }

    // document is the folder view (ShellFolderView); null while a window is still loading.
    private static IReadOnlyList<string> ReadSelection(dynamic? document)
    {
        if (document is null)
        {
            return [];
        }

        dynamic? items = null;
        try
        {
            items = document.SelectedItems();
            if (items is null)
            {
                return [];
            }

            int count = items.Count;
            var paths = new List<string>(count);
            for (var i = 0; i < count; i++)
            {
                dynamic? item = items.Item(i);
                try
                {
                    string? path = item?.Path;
                    if (!string.IsNullOrEmpty(path))
                    {
                        paths.Add(path);
                    }
                }
                finally
                {
                    Release(item);
                }
            }

            return paths;
        }
        finally
        {
            Release(items);
            Release(document);
        }
    }

    // Shell objects hold Explorer resources until released (CLAUDE.md 10.5), so don't wait for the GC.
    private static void Release(object? comObject)
    {
        if (comObject is not null && Marshal.IsComObject(comObject))
        {
            Marshal.ReleaseComObject(comObject);
        }
    }
}
