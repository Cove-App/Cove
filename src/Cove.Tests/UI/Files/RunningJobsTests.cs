using Cove.Core.Contracts;
using Cove.Tests.Files.Jobs;
using Cove.Tests.TestSupport;
using Cove.UI.Files;
using Cove.UI.Pill;

namespace Cove.Tests.UI.Files;

public sealed class RunningJobsTests : IDisposable
{
    private readonly RecordingEventBus _bus = new();
    private readonly FakeJobService _service = new();
    private readonly FakeDisplay _display = new();
    private readonly ManualTimeProvider _time = new();
    private readonly RunningJobs _running;

    public RunningJobsTests()
    {
        _running = new RunningJobs(_service, _bus, _display, _time);
    }

    private PillProgress Shown => Assert.IsType<PillProgress>(_display.Shown);

    public void Dispose() => _running.Dispose();

    [Fact]
    public void OneFile_IsShownByName()
    {
        var job = Convert("photo.heic");

        _running.Start([job]);

        Assert.Same(job, Assert.Single(_service.Started).Job);
        Assert.Equal("Converting photo.heic", Shown.Label);
        Assert.Equal("0%", Shown.Detail);
    }

    [Fact]
    public void JobsStartedTogether_ShareOnePill()
    {
        _running.Start([Convert("a.heic", "b.heic"), Convert("clip.mp4")]);

        Assert.Equal(2, _service.Started.Count);
        Assert.Equal(1, _display.TimesShown);
        Assert.Equal("Converting 3 files", Shown.Label);
    }

    [Fact]
    public void ThePercentage_CountsEachFileTheSame()
    {
        _running.Start([Convert("a.heic", "b.heic", "c.heic"), Convert("clip.mp4")]);

        Report(0, 40);
        Assert.Equal(30, Shown.Percent); // three of the four files are 40% done

        End(0, JobEventTypes.Completed);
        Report(1, 20);
        Assert.Equal(80, Shown.Percent);
    }

    [Fact]
    public void TheTimeLeft_WaitsForAnEstimateWorthShowing()
    {
        _running.Start([Convert("clip.mp4")]);

        _time.Advance(TimeSpan.FromSeconds(2));
        Report(0, 20);
        Assert.Null(Shown.TimeLeft); // too early

        _time.Advance(TimeSpan.FromSeconds(8));
        Report(0, 4);
        Assert.Null(Shown.TimeLeft); // too little done

        Report(0, 25);
        Assert.Equal(TimeSpan.FromSeconds(30), Shown.TimeLeft);

        Report(0, 100);
        Assert.Null(Shown.TimeLeft); // nothing left to wait for
    }

    [Theory]
    [InlineData(JobEventTypes.Completed)]
    [InlineData(JobEventTypes.Failed)]
    [InlineData(JobEventTypes.Cancelled)]
    public void ThePill_StaysUntilTheLastJobEnds_HoweverItEnds(string lastEnd)
    {
        _running.Start([Convert("a.heic"), Convert("clip.mp4")]);

        End(0, JobEventTypes.Failed);
        Assert.NotNull(_display.Shown);

        End(1, lastEnd);
        Assert.Null(_display.Shown);
    }

    [Fact]
    public void Cancel_StopsEverythingStillRunning()
    {
        _running.Start([Convert("a.heic"), Convert("clip.mp4"), Convert("song.wav")]);
        End(0, JobEventTypes.Completed);

        Shown.CancelCommand.Execute(null);

        Assert.Equal(new[] { _service.Started[1].Id, _service.Started[2].Id }, _service.Cancelled);
        Assert.NotNull(_display.Shown); // until the engine says they've stopped
    }

    [Fact]
    public async Task TheCancelCommand_DoesWhatThePillsButtonDoes()
    {
        var command = new CancelJobsCommand(_running.Cancel);
        Assert.Equal(CommandResult.Fail("Nothing is running"), await command.RunAsync(string.Empty, CancellationToken.None));

        _running.Start([Convert("a.heic"), Convert("clip.mp4")]);
        Assert.Equal(CommandResult.Ok(), await command.RunAsync(string.Empty, CancellationToken.None));
        Assert.Equal(_service.Started.Select(started => started.Id), _service.Cancelled);
        Assert.False(Shown.CancelCommand.CanExecute(null)); // greyed out, as after a click

        // Again before they've stopped: nothing is cancelled twice.
        Assert.True((await command.RunAsync(string.Empty, CancellationToken.None)).Succeeded);
        Assert.Equal(2, _service.Cancelled.Count);

        End(0, JobEventTypes.Cancelled);
        End(1, JobEventTypes.Cancelled);
        Assert.False((await command.RunAsync(string.Empty, CancellationToken.None)).Succeeded);
    }

    [Fact]
    public void JobsStartedLater_JoinTheOnesStillRunning()
    {
        _running.Start([Convert("a.heic")]);
        Report(0, 50);
        Shown.CancelCommand.Execute(null);

        _running.Start([Convert("b.heic")]);

        Assert.Equal("Converting 2 files", Shown.Label);
        Assert.Equal(25, Shown.Percent);
        Assert.True(Shown.CancelCommand.CanExecute(null)); // the new one can still be cancelled
    }

    [Fact]
    public void ARetriedJob_TakesThePlaceOfItsFailedTry()
    {
        var photo = Convert("a.heic");
        _running.Start([photo, Convert("clip.mp4")]);
        Report(1, 40);
        End(0, JobEventTypes.Failed);

        _running.Start([photo]);

        Assert.Equal("Converting 2 files", Shown.Label);
        Assert.Equal(20, Shown.Percent); // the photo starts again; the video is where it was

        End(1, JobEventTypes.Completed);
        Assert.NotNull(_display.Shown); // the new try is still running
        End(2, JobEventTypes.Completed);
        Assert.Null(_display.Shown);
    }

    [Fact]
    public void JobsStartedAfterTheRestEnded_StartFromZero()
    {
        _running.Start([Convert("a.heic")]);
        End(0, JobEventTypes.Completed);

        _running.Start([Convert("b.heic")]);

        Assert.Equal("Converting b.heic", Shown.Label);
        Assert.Equal(0, Shown.Percent);
    }

    [Fact]
    public void AMixOfActions_IsShownAsWork()
    {
        _running.Start([Convert("a.heic")]);
        _running.Start([new Job(JobKind.Compress, [@"C:\clip.mp4"], new Dictionary<string, string>())]);

        Assert.Equal("Working on 2 files", Shown.Label);
    }

    [Fact]
    public void JobsStartedElsewhere_AreIgnored()
    {
        _running.Start([Convert("a.heic")]);
        var other = Guid.NewGuid();

        Publish(JobEventTypes.Progress, new JobProgress(other, 90, null));
        Publish(JobEventTypes.Completed, new JobResult(other, true, [], null, null, null));

        Assert.Equal(0, Shown.Percent);
    }

    [Fact]
    public async Task Quitting_CancelsAndWaitsForTheJobsToStop()
    {
        _running.Start([Convert("a.heic"), Convert("clip.mp4")]);

        var stopping = _running.StopAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(2, _service.Cancelled.Count);
        End(0, JobEventTypes.Cancelled);
        Assert.False(stopping.IsCompleted);

        End(1, JobEventTypes.Cancelled);
        await stopping.WaitAsync(TimeSpan.FromSeconds(10));

        // Nothing new starts while Cove quits.
        _running.Start([Convert("b.heic")]);
        Assert.Equal(2, _service.Started.Count);
    }

    [Fact]
    public async Task Quitting_DoesNotWaitForeverForAJobThatHangs()
    {
        _running.Start([Convert("a.heic")]);

        var stopping = _running.StopAsync(TimeSpan.FromSeconds(3));
        _time.Advance(TimeSpan.FromSeconds(3));

        await stopping.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [Fact]
    public void Quitting_WithNothingRunning_DoesNotWait()
    {
        Assert.True(_running.StopAsync(TimeSpan.FromSeconds(3)).IsCompleted);
    }

    private static Job Convert(params string[] names) =>
        new(JobKind.Convert, names.Select(name => @"C:\Photos\" + name).ToList(), new Dictionary<string, string> { ["format"] = "jpg" });

    private void Report(int job, double percent) =>
        Publish(JobEventTypes.Progress, new JobProgress(_service.Started[job].Id, percent, null));

    private void End(int job, string eventType) =>
        Publish(eventType, new JobResult(_service.Started[job].Id, eventType == JobEventTypes.Completed, [], null, null, null));

    private void Publish(string eventType, object data) =>
        _bus.Publish(new CoveEvent(eventType, "files", AlertPriority.JobCompleted, null, data));

    /// <summary>Records what it's asked to do; the test publishes the events a real one would.</summary>
    private sealed class FakeJobService : IJobService
    {
        public List<(Guid Id, Job Job)> Started { get; } = new();

        public List<Guid> Cancelled { get; } = new();

        public Guid Start(Job job)
        {
            Started.Add((Guid.NewGuid(), job));
            return Started[^1].Id;
        }

        public void Cancel(Guid jobId) => Cancelled.Add(jobId);
    }

    private sealed class FakeDisplay : IProgressDisplay
    {
        public PillProgress? Shown { get; private set; }

        public int TimesShown { get; private set; }

        public void ShowProgress(PillProgress progress)
        {
            Shown = progress;
            TimesShown++;
        }

        public void HideProgress() => Shown = null;
    }
}
