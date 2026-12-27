using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using Serilog;

namespace Cove.Files.Convert;

/// <summary>
/// Runs the bundled ffmpeg for one conversion: below-normal priority so the PC stays responsive
/// (CLAUDE.md 11.3), real progress from ffmpeg's own position, and Cancel stops it at once.
/// </summary>
/// <remarks>
/// Started directly rather than through FFMpegCore, which can't set the priority (team decision, F-09).
/// Docs: "ffmpeg -progress" in ffmpeg's manual, and Process.PriorityClass on Microsoft Learn.
/// </remarks>
public sealed class FfmpegRunner
{
    // ffmpeg's last lines are what a bug report needs; more than this is noise.
    private const int ErrorLinesKept = 20;

    // Progress stays under 100 until ffmpeg has finished and closed the file.
    private const double MaxPercentWhileRunning = 99;

    private readonly string _ffmpegPath;

    /// <summary>Creates a runner for the ffmpeg.exe at <paramref name="ffmpegPath"/>.</summary>
    public FfmpegRunner(string ffmpegPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ffmpegPath);
        _ffmpegPath = ffmpegPath;
    }

    /// <summary>
    /// Runs ffmpeg with <paramref name="arguments"/> and reports 0 to 100 against
    /// <paramref name="expectedDuration"/>, the length of the output.
    /// </summary>
    /// <exception cref="FfmpegException">ffmpeg failed.</exception>
    /// <exception cref="OperationCanceledException">The job was cancelled; ffmpeg has been stopped.</exception>
    public async Task RunAsync(
        IReadOnlyList<string> arguments,
        TimeSpan expectedDuration,
        IProgress<double> progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(progress);
        cancellationToken.ThrowIfCancellationRequested();

        var start = new ProcessStartInfo(_ffmpegPath)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in arguments)
        {
            // Each one is passed as it is: Windows quoting is done by .NET, never by hand.
            start.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = start };
        process.Start();
        LowerPriority(process);

        var errorLines = new Queue<string>();
        Task readErrors = ReadErrorsAsync(process.StandardError, errorLines);
        await using (cancellationToken.Register(() => Stop(process)))
        {
            await ReadProgressAsync(process.StandardOutput, expectedDuration, progress);
            await process.WaitForExitAsync(CancellationToken.None);
            await readErrors;
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (process.ExitCode != 0)
        {
            string output;
            lock (errorLines)
            {
                output = string.Join(Environment.NewLine, errorLines);
            }

            throw new FfmpegException(process.ExitCode, output);
        }

        progress.Report(100);
    }

    /// <summary>
    /// The percentage for one line of ffmpeg's -progress output, or null if the line isn't a position.
    /// ffmpeg writes its position as <c>out_time_us=12500000</c> (microseconds), or <c>N/A</c> before the
    /// first frame.
    /// </summary>
    public static double? PercentFrom(string line, TimeSpan expectedDuration)
    {
        const string Prefix = "out_time_us=";
        if (expectedDuration <= TimeSpan.Zero
            || line is null
            || !line.StartsWith(Prefix, StringComparison.Ordinal)
            || !long.TryParse(line.AsSpan(Prefix.Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out long microseconds))
        {
            return null;
        }

        // One microsecond is 10 ticks.
        double percent = microseconds * 10.0 / expectedDuration.Ticks * 100;
        return Math.Clamp(percent, 0, MaxPercentWhileRunning);
    }

    private static async Task ReadProgressAsync(StreamReader output, TimeSpan expectedDuration, IProgress<double> progress)
    {
        double last = -1;
        while (await output.ReadLineAsync() is { } line)
        {
            // Only forward real changes: ffmpeg writes a block of lines a couple of times a second.
            if (PercentFrom(line, expectedDuration) is { } percent && percent > last)
            {
                last = percent;
                progress.Report(percent);
            }
        }
    }

    private static async Task ReadErrorsAsync(StreamReader errors, Queue<string> kept)
    {
        while (await errors.ReadLineAsync() is { } line)
        {
            lock (kept)
            {
                kept.Enqueue(line);
                if (kept.Count > ErrorLinesKept)
                {
                    kept.Dequeue();
                }
            }
        }
    }

    private static void LowerPriority(Process process)
    {
        try
        {
            process.PriorityClass = ProcessPriorityClass.BelowNormal;
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            // Already finished, or Windows refused: the conversion still works, just at normal priority.
            Log.Debug(ex, "Couldn't lower ffmpeg's priority");
        }
    }

    // Runs on the thread that cancelled. ffmpeg leaves a half-written output, which SafeOutputFile deletes.
    private static void Stop(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            // It had already finished.
            Log.Debug(ex, "ffmpeg had already stopped when the job was cancelled");
        }
    }
}
