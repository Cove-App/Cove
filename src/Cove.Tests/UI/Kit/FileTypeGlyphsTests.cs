using Cove.UI.Kit;

namespace Cove.Tests.UI.Kit;

public sealed class FileTypeGlyphsTests
{
    [Theory]
    [InlineData("IMG_2041.heic", Glyphs.Picture)]
    [InlineData("clip.mp4", Glyphs.VideoFile)]
    [InlineData("song.flac", Glyphs.AudioFile)]
    [InlineData("Essay.pdf", Glyphs.Pdf)]
    [InlineData("Essay.docx", Glyphs.Document)]
    public void For_PicksTheIconForTheType(string fileName, string expected)
    {
        Assert.Equal(expected, FileTypeGlyphs.For(fileName));
    }

    [Theory]
    [InlineData("SCAN.JPG")]
    [InlineData(@"C:\Users\Sam\holiday.photos\scan.jpg")]
    [InlineData("my.report.jpg")]
    public void For_LooksOnlyAtTheLastExtension_InAnyCase(string fileName)
    {
        Assert.Equal(Glyphs.Picture, FileTypeGlyphs.For(fileName));
    }

    [Theory]
    [InlineData("archive.zip")]
    [InlineData("README")]
    [InlineData("")]
    [InlineData(null)]
    public void For_AnythingElse_IsAPlainPage(string? fileName)
    {
        Assert.Equal(Glyphs.OtherFile, FileTypeGlyphs.For(fileName));
    }
}
