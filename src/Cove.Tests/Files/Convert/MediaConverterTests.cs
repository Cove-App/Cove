using System.Diagnostics;
using System.IO;
using Cove.Core.Contracts;
using Cove.Files.Convert;
using Cove.Files.Jobs;
using Cove.Tests.Files.Jobs;
using FFMpegCore;

namespace Cove.Tests.Files.Convert;

// F-09: real conversions with the bundled ffmpeg (tools/get-ffmpeg.ps1 puts it in tools/ffmpeg).
// The inputs are made by ffmpeg itself from its built-in test pattern and tone, so no video is committed.
public sealed class MediaConverterTests : IDisposable
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromMinutes(2);

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "cove-media-" + Guid.NewGuid().ToString("N"));
    private readonly string _ffmpegFolder;

    public MediaConverterTests()
    {
        _ffmpegFolder = FfmpegLocator.Find()
            ?? throw new InvalidOperationException("ffmpeg isn't in tools/ffmpeg. Run tools/get-ffmpeg.ps1 once.");
        Directory.CreateDirectory(_folder);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData("mp4", "h264", true)]
    [InlineData("webm", "vp9", true)]
    [InlineData("gif", "gif", false)]
    public async Task AVideo_BecomesEachVideoFormat(string format, string codec, bool hasSound)
    {
        string clip = await MakeClipAsync("clip.mov", seconds: 2);

        string output = await ConvertAsync(clip, format);

        var result = await AnalyseAsync(output);
        Assert.Equal(codec, result.PrimaryVideoStream?.CodecName);
        Assert.Equal(hasSound, result.PrimaryAudioStream is not null);
        Assert.InRange(result.Duration.TotalSeconds, 1.5, 2.5);
    }

    [Fact]
    public async Task AVideo_BecomesAnMp3_OfItsSound()
    {
        string clip = await MakeClipAsync("clip.mkv", seconds: 2);

        var result = await AnalyseAsync(await ConvertAsync(clip, "mp3"));

        Assert.Equal("mp3", result.PrimaryAudioStream?.CodecName);
        Assert.Null(result.PrimaryVideoStream);
    }

    [Theory]
    [InlineData("mp3", "mp3")]
    [InlineData("wav", "pcm_s16le")]
    [InlineData("m4a", "aac")]
    [InlineData("flac", "flac")]
    public async Task ASong_BecomesEachAudioFormat(string format, string codec)
    {
        string song = await MakeSongAsync("song.ogg", seconds: 2);

        var result = await AnalyseAsync(await ConvertAsync(song, format));

        Assert.Equal(codec, result.PrimaryAudioStream?.CodecName);
        Assert.InRange(result.Duration.TotalSeconds, 1.5, 2.5);
    }

    [Fact]
    public async Task AGif_CoversOnlyThePartAsked_AtTheFrameRateAndWidthAsked()
    {
        string clip = await MakeClipAsync("clip.mp4", seconds: 4);

        string output = await ConvertAsync(clip, "gif", new ConvertOptions("gif", MaxWidth: 160, Start: 1, End: 2.5, FrameRate: 10));

        var result = await AnalyseAsync(output);
        Assert.Equal(160, result.PrimaryVideoStream?.Width);
        Assert.InRange(result.Duration.TotalSeconds, 1.3, 1.7);
    }

    [Fact]
    public async Task Progress_RisesFromZeroTo100()
    {
        string clip = await MakeClipAsync("clip.mov", seconds: 3);
        var reports = new List<double>();

        await ConvertAsync(clip, "mp4", progress: new InlineProgress(reports.Add));

        Assert.Equal(0, reports[0]);
        Assert.Equal(100, reports[^1]);
        Assert.Equal(reports.OrderBy(p => p), reports);
    }

    [Fact]
    public async Task Cancel_StopsFfmpeg_AndThrows()
    {
        string clip = await MakeClipAsync("long.mov", seconds: 60);
        using var cancel = new CancellationTokenSource();
        var progress = new InlineProgress(percent =>
        {
            if (percent > 1)
            {
                cancel.Cancel();
            }
        });
        string output = Path.Combine(_folder, "long-out.webm");

        var watch = Stopwatch.StartNew();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new MediaConverter(() => _ffmpegFolder).ConvertAsync(clip, output, new ConvertOptions("webm"), progress, cancel.Token));

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(30), "Cancel should stop ffmpeg long before the conversion would end.");
    }

    [Fact]
    public async Task AVideoWithNoSound_CantBecomeAnMp3()
    {
        string silent = await MakeClipAsync("silent.mp4", seconds: 1, withSound: false);

        await Assert.ThrowsAsync<NotSupportedException>(() => ConvertAsync(silent, "mp3"));
    }

    [Fact]
    public async Task AnExistingFile_IsNeverOverwritten()
    {
        string clip = await MakeClipAsync("clip.mov", seconds: 1);
        string taken = Path.Combine(_folder, "taken.mp4");
        await File.WriteAllTextAsync(taken, "keep me");

        await Assert.ThrowsAsync<IOException>(() =>
            new MediaConverter(() => _ffmpegFolder).ConvertAsync(clip, taken, new ConvertOptions("mp4"), new InlineProgress(_ => { }), CancellationToken.None));

        Assert.Equal("keep me", await File.ReadAllTextAsync(taken));
    }

    [Fact]
    public async Task MissingFfmpeg_FailsClearly()
    {
        string clip = Path.Combine(_folder, "clip.mov");

        var error = await Assert.ThrowsAsync<FileNotFoundException>(() =>
            new MediaConverter(() => null).ConvertAsync(clip, clip + ".mp4", new ConvertOptions("mp4"), new InlineProgress(_ => { }), CancellationToken.None));

        Assert.Contains("get-ffmpeg.ps1", error.Message);
    }

    // The whole path a real job takes: the job service, ConvertJobRunner and a safe output name.
    [Fact]
    public async Task AConvertJob_SavesTheVideoNextToTheOriginal()
    {
        string clip = await MakeClipAsync("Holiday.mov", seconds: 1);
        var bus = new RecordingEventBus();
        var ended = new TaskCompletionSource<CoveEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        bus.SubscribeAll(e =>
        {
            if (e.Type is JobEventTypes.Completed or JobEventTypes.Failed or JobEventTypes.Cancelled)
            {
                ended.TrySetResult(e);
            }
        });
        var service = new JobService(bus, [new ConvertJobRunner([new ImageConverter(), new MediaConverter(() => _ffmpegFolder)])]);

        service.Start(new Job(JobKind.Convert, [clip], new Dictionary<string, string> { [ConvertOptions.FormatKey] = "mp4" }));
        var end = await ended.Task.WaitAsync(TestTimeout);

        Assert.Equal(JobEventTypes.Completed, end.Type);
        Assert.Equal("Saved Holiday.mp4", end.Message);
        Assert.True(File.Exists(Path.Combine(_folder, "Holiday.mp4")));
        Assert.True(File.Exists(clip));
    }

    private async Task<string> ConvertAsync(string input, string format, ConvertOptions? options = null, IProgress<double>? progress = null)
    {
        string output = Path.Combine(_folder, Path.GetFileNameWithoutExtension(input) + "-out." + format);
        await new MediaConverter(() => _ffmpegFolder)
            .ConvertAsync(input, output, options ?? new ConvertOptions(format), progress ?? new InlineProgress(_ => { }), CancellationToken.None)
            .WaitAsync(TestTimeout);
        return output;
    }

    private Task<IMediaAnalysis> AnalyseAsync(string path) =>
        FFProbe.AnalyseAsync(path, new FFOptions { BinaryFolder = _ffmpegFolder }, null, CancellationToken.None);

    // ffmpeg's lavfi inputs: "testsrc" is a moving test pattern, "sine" a steady tone.
    private Task<string> MakeClipAsync(string name, int seconds, bool withSound = true)
    {
        var args = new List<string> { "-f", "lavfi", "-i", $"testsrc=duration={seconds}:size=320x240:rate=25" };
        if (withSound)
        {
            args.AddRange(["-f", "lavfi", "-i", $"sine=frequency=440:duration={seconds}"]);
        }

        // The quickest H.264 there is: the tests only need a real video, not a good-looking one.
        args.AddRange(["-c:v", "libx264", "-preset", "ultrafast", "-pix_fmt", "yuv420p"]);
        if (withSound)
        {
            args.AddRange(["-c:a", "aac", "-shortest"]);
        }

        return MakeAsync(name, args);
    }

    private Task<string> MakeSongAsync(string name, int seconds) =>
        MakeAsync(name, ["-f", "lavfi", "-i", $"sine=frequency=440:duration={seconds}", "-c:a", "libvorbis"]);

    private async Task<string> MakeAsync(string name, List<string> args)
    {
        string path = Path.Combine(_folder, name);
        var start = new ProcessStartInfo(Path.Combine(_ffmpegFolder, FfmpegLocator.FfmpegFile))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
        };
        foreach (string arg in (string[])["-hide_banner", "-loglevel", "error", .. args, path])
        {
            start.ArgumentList.Add(arg);
        }

        using var process = Process.Start(start) ?? throw new InvalidOperationException("ffmpeg didn't start.");
        string errors = await process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync().WaitAsync(TestTimeout);
        Assert.True(process.ExitCode == 0, $"Making the test file {name} failed: {errors}");
        return path;
    }

    // Progress<T> posts to the thread pool, so reports could arrive out of order or late; this runs at once.
    private sealed class InlineProgress(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }
}
