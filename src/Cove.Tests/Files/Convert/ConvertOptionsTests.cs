using Cove.Files.Convert;

namespace Cove.Tests.Files.Convert;

public sealed class ConvertOptionsTests
{
    [Fact]
    public void OnlyAFormat_UsesTheDefaults()
    {
        var options = Parse(("format", "png"));

        Assert.Equal(new ConvertOptions("png", ConvertOptions.DefaultQuality, null, null), options);
    }

    [Fact]
    public void EveryOption_IsRead()
    {
        var options = Parse(("format", "webp"), ("quality", "60"), ("maxWidth", "800"), ("maxHeight", "600"));

        Assert.Equal(new ConvertOptions("webp", 60, 800, 600), options);
    }

    [Theory]
    [InlineData("JPG")]
    [InlineData(".jpg")]
    [InlineData("jpeg")]
    [InlineData(" Jpeg ")]
    public void JpgCanBeSpelledSeveralWays(string format) => Assert.Equal("jpg", Parse(("format", format)).Format);

    [Fact]
    public void AMissingFormat_Throws() => Assert.Throws<ArgumentException>(() => Parse(("quality", "60")));

    [Theory]
    [InlineData("quality", "0")]
    [InlineData("quality", "101")]
    [InlineData("quality", "high")]
    [InlineData("maxWidth", "0")]
    [InlineData("maxHeight", "-5")]
    public void AnInvalidNumber_Throws(string key, string value) =>
        Assert.Throws<ArgumentException>(() => Parse(("format", "jpg"), (key, value)));

    [Fact]
    public void GifOptions_AreRead_InSecondsAndFramesPerSecond()
    {
        var options = Parse(("format", "gif"), ("start", "12.5"), ("end", "17.5"), ("fps", "20"), ("maxWidth", "320"));

        Assert.Equal(new ConvertOptions("gif", ConvertOptions.DefaultQuality, 320, null, 12.5, 17.5, 20), options);
    }

    [Theory]
    [InlineData("start", "-1")]
    [InlineData("start", "soon")]
    [InlineData("end", "NaN")]
    [InlineData("fps", "0")]
    [InlineData("fps", "51")]
    public void AnInvalidGifOption_Throws(string key, string value) =>
        Assert.Throws<ArgumentException>(() => Parse(("format", "gif"), (key, value)));

    [Theory]
    [InlineData("5", "5")]
    [InlineData("5", "4")]
    public void AnEndThatIsNotAfterTheStart_Throws(string start, string end) =>
        Assert.Throws<ArgumentException>(() => Parse(("format", "gif"), ("start", start), ("end", end)));

    [Fact]
    public void AnEndOfZero_WithNoStart_Throws() =>
        Assert.Throws<ArgumentException>(() => Parse(("format", "gif"), ("end", "0")));

    private static ConvertOptions Parse(params (string Key, string Value)[] options) =>
        ConvertOptions.Parse(options.ToDictionary(o => o.Key, o => o.Value));
}
