using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using Cove.Core.Contracts;
using Serilog;

namespace Cove.Files.Jobs;

/// <summary>
/// Runs file jobs in the background, at most <see cref="MaxConcurrentJobs"/> at a time; the rest wait.
/// Each <see cref="JobKind"/> is done by an <see cref="IJobRunner"/>. This class owns the queue,
/// cancellation and the job events on the event bus.
/// </summary>
public sealed class JobService : IJobService
{
    /// <summary>How many jobs run at once (CLAUDE.md 11.3).</summary>
    public const int MaxConcurrentJobs = 2;

    /// <summary>Published after "Copy details" put a failure's technical error on the clipboard.</summary>
    public const string DetailsCopiedEventType = "files.details-copied";

    /// <summary>The Files module's id, used as the source of every job event.</summary>
    private const string SourceId = "files";

    private readonly IEventBus _bus;
    private readonly IReadOnlyDictionary<JobKind, IJobRunner> _runners;
    private readonly SemaphoreSlim _slots = new(MaxConcurrentJobs, MaxConcurrentJobs);
    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _jobs = new();
    private readonly FailureExplainer _explainer;
    private readonly Action<string> _copyText;
    private readonly Action<Job> _retry;

    /// <summary>Creates the service, explaining failures with Windows' help and copying to the real clipboard.</summary>
    /// <param name="bus">Where job events are published.</param>
    /// <param name="runners">One runner per kind of job.</param>
    /// <param name="retry">
    /// What a failure's Retry button does with the job, called on the UI thread. The app passes its own, so
    /// it knows about the new job and can show and cancel it. Left out, Retry just starts the job again.
    /// </param>
    public JobService(IEventBus bus, IEnumerable<IJobRunner> runners, Action<Job>? retry = null)
        : this(bus, runners, new FailureExplainer(), Clipboard.SetText, retry)
    {
    }

    /// <summary>Creates the service with a custom explainer and clipboard. Tests use this.</summary>
    /// <param name="bus">Where job events are published.</param>
    /// <param name="runners">One runner per kind of job.</param>
    /// <param name="explainer">Turns a failure into a plain message.</param>
    /// <param name="copyText">Puts text on the clipboard; called on the UI thread.</param>
    /// <param name="retry">What Retry does with the job. Left out, it just starts the job again.</param>
    public JobService(
        IEventBus bus,
        IEnumerable<IJobRunner> runners,
        FailureExplainer explainer,
        Action<string> copyText,
        Action<Job>? retry = null)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(runners);
        ArgumentNullException.ThrowIfNull(explainer);
        ArgumentNullException.ThrowIfNull(copyText);
        _bus = bus;
        _runners = runners.ToDictionary(runner => runner.Kind);
        _explainer = explainer;
        _copyText = copyText;
        _retry = retry ?? (job => Start(job));
    }

    /// <inheritdoc />
    public Guid Start(Job job)
    {
        ArgumentNullException.ThrowIfNull(job);
        var jobId = Guid.NewGuid();
        var cancellation = new CancellationTokenSource();
        _jobs[jobId] = cancellation;

        // Fire and forget on purpose: RunJobAsync catches everything and reports through the bus.
        _ = Task.Run(() => RunJobAsync(jobId, job, cancellation.Token));
        return jobId;
    }

    /// <inheritdoc />
    public void Cancel(Guid jobId)
    {
        if (_jobs.TryGetValue(jobId, out var cancellation))
        {
            cancellation.Cancel();
        }
    }

    private async Task RunJobAsync(Guid jobId, Job job, CancellationToken cancellationToken)
    {
        try
        {
            // Waits here while two other jobs are running. Cancelling while queued ends the wait.
            await _slots.WaitAsync(cancellationToken);
            try
            {
                if (!_runners.TryGetValue(job.Kind, out var runner))
                {
                    throw new NotSupportedException($"No runner registered for {job.Kind} jobs.");
                }

                var progress = new JobProgressReporter(jobId, _bus, SourceId);
                progress.Report(0);
                JobOutput output = await runner.RunAsync(job, progress, cancellationToken);
                PublishCompleted(jobId, job, output);
            }
            finally
            {
                _slots.Release();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            PublishCancelled(jobId);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Job {JobId} ({Kind}) failed", jobId, job.Kind);
            PublishFailed(jobId, job, ex);
        }
        finally
        {
            // Not disposed: a CancellationTokenSource without timers holds no resources,
            // and disposing it here could race with a late Cancel call.
            _jobs.TryRemove(jobId, out _);
        }
    }

    private void PublishCompleted(Guid jobId, Job job, JobOutput output)
    {
        var result = new JobResult(jobId, true, output.OutputPaths, output.Link, output.CopiedText, null);
        string message = output.OutputPaths.Count switch
        {
            0 => "Done",
            1 => $"Saved {Path.GetFileName(output.OutputPaths[0])}",
            var count => $"Saved {count} files",
        };

        // Some files failed but the rest were saved: still a Completed job, but the user must hear about it.
        // JobResult has no list of failed files (a contract change), so the message is the only place.
        if (output.FailedFiles.Count > 0)
        {
            string failed = output.FailedFiles.Count == 1
                ? Path.GetFileName(output.FailedFiles[0])
                : $"{output.FailedFiles.Count} files";
            message = $"{message}. Couldn't {FailureExplainer.VerbFor(job.Kind)} {failed}";
        }

        _bus.Publish(new CoveEvent(JobEventTypes.Completed, SourceId, AlertPriority.JobCompleted, message, result));
    }

    // Every failure offers Retry, and Copy details for bug reports (card F-10).
    private void PublishFailed(Guid jobId, Job job, Exception error)
    {
        string message = Explain(job, error);
        var result = new JobResult(jobId, false, [], null, null, message);
        var retry = new CoveAction("Retry", () =>
        {
            _retry(job);
            return Task.CompletedTask;
        });
        var copyDetails = new CoveAction("Copy details", () =>
        {
            CopyDetails(job, error);
            return Task.CompletedTask;
        });
        _bus.Publish(new CoveEvent(JobEventTypes.Failed, SourceId, AlertPriority.JobFailed, message, result)
        {
            Actions = [retry, copyDetails],
        });
    }

    private string Explain(Job job, Exception error)
    {
        try
        {
            return _explainer.Explain(job, error);
        }
        catch (Exception ex)
        {
            // The failure must still reach the user, even if explaining it went wrong.
            Log.Warning(ex, "Couldn't explain a failed {Kind} job", job.Kind);
            return $"Couldn't {FailureExplainer.VerbFor(job.Kind)} {(job.InputFiles.Count == 1 ? Path.GetFileName(job.InputFiles[0]) : $"{job.InputFiles.Count} files")}";
        }
    }

    // Runs on the UI thread, when the user presses the button. The details are what a bug report needs;
    // they can contain the user's file paths, which is fine: the user chose to copy them.
    private void CopyDetails(Job job, Exception error)
    {
        string details = $"Cove {job.Kind} job, {job.InputFiles.Count} file(s){Environment.NewLine}{error}{ExtraDetails(error)}";
        string message;
        try
        {
            _copyText(details);
            message = "Error details copied";
        }
        catch (Exception ex) when (ex is COMException or ExternalException)
        {
            // Another app can hold the clipboard for a moment.
            Log.Warning(ex, "Couldn't copy the error details");
            message = "Couldn't copy the details. Try again";
        }

        _bus.Publish(new CoveEvent(DetailsCopiedEventType, SourceId, AlertPriority.FilesCopied, message));
    }

    // What a tool said about the failure, kept in the error's Data rather than its message so it stays
    // out of the logs (e.g. ffmpeg's last lines, which can name files). Exception.ToString leaves Data out.
    private static string ExtraDetails(Exception error)
    {
        var extra = new System.Text.StringBuilder();
        foreach (System.Collections.DictionaryEntry entry in error.Data)
        {
            extra.Append(Environment.NewLine).Append(entry.Key).Append(':').Append(Environment.NewLine).Append(entry.Value);
        }

        return extra.ToString();
    }

    private void PublishCancelled(Guid jobId)
    {
        var result = new JobResult(jobId, false, [], null, null, null);

        // No Message: a cancel the user asked for never becomes an Alert.
        _bus.Publish(new CoveEvent(
            Type: JobEventTypes.Cancelled,
            Source: SourceId,
            Priority: AlertPriority.JobCompleted,
            Message: null,
            Data: result));
    }
}