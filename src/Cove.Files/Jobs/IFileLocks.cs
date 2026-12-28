namespace Cove.Files.Jobs;

/// <summary>
/// Finds out whether another app has a file open, for <see cref="FailureExplainer"/>.
/// <see cref="WindowsFileLocks"/> asks Windows; tests use a fake.
/// </summary>
public interface IFileLocks
{
    /// <summary>True if the file exists but can't be read because another app has it open.</summary>
    bool IsLocked(string path);

    /// <summary>The name of an app that has the file open, such as "Microsoft Word", or null if Windows can't say.</summary>
    string? FindLockingApp(string path);
}
