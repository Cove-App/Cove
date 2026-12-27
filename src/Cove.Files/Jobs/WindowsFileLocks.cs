using System.IO;
using Serilog;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.RestartManager;

namespace Cove.Files.Jobs;

/// <summary>
/// Asks Windows which app has a file open, through the Restart Manager: the documented API installers
/// use to find the programs using a file before replacing it. Docs: "Using Restart Manager" on
/// Microsoft Learn.
/// </summary>
/// <remarks>Only used after a job has failed, so the few milliseconds it takes don't matter.</remarks>
public sealed class WindowsFileLocks : IFileLocks
{
    /// <inheritdoc />
    public bool IsLocked(string path)
    {
        try
        {
            // The same sharing the converters use: fails only if another app is writing to the file.
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            return false;
        }
        catch (IOException ex) when (FailureExplainer.IsLockError(ex))
        {
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Missing or not allowed: not a lock. FailureExplainer reports those its own way.
            return false;
        }
    }

    /// <inheritdoc />
    public string? FindLockingApp(string path)
    {
        Span<char> sessionKey = stackalloc char[(int)PInvoke.CCH_RM_SESSION_KEY + 1];
        if (PInvoke.RmStartSession(out uint session, sessionKey) != WIN32_ERROR.ERROR_SUCCESS)
        {
            return null;
        }

        try
        {
            if (PInvoke.RmRegisterResources(session, [path], [], []) != WIN32_ERROR.ERROR_SUCCESS)
            {
                return null;
            }

            // First ask how many apps there are, then fetch them.
            uint count = 0;
            var result = PInvoke.RmGetList(session, out uint needed, ref count, [], out _);
            if (result != WIN32_ERROR.ERROR_MORE_DATA || needed == 0)
            {
                return null;
            }

            var apps = new RM_PROCESS_INFO[needed];
            count = needed;
            result = PInvoke.RmGetList(session, out _, ref count, apps, out _);
            if (result != WIN32_ERROR.ERROR_SUCCESS)
            {
                // Another app opened it in between; "another app" is still the right answer.
                return null;
            }

            for (var i = 0; i < count; i++)
            {
                // Cove itself can be on the list (e.g. another of its jobs reading the same file).
                if (apps[i].Process.dwProcessId == (uint)Environment.ProcessId)
                {
                    continue;
                }

                var name = apps[i].strAppName.ToString();
                if (!string.IsNullOrWhiteSpace(name))
                {
                    return name;
                }
            }

            return null;
        }
        catch (Exception ex) when (ex is ArgumentException or OverflowException)
        {
            Log.Warning(ex, "Couldn't ask Windows which app has a file open");
            return null;
        }
        finally
        {
            PInvoke.RmEndSession(session);
        }
    }
}
