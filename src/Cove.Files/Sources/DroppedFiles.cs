using System.IO;
using Serilog;

namespace Cove.Files.Sources;

/// <summary>
/// Turns what was dropped on the Files panel into the files to work on (card F-08): a dropped file is
/// kept, a dropped folder adds the files directly inside it, and its subfolders' files too if
/// <see cref="FilesSettings.IncludeSubfolders"/> is on.
/// </summary>
/// <remarks>
/// <para>
/// Shortcuts (.lnk, .url) and files marked Hidden or System (such as desktop.ini and Thumbs.db) are
/// skipped, as are hidden or system subfolders: Explorer doesn't show them either (team decision, F-08).
/// </para>
/// <para>
/// Folder links (junctions and symbolic links) are never followed, so a link back to a parent folder
/// can't loop. Folders that can't be opened are skipped. It stops at <see cref="MaxFiles"/>.
/// </para>
/// <para>It reads the disk, so call it off the UI thread.</para>
/// </remarks>
public static class DroppedFiles
{
    /// <summary>
    /// The most files one drop adds, so dropping something like a whole drive can't swamp the panel
    /// (team decision, F-08).
    /// </summary>
    public const int MaxFiles = 1000;

    private static readonly HashSet<string> ShortcutExtensions = new(StringComparer.OrdinalIgnoreCase) { ".lnk", ".url" };

    private static readonly EnumerationOptions FolderOptions = new()
    {
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
        IgnoreInaccessible = true,
        RecurseSubdirectories = false,
    };

    /// <summary>The files to add for a drop, in the order dropped, each folder's files sorted by name.</summary>
    /// <param name="paths">The dropped files and folders. Paths that no longer exist are ignored.</param>
    /// <param name="includeSubfolders">Whether a dropped folder's subfolders are searched too.</param>
    /// <returns>Full file paths, each once; at most <see cref="MaxFiles"/>.</returns>
    public static IReadOnlyList<string> Expand(IReadOnlyList<string> paths, bool includeSubfolders)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var files = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var path in paths)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                continue;
            }

            if (File.Exists(path))
            {
                AddIfWanted(new FileInfo(path), files, seen);
            }
            else if (Directory.Exists(path))
            {
                AddFolder(new DirectoryInfo(path), includeSubfolders, files, seen);
            }

            if (files.Count >= MaxFiles)
            {
                Log.Information("A drop stopped at {MaxFiles} files", MaxFiles);
                break;
            }
        }

        return files;
    }

    // Depth first, in name order, without recursion so a very deep folder tree can't overflow the stack.
    private static void AddFolder(DirectoryInfo root, bool includeSubfolders, List<string> files, HashSet<string> seen)
    {
        var folders = new Stack<DirectoryInfo>();
        folders.Push(root);
        while (folders.Count > 0 && files.Count < MaxFiles)
        {
            var folder = folders.Pop();
            try
            {
                foreach (var file in folder.EnumerateFiles("*", FolderOptions).OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
                {
                    AddIfWanted(file, files, seen);
                    if (files.Count >= MaxFiles)
                    {
                        return;
                    }
                }

                if (!includeSubfolders)
                {
                    continue;
                }

                // Reversed, so the stack hands them back in name order.
                var subfolders = folder.EnumerateDirectories("*", FolderOptions)
                    .Where(sub => !sub.Attributes.HasFlag(FileAttributes.ReparsePoint))
                    .OrderByDescending(sub => sub.Name, StringComparer.OrdinalIgnoreCase);
                foreach (var subfolder in subfolders)
                {
                    folders.Push(subfolder);
                }
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            {
                // No path in the message: folder names stay out of logs below Debug (CLAUDE.md 10.3).
                Log.Warning(ex, "Couldn't read a dropped folder");
            }
        }
    }

    private static void AddIfWanted(FileInfo file, List<string> files, HashSet<string> seen)
    {
        if (ShortcutExtensions.Contains(file.Extension)
            || (file.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0)
        {
            return;
        }

        if (seen.Add(file.FullName))
        {
            files.Add(file.FullName);
        }
    }
}
