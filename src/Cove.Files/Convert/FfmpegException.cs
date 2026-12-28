namespace Cove.Files.Convert;

/// <summary>ffmpeg stopped with an error. <see cref="FfmpegRunner"/> throws it.</summary>
/// <remarks>
/// The message has no file names, because exceptions are logged above Debug (CLAUDE.md 10.3). ffmpeg's own
/// last lines, which can contain them, are in <see cref="ErrorOutput"/> and in <c>Data</c>, which
/// "Copy details" includes when the user asks for them.
/// </remarks>
public sealed class FfmpegException : Exception
{
    /// <summary>The <c>Data</c> key that holds <see cref="ErrorOutput"/>.</summary>
    public const string ErrorOutputKey = "ffmpeg output";

    /// <summary>Creates the error for an ffmpeg run that ended with <paramref name="exitCode"/>.</summary>
    public FfmpegException(int exitCode, string errorOutput)
        : base($"ffmpeg stopped with exit code {exitCode}.")
    {
        ExitCode = exitCode;
        ErrorOutput = errorOutput;
        Data[ErrorOutputKey] = errorOutput;
    }

    /// <summary>ffmpeg's exit code; anything but 0 means it failed.</summary>
    public int ExitCode { get; }

    /// <summary>The last lines ffmpeg wrote about the problem.</summary>
    public string ErrorOutput { get; }
}
