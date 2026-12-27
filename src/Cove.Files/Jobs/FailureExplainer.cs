using System.IO;
using System.Net.Http;
using System.Net.Sockets;
using Cove.Core.Contracts;
using ImageMagick;

namespace Cove.Files.Jobs;

/// <summary>
/// Turns a failed job's error into a plain message for the user (card F-10), such as
/// "Essay.docx is open in Microsoft Word". The technical error goes to the log and the Details button.
/// </summary>
public sealed class FailureExplainer
{
    // Windows error codes as they arrive in IOException.HResult (winerror.h, as 0x8007xxxx HRESULTs).
    private const int SharingViolation = unchecked((int)0x80070020);   // ERROR_SHARING_VIOLATION
    private const int LockViolation = unchecked((int)0x80070021);      // ERROR_LOCK_VIOLATION
    private const int HandleDiskFull = unchecked((int)0x80070027);     // ERROR_HANDLE_DISK_FULL
    private const int DiskFull = unchecked((int)0x80070070);           // ERROR_DISK_FULL

    private readonly IFileLocks _locks;
    private readonly Func<string, bool> _fileExists;

    /// <summary>Creates an explainer that asks Windows about locks and reads the real disk.</summary>
    public FailureExplainer()
        : this(new WindowsFileLocks(), File.Exists)
    {
    }

    /// <summary>Creates an explainer with custom lock checks and disk. Tests use this.</summary>
    /// <param name="locks">Finds out whether another app has a file open.</param>
    /// <param name="fileExists">True if a file still exists.</param>
    public FailureExplainer(IFileLocks locks, Func<string, bool> fileExists)
    {
        ArgumentNullException.ThrowIfNull(locks);
        ArgumentNullException.ThrowIfNull(fileExists);
        _locks = locks;
        _fileExists = fileExists;
    }

    private enum Reason
    {
        Unknown,
        Locked,
        Unsupported,
        Damaged,
        DiskFull,
        NoInternet,
        Missing,
        NotAllowed,
    }

    /// <summary>The plain message for <paramref name="job"/> failing with <paramref name="error"/>.</summary>
    public string Explain(Job job, Exception error)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(error);
        var name = NameOf(job.InputFiles);
        var verb = VerbFor(job.Kind);
        var reason = ReasonFor(error);

        // A converter that doesn't say clearly why it failed (ffmpeg, or an unknown error) may have hit
        // a file another app has open, so check the inputs themselves.
        if (reason is Reason.Locked or Reason.Unknown && FindLockedInput(job) is { } locked)
        {
            var app = _locks.FindLockingApp(locked);
            return $"{Path.GetFileName(locked)} is open in {app ?? "another app"}";
        }

        return reason switch
        {
            Reason.Unsupported => $"Cove can't {verb} {name}",
            Reason.Damaged => job.InputFiles.Count == 1 ? $"{name} looks damaged" : $"{name} look damaged",
            Reason.DiskFull => $"Not enough disk space to {verb} {name}",
            Reason.NoInternet => "No internet connection",
            Reason.Missing when FindMissingInput(job) is { } missing => $"{Path.GetFileName(missing)} was moved or deleted",
            Reason.NotAllowed => $"Windows didn't let Cove {verb} {name}",
            _ => $"Couldn't {verb} {name}",
        };
    }

    /// <summary>The verb for a kind of job, as in "Couldn't convert IMG_2041.heic".</summary>
    public static string VerbFor(JobKind kind) => kind switch
    {
        JobKind.Convert => "convert",
        JobKind.Compress => "compress",
        JobKind.Upload => "upload",
        JobKind.CopyText => "read",
        _ => "finish",
    };

    /// <summary>True if an IOException means another app has the file open.</summary>
    public static bool IsLockError(IOException error) => error.HResult is SharingViolation or LockViolation;

    // "IMG_2041.heic" for one file, "3 files" for several.
    private static string NameOf(IReadOnlyList<string> files) =>
        files.Count == 1 ? Path.GetFileName(files[0]) : $"{files.Count} files";

    // Several files that all failed for the same reason share it; mixed reasons say nothing specific.
    private static Reason ReasonFor(Exception error)
    {
        if (error is AggregateException aggregate)
        {
            var reasons = aggregate.Flatten().InnerExceptions.Select(ReasonFor).Distinct().ToList();
            return reasons.Count == 1 ? reasons[0] : reasons.Contains(Reason.Locked) ? Reason.Locked : Reason.Unknown;
        }

        // Libraries often wrap the real cause (e.g. an HTTP error inside an upload error), so look inside.
        for (Exception? current = error; current is not null; current = current.InnerException)
        {
            var reason = current switch
            {
                IOException io when IsLockError(io) => Reason.Locked,
                IOException io when io.HResult is DiskFull or HandleDiskFull => Reason.DiskFull,
                FileNotFoundException or DirectoryNotFoundException => Reason.Missing,
                UnauthorizedAccessException => Reason.NotAllowed,
                HttpRequestException or SocketException => Reason.NoInternet,
                MagickMissingDelegateErrorException or NotSupportedException => Reason.Unsupported,
                MagickCorruptImageErrorException or InvalidDataException => Reason.Damaged,
                _ => Reason.Unknown,
            };
            if (reason != Reason.Unknown)
            {
                return reason;
            }
        }

        return Reason.Unknown;
    }

    private string? FindLockedInput(Job job) => job.InputFiles.FirstOrDefault(_locks.IsLocked);

    // A "not found" error can also be about a temporary file of Cove's own; it's only "moved or
    // deleted" if one of the user's files is really gone.
    private string? FindMissingInput(Job job) => job.InputFiles.FirstOrDefault(path => !_fileExists(path));
}
