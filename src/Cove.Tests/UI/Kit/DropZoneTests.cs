using System.Windows;
using Cove.Tests.TestSupport;
using Cove.UI.Kit;

namespace Cove.Tests.UI.Kit;

public sealed class DropZoneTests
{
    [Theory]
    [InlineData(0, "Drop files here")]
    [InlineData(1, "Drop to add 1 file")]
    [InlineData(3, "Drop to add 3 files")]
    public void Message_CountsTheFiles(int fileCount, string expected)
    {
        Assert.Equal(expected, DropZone.MessageFor(fileCount));
    }

    [Fact]
    public void FilesIn_ReturnsThePathsOfDraggedFiles()
    {
        var paths = new[] { @"C:\Photos\IMG_2041.heic", @"C:\Photos\IMG_2042.heic" };

        Assert.Equal(paths, FilesIn(new DataObject(DataFormats.FileDrop, paths)));
    }

    [Fact]
    public void FilesIn_IsEmpty_ForAnythingElse()
    {
        Assert.Empty(FilesIn(new DataObject(DataFormats.UnicodeText, "IMG_2041.heic")));
    }

    [Fact]
    public void AtRest_ItAcceptsDrops_AndSaysSo()
    {
        var result = (AllowDrop: false, IsDragOver: true, Message: string.Empty);
        StaThread.Run(() =>
        {
            var zone = new DropZone();
            result = (zone.AllowDrop, zone.IsDragOver, zone.Message);
        });

        Assert.Equal((true, false, "Drop files here"), result);
    }

    private static IReadOnlyList<string> FilesIn(DataObject data)
    {
        IReadOnlyList<string> files = [];
        StaThread.Run(() => files = DropZone.FilesIn(data));
        return files;
    }
}
