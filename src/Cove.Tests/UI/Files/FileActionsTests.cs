using Cove.Core.Contracts;
using Cove.UI.Files;

namespace Cove.Tests.UI.Files;

public sealed class FileActionsTests
{
    [Fact]
    public void EveryAction_HasANameWhileItRuns()
    {
        Assert.Equal(
            new[] { "Converting", "Compressing", "Uploading", "Reading text from" },
            Enum.GetValues<JobKind>().Select(FileActions.RunningNameOf));
    }

    [Theory]
    [InlineData(@"C:\Photos\IMG_2041.HEIC", FileKind.Photo)]
    [InlineData("scan.tif", FileKind.Photo)]
    [InlineData("clip.mov", FileKind.Video)]
    [InlineData("song.flac", FileKind.Audio)]
    [InlineData("Essay.pdf", FileKind.Pdf)]
    [InlineData("Essay.docx", FileKind.Other)]
    [InlineData("LICENSE", FileKind.Other)]
    public void KindOf_GoesByTheExtension(string path, FileKind expected)
    {
        Assert.Equal(expected, FileActions.KindOf(path));
    }

    [Theory]
    [InlineData(FileKind.Photo, "Convert, Compress, Upload, CopyText")]
    [InlineData(FileKind.Video, "Convert, Compress, Upload")]
    [InlineData(FileKind.Audio, "Convert, Upload")]
    [InlineData(FileKind.Pdf, "Upload, CopyText")]
    [InlineData(FileKind.Other, "Upload")]
    public void EachKind_GetsTheActionsThatWorkOnIt(FileKind kind, string expected)
    {
        var actions = Enum.GetValues<JobKind>().Where(action => FileActions.Supports(action, kind));

        Assert.Equal(expected, string.Join(", ", actions));
    }

    [Theory]
    [InlineData("a.jpeg", "jpg")]
    [InlineData("a.JPG", "jpg")]
    [InlineData("a.tif", "tiff")]
    [InlineData("noextension", "")]
    public void FormatOf_HasOneNamePerFormat(string path, string expected)
    {
        Assert.Equal(expected, FileActions.FormatOf(path));
    }
}
