using System.Globalization;
using System.IO;

namespace Cove.Files.Convert;

/// <summary>
/// Builds the ffmpeg command line for a video or audio conversion (card F-09), as a list of separate
/// arguments: no shell and no quoting by hand, so no file name can be read as an option (CLAUDE.md 11.3).
/// </summary>
/// <remarks>
/// The quality settings are ffmpeg's well-known defaults for each encoder: they look or sound the same
/// as the original to most people, at a sensible size. ffmpeg's docs: "H.264 Video Encoding Guide",
/// "VP9 Encoding Guide" and "Encode/MP3" on trac.ffmpeg.org.
/// </remarks>
public static class MediaArguments
{
    /// <summary>A GIF's frames per second when the job doesn't say (team decision, F-09).</summary>
    public const int DefaultGifFrameRate = 15;

    /// <summary>A GIF's width in pixels when the job doesn't say; smaller videos keep their size.</summary>
    public const int DefaultGifWidth = 480;

    /// <summary>How much of the video a GIF covers when the job gives no end, in seconds.</summary>
    public const double DefaultGifSeconds = 10;

    private static readonly HashSet<string> VideoInputs = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".mov", ".mkv", ".avi", ".webm",
    };

    private static readonly HashSet<string> AudioInputs = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".wav", ".m4a", ".flac", ".ogg",
    };

    private static readonly HashSet<string> VideoOutputs = new(StringComparer.OrdinalIgnoreCase) { "mp4", "webm", "gif", "mp3" };

    private static readonly HashSet<string> AudioOutputs = new(StringComparer.OrdinalIgnoreCase) { "mp3", "wav", "m4a", "flac" };

    /// <summary>Every format a video or audio file can become.</summary>
    public static IReadOnlyCollection<string> OutputFormats { get; } = VideoOutputs.Union(AudioOutputs, StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>True if <paramref name="inputPath"/> (by its extension) can become <paramref name="format"/>.</summary>
    public static bool Supports(string inputPath, string format)
    {
        var extension = Path.GetExtension(inputPath);
        return (VideoInputs.Contains(extension) && VideoOutputs.Contains(format))
            || (AudioInputs.Contains(extension) && AudioOutputs.Contains(format));
    }

    /// <summary>True if <paramref name="format"/> holds sound only, so the input must have some.</summary>
    public static bool IsAudioOnly(string format) => format is "mp3" or "wav" or "m4a" or "flac";

    /// <summary>
    /// How long the output will be: the whole input, or the part a GIF covers. Progress is measured
    /// against this.
    /// </summary>
    public static TimeSpan OutputDuration(TimeSpan inputDuration, ConvertOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (options.Format != "gif")
        {
            return inputDuration;
        }

        var (start, length) = GifRange(options);
        var left = inputDuration - TimeSpan.FromSeconds(start);
        var wanted = TimeSpan.FromSeconds(length);
        return left < wanted ? (left > TimeSpan.Zero ? left : TimeSpan.Zero) : wanted;
    }

    /// <summary>The arguments that convert <paramref name="inputPath"/> into <paramref name="outputPath"/>.</summary>
    /// <param name="inputPath">The user's file. ffmpeg only reads it.</param>
    /// <param name="outputPath">A path that doesn't exist yet; ffmpeg is told never to overwrite.</param>
    /// <param name="options">The job's options; <see cref="ConvertOptions.Format"/> picks the output.</param>
    public static IReadOnlyList<string> Build(string inputPath, string outputPath, ConvertOptions options)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        ArgumentNullException.ThrowIfNull(options);
        if (!Supports(inputPath, options.Format))
        {
            throw new NotSupportedException($"Can't convert {Path.GetExtension(inputPath)} files to {options.Format}.");
        }

        // -n: never overwrite (a second guard: MediaConverter checks first). -nostdin: never wait for a key press. -progress pipe:1: machine-readable
        // progress on standard output, which FfmpegRunner turns into a percentage.
        var args = new List<string> { "-hide_banner", "-nostdin", "-n", "-loglevel", "error", "-progress", "pipe:1", "-nostats" };

        if (options.Format == "gif")
        {
            // Before -i, so ffmpeg jumps straight to the start instead of decoding everything before it.
            var (start, length) = GifRange(options);
            args.AddRange(["-ss", Seconds(start), "-t", Seconds(length)]);
        }

        args.AddRange(["-i", inputPath]);
        args.AddRange(OutputArguments(options));
        args.Add(outputPath);
        return args;
    }

    private static IEnumerable<string> OutputArguments(ConvertOptions options) => options.Format switch
    {
        // First video stream and the first sound, if any; subtitles and other extras are left out,
        // since an MKV's subtitles would stop an MP4 from being written. yuv420p and +faststart: plays
        // on every phone and browser, and starts playing before it has fully downloaded.
        "mp4" =>
        [
            "-map", "0:v:0", "-map", "0:a:0?", "-vf", EvenScale(options),
            "-c:v", "libx264", "-preset", "medium", "-crf", "23", "-pix_fmt", "yuv420p",
            "-c:a", "aac", "-b:a", "160k", "-movflags", "+faststart", "-f", "mp4",
        ],
        "webm" =>
        [
            "-map", "0:v:0", "-map", "0:a:0?", "-vf", EvenScale(options),
            "-c:v", "libvpx-vp9", "-crf", "32", "-b:v", "0", "-row-mt", "1",
            "-c:a", "libopus", "-b:a", "128k", "-f", "webm",
        ],
        "gif" => ["-an", "-vf", GifFilter(options), "-loop", "0", "-f", "gif"],

        // Sound only: -vn drops the picture (and an MP3's cover art, which some players choke on).
        "mp3" => ["-vn", "-map", "0:a:0", "-c:a", "libmp3lame", "-q:a", "2", "-f", "mp3"],
        "m4a" => ["-vn", "-map", "0:a:0", "-c:a", "aac", "-b:a", "192k", "-f", "ipod"],
        "wav" => ["-vn", "-map", "0:a:0", "-c:a", "pcm_s16le", "-f", "wav"],
        "flac" => ["-vn", "-map", "0:a:0", "-c:a", "flac", "-f", "flac"],
        _ => throw new NotSupportedException($"Cove can't convert to {options.Format}."),
    };

    // H.264 and VP9 with yuv420p need even sizes, so round down to even. Shrinks to fit MaxWidth and
    // MaxHeight, keeping the shape, but never makes a video bigger.
    private static string EvenScale(ConvertOptions options)
    {
        if (options.MaxWidth is null && options.MaxHeight is null)
        {
            return "scale=trunc(iw/2)*2:trunc(ih/2)*2";
        }

        var width = options.MaxWidth is { } w ? $"'min(iw,{w})'" : "iw";
        var height = options.MaxHeight is { } h ? $"'min(ih,{h})'" : "ih";
        return $"scale=w={width}:h={height}:force_original_aspect_ratio=decrease:force_divisible_by=2";
    }

    // One pass with two branches: palettegen picks the 256 colours that suit this clip, paletteuse
    // draws every frame with them. Without it a GIF gets the banding of a generic palette.
    private static string GifFilter(ConvertOptions options)
    {
        var frameRate = options.FrameRate ?? DefaultGifFrameRate;
        var width = options.MaxWidth ?? DefaultGifWidth;
        return $"fps={frameRate},scale='min(iw,{width})':-1:flags=lanczos,split[a][b];"
            + "[a]palettegen=stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=5:diff_mode=rectangle";
    }

    private static (double Start, double Length) GifRange(ConvertOptions options)
    {
        var start = options.Start ?? 0;
        var end = options.End ?? start + DefaultGifSeconds;
        return (start, end - start);
    }

    // Invariant culture: "12.5", never "12,5", whatever the PC's language.
    private static string Seconds(double seconds) => seconds.ToString("0.###", CultureInfo.InvariantCulture);
}
