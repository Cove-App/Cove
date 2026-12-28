using System.IO;

namespace Cove.UI.Kit;

/// <summary>Which icon a file gets in a list, from its extension.</summary>
public static class FileTypeGlyphs
{
    /// <summary>
    /// The icon for a file name or path; a plain page for a type not listed. Only the name is looked
    /// at, never the file.
    /// </summary>
    public static string For(string? fileName) => Path.GetExtension(fileName)?.ToLowerInvariant() switch
    {
        ".jpg" or ".jpeg" or ".png" or ".webp" or ".gif" or ".bmp" or ".tif" or ".tiff" or ".heic" or ".heif"
            or ".avif" or ".svg" or ".ico" => Glyphs.Picture,
        ".mp4" or ".mov" or ".mkv" or ".avi" or ".webm" or ".wmv" or ".m4v" => Glyphs.VideoFile,
        ".mp3" or ".wav" or ".flac" or ".m4a" or ".aac" or ".ogg" or ".opus" or ".wma" => Glyphs.AudioFile,
        ".pdf" => Glyphs.Pdf,
        ".doc" or ".docx" or ".odt" or ".rtf" or ".txt" or ".md" or ".ppt" or ".pptx" or ".xls" or ".xlsx"
            or ".csv" => Glyphs.Document,
        _ => Glyphs.OtherFile,
    };
}
