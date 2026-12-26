#if DEBUG
using Cove.UI.Files;

namespace Cove.App.Fakes;

/// <summary>
/// Made-up files for trying the Files panel by hand before it can load real ones. Debug builds only.
/// TODO(C-10): remove, once files come from IFileSource.
/// </summary>
internal static class SampleFiles
{
    private const long Kilobyte = 1024;
    private const long Megabyte = Kilobyte * Kilobyte;

    // One of each kind the panel treats differently. None of them exists on disk.
    private static readonly Dictionary<string, long> Sizes = new()
    {
        [Photo] = (long)(3.2 * Megabyte),
        [@"C:\Cove samples\IMG_2042.jpg"] = (long)(2.9 * Megabyte),
        [@"C:\Cove samples\clip.mp4"] = (long)(61.4 * Megabyte),
        [@"C:\Cove samples\Essay.docx"] = 48 * Kilobyte,
    };

    /// <summary>The photo the test alert says was downloaded.</summary>
    public const string Photo = @"C:\Cove samples\IMG_2041.heic";

    public static IReadOnlyList<string> All { get; } = [.. Sizes.Keys];

    /// <summary>A sample's made-up size, or the real size of a file dropped in or browsed for.</summary>
    public static long? ReadSize(string path) => Sizes.TryGetValue(path, out var size) ? size : FileSizes.Read(path);
}
#endif
