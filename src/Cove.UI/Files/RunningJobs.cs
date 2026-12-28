using System.IO;
using Cove.Core.Contracts;
using Cove.UI.Pill;
using Serilog;

namespace Cove.UI.Files;

/// <summary>
/// Starts jobs and shows how far they are on the progress pill (SPEC.md §9) until the last one ends.
/// Everything running shares one pill: "Converting 3 files", with one percentage and one cancel button.
/// </summary>
/// <remarks>
/// <para>
/// How each job went is the engine's to say: its done and failed events carry the alert's text, and the
/// alert queue shows them.
/// </para>
/// <para>Use on the UI thread, where the bus also delivers the job events.</para>
/// </remarks>
public sealed class RunningJobs : IDisposable
{
    // Earlier than this, the time left is mostly a guess and jumps around.
    private const double MinPercentForTimeLeft = 5;
    private static readonly TimeSpan MinTimeForTimeLeft = TimeSpan.FromSeconds(3);

    private readonly IJobService _jobs;
    private readonly IProgressDisplay _display;
    private readonly TimeProvider _time;
    private readonly List<IDisposable> _subscriptions;

    // What the pill is showing: jobs that run at the same time, kept until all of them have ended.
    private readonly Dictionary<Guid, RunningJob> _batch = new();

    private PillProgress? _progress;
    private DateTimeOffset _measuredFrom;
    private double _percentThen;
    private TaskCompletionSource? _allEnded;
    private bool _stopping;

    /// <param name="jobs">Runs the jobs.</param>
    /// <param name="bus">
    /// Where job events arrive. Create this after the alert queue, so the queue hears that a job ended
    /// first: "Saved photo.jpg" then takes progress's place without the pill hiding in between.
    /// </param>
    /// <param name="display">The pill.</param>
    /// <param name="time">The clock. Leave it out for the real one; tests pass their own.</param>
    public RunningJobs(IJobService jobs, IEventBus bus, IProgressDisplay display, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(display);
        _jobs = jobs;
        _display = display;
        _time = time ?? TimeProvider.System;
        _subscriptions =
        [
            bus.Subscribe(JobEventTypes.Progress, OnProgress),
            bus.Subscribe(JobEventTypes.Completed, OnEnded),
            bus.Subscribe(JobEventTypes.Failed, OnEnded),
            bus.Subscribe(JobEventTypes.Cancelled, OnEnded),
        ];
    }

    /// <summary>Starts <paramref name="jobs"/> and shows them on the pill, together with any still running.</summary>
    public void Start(IReadOnlyList<Job> jobs)
    {
        ArgumentNullException.ThrowIfNull(jobs);
        if (_stopping || jobs.Count == 0)
        {
            return;
        }

        foreach (var job in jobs)
        {
            ForgetFailedTry(job);
            _batch.Add(_jobs.Start(job), new RunningJob(job));
        }

        // Measured afresh: jobs that join later lower the percentage, which would upset the time left.
        _measuredFrom = _time.GetUtcNow();
        _percentThen = Percent();

        // A new one each time, because cancelling greys out the button for good.
        _progress = new PillProgress(CancelAll) { Label = Describe(), Percent = _percentThen };
        _display.ShowProgress(_progress);
    }

    /// <summary>Stops everything that's running, as the pill's cancel button does.</summary>
    /// <returns>False if nothing was running.</returns>
    public bool Cancel()
    {
        if (_progress is not { } progress)
        {
            return false;
        }

        // Greyed out means they're already stopping.
        if (progress.CancelCommand.CanExecute(null))
        {
            progress.CancelCommand.Execute(null);
        }

        return true;
    }

    /// <summary>
    /// Cancels everything and waits until it has stopped, so no half-written file is left behind when
    /// Cove quits. Gives up after <paramref name="limit"/>. Nothing can be started afterwards.
    /// </summary>
    public async Task StopAsync(TimeSpan limit)
    {
        _stopping = true;
        if (_batch.Count == 0)
        {
            return;
        }

        // Continuations run later, not inside the event that ends the last job.
        _allEnded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        CancelAll();
        try
        {
            await _allEnded.Task.WaitAsync(limit, _time);
        }
        catch (TimeoutException)
        {
            Log.Warning("Some jobs hadn't stopped after {Limit}, so Cove didn't wait for them", limit);
        }
    }

    public void Dispose() => _subscriptions.ForEach(subscription => subscription.Dispose());

    private void OnProgress(CoveEvent coveEvent)
    {
        if (coveEvent.GetData<JobProgress>() is { } progress && _batch.TryGetValue(progress.JobId, out var job) && !job.HasEnded)
        {
            job.Percent = progress.Percent;
            Update();
        }
    }

    // Done, failed or cancelled: for the pill they're the same.
    private void OnEnded(CoveEvent coveEvent)
    {
        if (coveEvent.GetData<JobResult>() is not { } result || !_batch.TryGetValue(result.JobId, out var job))
        {
            return;
        }

        job.HasEnded = true;
        if (_batch.Values.Any(other => !other.HasEnded))
        {
            Update();
            return;
        }

        _batch.Clear();
        _progress = null;
        _display.HideProgress();
        _allEnded?.TrySetResult();
    }

    // Retry starts the very same job again. The new try takes the failed one's place, so its files aren't
    // counted twice while other jobs are still running.
    private void ForgetFailedTry(Job job)
    {
        foreach (var jobId in _batch.Where(other => other.Value.HasEnded && ReferenceEquals(other.Value.Job, job)).Select(other => other.Key).ToList())
        {
            _batch.Remove(jobId);
        }
    }

    private void Update()
    {
        if (_progress is { } progress)
        {
            progress.Percent = Percent();
            progress.TimeLeft = TimeLeft(progress.Percent);
        }
    }

    // Each file counts the same, so one video weighs as much as one of the ten photos next to it.
    private double Percent() =>
        _batch.Values.Sum(job => job.FileCount * (job.HasEnded ? 100 : job.Percent)) / _batch.Values.Sum(job => job.FileCount);

    // Assumes the rest goes as fast as it has so far. At 100% only saving the files is left, which takes moments.
    private TimeSpan? TimeLeft(double percent)
    {
        var elapsed = _time.GetUtcNow() - _measuredFrom;
        var done = percent - _percentThen;
        var worthShowing = percent < 100 && done >= MinPercentForTimeLeft && elapsed >= MinTimeForTimeLeft;
        return worthShowing ? elapsed * ((100 - percent) / done) : null;
    }

    // "Converting photo.heic", "Converting 3 files", or "Working on 5 files" for a mix of actions.
    private string Describe()
    {
        var kinds = _batch.Values.Select(job => job.Kind).Distinct().ToList();
        var files = _batch.Values.Sum(job => job.FileCount);
        var what = files == 1 ? _batch.Values.Single().FirstFileName : $"{files} files";
        return $"{(kinds.Count == 1 ? FileActions.RunningNameOf(kinds[0]) : "Working on")} {what}";
    }

    private void CancelAll()
    {
        // A copy: a job that ends straight away changes the batch.
        foreach (var jobId in _batch.Where(job => !job.Value.HasEnded).Select(job => job.Key).ToList())
        {
            _jobs.Cancel(jobId);
        }
    }

    private sealed class RunningJob(Job job)
    {
        public Job Job => job;

        public JobKind Kind => job.Kind;

        public int FileCount => job.InputFiles.Count;

        public string FirstFileName => Path.GetFileName(job.InputFiles[0]);

        public double Percent { get; set; }

        public bool HasEnded { get; set; }
    }
}
