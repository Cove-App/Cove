namespace Cove.Files.Sources;

/// <summary>
/// Reads the files and folders on the clipboard, such as after Ctrl+C in File Explorer (card F-07).
/// Only file paths are read: anything else on the clipboard, such as copied text, is never looked at.
/// </summary>
public interface IClipboardReader
{
    /// <summary>Reads the paths of the files and folders on the clipboard. Never throws.</summary>
    /// <param name="paths">The paths, or an empty list when the clipboard holds something else.</param>
    /// <returns>False when another app is using the clipboard right now, so try again shortly.</returns>
    bool TryRead(out IReadOnlyList<string> paths);
}
