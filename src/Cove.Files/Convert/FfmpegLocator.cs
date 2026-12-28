using System.IO;

namespace Cove.Files.Convert;

/// <summary>
/// Finds the bundled ffmpeg: never one on PATH (CLAUDE.md 7). It lives in a <c>tools\ffmpeg</c> folder:
/// next to Cove.exe once installed, or in the repo during development, where tools/get-ffmpeg.ps1 puts it.
/// </summary>
public static class FfmpegLocator
{
    /// <summary>The program that converts.</summary>
    public const string FfmpegFile = "ffmpeg.exe";

    /// <summary>The program that reads a file's length and streams, used by FFMpegCore's FFProbe.</summary>
    public const string FfprobeFile = "ffprobe.exe";

    /// <summary>The folder holding <see cref="FfmpegFile"/> and <see cref="FfprobeFile"/>, or null if there is none.</summary>
    public static string? Find() => Find(AppContext.BaseDirectory, File.Exists);

    /// <summary>
    /// Looks for <c>tools\ffmpeg</c> in <paramref name="startFolder"/>, then in each folder above it, so a
    /// development build (src\Cove.App\bin\Debug\...) finds the repo's copy. Tests pass their own disk.
    /// </summary>
    /// <returns>The folder, or null if no folder has both programs.</returns>
    public static string? Find(string startFolder, Func<string, bool> fileExists)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(startFolder);
        ArgumentNullException.ThrowIfNull(fileExists);
        for (var folder = new DirectoryInfo(startFolder); folder is not null; folder = folder.Parent)
        {
            var candidate = Path.Combine(folder.FullName, "tools", "ffmpeg");
            if (fileExists(Path.Combine(candidate, FfmpegFile)) && fileExists(Path.Combine(candidate, FfprobeFile)))
            {
                return candidate;
            }
        }

        return null;
    }
}
