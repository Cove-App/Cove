using Cove.Files.Convert;

namespace Cove.Tests.Files.Convert;

public sealed class MediaArgumentsTests
{
    private const string Clip = @"C:\Videos\clip.mov";
    private const string Song = @"C:\Music\song.flac";
    private const string Output = @"C:\Videos\clip.cove-tmp-1a2b3c4d.mp4";

    [Theory]
    [InlineData("clip.mp4", "webm")]
    [InlineData("clip.MOV", "mp4")]
    [InlineData("clip.mkv", "gif")]
    [InlineData("clip.avi", "mp3")]
    [InlineData("clip.webm", "mp4")]
    [InlineData("song.mp3", "wav")]
    [InlineData("song.wav", "m4a")]
    [InlineData("song.m4a", "flac")]
    [InlineData("song.flac", "mp3")]
    [InlineData("song.ogg", "mp3")]
    public void TheCardsFormats_AreSupported(string input, string format) => Assert.True(MediaArguments.Supports(input, format));

    [Theory]
    [InlineData("song.mp3", "mp4")]     // a picture from sound only
    [InlineData("song.flac", "gif")]
    [InlineData("clip.mov", "png")]     // not this converter's
    [InlineData("photo.jpg", "mp4")]
    [InlineData("notes.txt", "mp3")]
    public void OtherPairs_AreNot(string input, string format) => Assert.False(MediaArguments.Supports(input, format));

    [Fact]
    public void EveryRun_NeverOverwrites_NeverWaitsForInput_AndReportsProgress()
    {
        var args = Build(Clip, "mp4");

        Assert.Contains("-n", args);
        Assert.Contains("-nostdin", args);
        Assert.Equal("pipe:1", After(args, "-progress"));
        Assert.DoesNotContain("-y", args);
    }

    [Fact]
    public void Paths_AreSeparateArguments_ReadAndWrittenWhereExpected()
    {
        var args = Build(@"C:\My Videos\clip; del *.mov", "mp4");

        Assert.Equal(@"C:\My Videos\clip; del *.mov", After(args, "-i"));
        Assert.Equal(Output, args[^1]);
    }

    [Fact]
    public void Mp4_UsesH264AndAac_AndPlaysEverywhere()
    {
        var args = Build(Clip, "mp4");

        Assert.Equal("libx264", After(args, "-c:v"));
        Assert.Equal("aac", After(args, "-c:a"));
        Assert.Equal("yuv420p", After(args, "-pix_fmt"));
        Assert.Equal("+faststart", After(args, "-movflags"));
        Assert.Equal("0:a:0?", args[args.LastIndexOf("-map") + 1]);   // a silent video still converts
    }

    [Fact]
    public void Video_IsRoundedToEvenSizes_AndOnlyEverShrunk()
    {
        Assert.Equal("scale=trunc(iw/2)*2:trunc(ih/2)*2", After(Build(Clip, "mp4"), "-vf"));

        var limited = After(Build(Clip, "webm", new ConvertOptions("webm", MaxWidth: 1280)), "-vf");
        Assert.Contains("'min(iw,1280)'", limited);
        Assert.Contains("force_divisible_by=2", limited);
    }

    [Fact]
    public void Webm_UsesVp9AndOpus()
    {
        var args = Build(Clip, "webm");

        Assert.Equal("libvpx-vp9", After(args, "-c:v"));
        Assert.Equal("libopus", After(args, "-c:a"));
    }

    [Theory]
    [InlineData("mp3", "libmp3lame")]
    [InlineData("m4a", "aac")]
    [InlineData("wav", "pcm_s16le")]
    [InlineData("flac", "flac")]
    public void SoundOnly_DropsThePicture_AndUsesTheRightEncoder(string format, string encoder)
    {
        var args = Build(Song, format);

        Assert.Contains("-vn", args);
        Assert.Equal(encoder, After(args, "-c:a"));
    }

    [Fact]
    public void Gif_UsesItsOwnPalette_TheDefaultsAndTheFirstTenSeconds()
    {
        var args = Build(Clip, "gif");

        var filter = After(args, "-vf");
        Assert.StartsWith($"fps={MediaArguments.DefaultGifFrameRate},scale='min(iw,{MediaArguments.DefaultGifWidth})'", filter);
        Assert.Contains("palettegen", filter);
        Assert.Contains("paletteuse", filter);
        Assert.Contains("-an", args);
        Assert.Equal("0", After(args, "-ss"));
        Assert.Equal("10", After(args, "-t"));
        Assert.True(args.IndexOf("-ss") < args.IndexOf("-i"), "Seeking before -i jumps straight to the start.");
    }

    [Fact]
    public void Gif_UsesTheJobsStartEndFrameRateAndWidth()
    {
        var args = Build(Clip, "gif", new ConvertOptions("gif", MaxWidth: 320, Start: 12.5, End: 17.5, FrameRate: 24));

        Assert.Equal("12.5", After(args, "-ss"));
        Assert.Equal("5", After(args, "-t"));
        Assert.StartsWith("fps=24,scale='min(iw,320)'", After(args, "-vf"));
    }

    [Fact]
    public void Numbers_UseADot_WhateverThePcsLanguage()
    {
        var before = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");

            Assert.Equal("1.25", After(Build(Clip, "gif", new ConvertOptions("gif", Start: 1.25)), "-ss"));
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = before;
        }
    }

    [Fact]
    public void AnUnsupportedPair_Throws() =>
        Assert.Throws<NotSupportedException>(() => MediaArguments.Build(Song, Output, new ConvertOptions("mp4")));

    [Fact]
    public void ProgressIsMeasured_AgainstTheWholeFile_OrThePartAGifCovers()
    {
        var minute = TimeSpan.FromMinutes(1);

        Assert.Equal(minute, MediaArguments.OutputDuration(minute, new ConvertOptions("mp4")));
        Assert.Equal(TimeSpan.FromSeconds(10), MediaArguments.OutputDuration(minute, new ConvertOptions("gif")));
        Assert.Equal(TimeSpan.FromSeconds(5), MediaArguments.OutputDuration(minute, new ConvertOptions("gif", Start: 55)));
        Assert.Equal(TimeSpan.Zero, MediaArguments.OutputDuration(minute, new ConvertOptions("gif", Start: 90)));
    }

    private static List<string> Build(string input, string format, ConvertOptions? options = null) =>
        MediaArguments.Build(input, Output, options ?? new ConvertOptions(format)).ToList();

    private static string After(List<string> args, string option)
    {
        int index = args.IndexOf(option);
        Assert.True(index >= 0 && index < args.Count - 1, $"{option} is missing.");
        return args[index + 1];
    }
}
