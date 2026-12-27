using System.IO;
using FFMpegCore;

namespace Cove.Files.Convert;

/// <summary>
/// Converts video and audio with the bundled ffmpeg (card F-09): video to MP4, WebM, GIF or MP3, and
/// audio to MP3, WAV, M4A or FLAC. <see cref="MediaArguments"/> decides how; <see cref="FfmpegRunner"/> runs it.
/// </summary>
public sealed class MediaConverter : IFileConverter
{
    private readonly Func<string?> _findFfmpeg;

    /// <summary>Creates a converter that uses the bundled ffmpeg in tools\ffmpeg.</summary>
    public MediaConverter()
        : this(FfmpegLocator.Find)
    {
    }

    /// <summary>Creates a converter that finds ffmpeg its own way. Tests use this.</summary>
    /// <param name="findFfmpeg">Returns the folder holding ffmpeg.exe and ffprobe.exe, or null if it's missing.</param>
    public MediaConverter(Func<string?> findFfmpeg)
    {
        ArgumentNullException.ThrowIfNull(findFfmpeg);
        _findFfmpeg = findFfmpeg;
    }

    /// <inheritdoc />
    public IReadOnlyCollection<string> OutputFormats => MediaArguments.OutputFormats;

    /// <inheritdoc />
    public bool CanConvert(string inputPath, string format) => MediaArguments.Supports(inputPath, format);

    /// <inheritdoc />
    public async Task ConvertAsync(
        string inputPath,
        string outputPath,
        ConvertOptions options,
        IProgress<double> progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(progress);
        if (!CanConvert(inputPath, options.Format))
        {
            throw new NotSupportedException($"Can't convert {Path.GetExtension(inputPath)} files to {options.Format}.");
        }

        // A plain message for the log; the user sees "Couldn't convert …" with Retry (F-10).
        string folder = _findFfmpeg()
            ?? throw new FileNotFoundException("ffmpeg isn't in tools\\ffmpeg. Run tools/get-ffmpeg.ps1.", FfmpegLocator.FfmpegFile);
        progress.Report(0);

        // Full paths, so neither can ever be mistaken for one of ffmpeg's options.
        string input = Path.GetFullPath(inputPath);
        string output = Path.GetFullPath(outputPath);

        // Checked here, not left to ffmpeg's -n: this ffmpeg build refuses to overwrite but still exits
        // with 0, which would look like success. Never overwrite a file (CLAUDE.md 10.6).
        if (File.Exists(output))
        {
            throw new IOException($"The output file {Path.GetFileName(output)} already exists.");
        }

        var probeOptions = new FFOptions { BinaryFolder = folder };
        IMediaAnalysis analysis = await FFProbe.AnalyseAsync(input, probeOptions, null, cancellationToken);
        if (MediaArguments.IsAudioOnly(options.Format) && analysis.PrimaryAudioStream is null)
        {
            throw new NotSupportedException($"This {Path.GetExtension(inputPath)} file has no sound to save as {options.Format}.");
        }

        if (!MediaArguments.IsAudioOnly(options.Format) && analysis.PrimaryVideoStream is null)
        {
            throw new NotSupportedException($"This {Path.GetExtension(inputPath)} file has no picture to save as {options.Format}.");
        }

        var arguments = MediaArguments.Build(input, output, options);
        var duration = MediaArguments.OutputDuration(analysis.Duration, options);
        await new FfmpegRunner(Path.Combine(folder, FfmpegLocator.FfmpegFile)).RunAsync(arguments, duration, progress, cancellationToken);
    }
}
