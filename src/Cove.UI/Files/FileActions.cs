using System.IO;
using Cove.Core.Contracts;

namespace Cove.UI.Files;

/// <summary>
/// What each Files action is called and which files it works on. Modules can't reference each other,
/// so this repeats what the file engine supports (cards F-03, F-09, F-11, F-12, F-14): change both together.
/// </summary>
public static class FileActions
{
    private static readonly FormatChoice[] PhotoFormats =
        [new("jpg", "JPG"), new("png", "PNG"), new("webp", "WebP"), new("pdf", "PDF")];

    private static readonly FormatChoice[] VideoFormats =
        [new("mp4", "MP4"), new("webm", "WebM"), new("gif", "GIF"), new("mp3", "MP3")];

    private static readonly FormatChoice[] AudioFormats =
        [new("mp3", "MP3"), new("wav", "WAV"), new("m4a", "M4A"), new("flac", "FLAC")];

    /// <summary>The action's name on its tile, in the title and on the main button.</summary>
    public static string NameOf(JobKind action) => action == JobKind.CopyText ? "Copy text" : action.ToString();

    /// <summary>What the progress pill says while the action runs, before the file's name or "3 files".</summary>
    public static string RunningNameOf(JobKind action) => action switch
    {
        JobKind.Convert => "Converting",
        JobKind.Compress => "Compressing",
        JobKind.Upload => "Uploading",
        JobKind.CopyText => "Reading text from",
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, "This action has no running name."),
    };

    /// <summary>What a file is, from its extension. The file itself isn't opened.</summary>
    public static FileKind KindOf(string path) => FormatOf(path) switch
    {
        "jpg" or "png" or "webp" or "heic" or "bmp" or "gif" or "tiff" => FileKind.Photo,
        "mp4" or "mov" or "mkv" or "avi" or "webm" => FileKind.Video,
        "mp3" or "wav" or "m4a" or "flac" or "ogg" => FileKind.Audio,
        "pdf" => FileKind.Pdf,
        _ => FileKind.Other,
    };

    /// <summary>A file's format as jobs name it: lowercase, no dot, and one name for ".jpg" and ".jpeg".</summary>
    public static string FormatOf(string path) => Path.GetExtension(path).TrimStart('.').ToLowerInvariant() switch
    {
        "jpeg" => "jpg",
        "tif" => "tiff",
        var extension => extension,
    };

    /// <summary>Whether the action can do anything with this kind of file.</summary>
    public static bool Supports(JobKind action, FileKind kind) => action switch
    {
        JobKind.Convert => FormatsFor(kind).Count > 0,
        JobKind.Compress => kind is FileKind.Photo or FileKind.Video,
        JobKind.CopyText => kind is FileKind.Photo or FileKind.Pdf,
        JobKind.Upload => true,
        _ => false,
    };

    /// <summary>The formats this kind of file can become, the most likely one first.</summary>
    public static IReadOnlyList<FormatChoice> FormatsFor(FileKind kind) => kind switch
    {
        FileKind.Photo => PhotoFormats,
        FileKind.Video => VideoFormats,
        FileKind.Audio => AudioFormats,
        _ => [],
    };
}
