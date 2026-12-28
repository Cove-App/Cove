using System.Collections.Concurrent;
using Cove.Core.Contracts;
using Cove.Core.Events;
using Cove.Files.Jobs;
using Cove.Tests.Files.Jobs;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Cove.Tests.Core.Events;

public sealed class AlertQueueTests : IDisposable
{
    private readonly ManualUiContext _ui = new();
    private readonly ManualTimeProvider _time = new();
    private readonly FakeAlertDisplay _pill = new();
    private readonly CapturingSink _logSink = new();
    private readonly Logger _logger;
    private readonly EventBus _bus;
    private readonly AlertQueue _queue;

    public AlertQueueTests()
    {
        _logger = new LoggerConfiguration().MinimumLevel.Debug().WriteTo.Sink(_logSink).CreateLogger();
        _bus = new EventBus(_ui, _logger);
        _queue = new AlertQueue(_bus, _pill, _ui, _time, _logger);
    }

    public void Dispose()
    {
        _queue.Dispose();
        _logger.Dispose();
    }

    [Fact]
    public void EventWithAMessage_ShowsAsAnAlert()
    {
        Publish("IMG_2041.heic downloaded");

        Assert.Equal(new[] { "show IMG_2041.heic downloaded" }, _pill.Calls);
    }

    [Fact]
    public void EventWithoutAMessage_IsNeverAnAlert()
    {
        Publish(new CoveEvent(CoveEventTypes.SettingsChanged, "core", AlertPriority.FilesCopied));

        Assert.Empty(_pill.Calls);
    }

    [Fact]
    public void EquallyImportantAlerts_ShowOneAfterAnother_InArrivalOrder()
    {
        Publish("First");
        Publish("Second");
        Publish("Third");
        Assert.Equal(new[] { "show First" }, _pill.Calls);

        Wait(AlertQueue.ShowTime);
        Wait(AlertQueue.ShowTime);
        Wait(AlertQueue.ShowTime);

        // Straight from one to the next; the pill only hides after the last.
        Assert.Equal(new[] { "show First", "show Second", "show Third", "hide" }, _pill.Calls);
    }

    [Fact]
    public void Alert_HidesAfterFourSeconds()
    {
        Publish("Saved Essay.pdf");

        Wait(AlertQueue.ShowTime - TimeSpan.FromMilliseconds(100));
        Assert.DoesNotContain("hide", _pill.Calls);

        Wait(TimeSpan.FromMilliseconds(100));
        Assert.Equal("hide", _pill.Calls[^1]);
    }

    [Fact]
    public void ClickingAButton_RunsItsAction_ThenTheNextAlertShows()
    {
        var runs = 0;
        var convert = new CoveAction("Convert", () => { runs++; return Task.CompletedTask; });
        Publish("IMG_2041.heic downloaded", convert);
        Publish("Saved Essay.pdf");

        _pill.Click(convert);

        Assert.Equal(1, runs);
        Assert.Equal("show Saved Essay.pdf", _pill.Calls[^1]);
    }

    [Fact]
    public void ClickingAButton_OnTheLastAlert_HidesThePill()
    {
        var open = new CoveAction("Open", () => Task.CompletedTask);
        Publish("Saved Essay.pdf", open);

        _pill.Click(open);

        Assert.Equal(new[] { "show Saved Essay.pdf", "hide" }, _pill.Calls);
    }

    [Fact]
    public void ButtonOfAnAlertThatHasGone_DoesNothing()
    {
        var runs = 0;
        var convert = new CoveAction("Convert", () => { runs++; return Task.CompletedTask; });
        Publish("IMG_2041.heic downloaded", convert);
        Wait(AlertQueue.ShowTime);

        _pill.Click(convert);

        Assert.Equal(0, runs);
    }

    [Fact]
    public void ButtonWhoseActionThrows_IsLogged_AndTheQueueMovesOn()
    {
        var broken = new CoveAction("Open", () => throw new InvalidOperationException("Open failed"));
        Publish("Saved Essay.pdf", broken);
        Publish("Low Tide · Marlow Bay");

        _pill.Click(broken);

        Assert.Equal("show Low Tide · Marlow Bay", _pill.Calls[^1]);
        Assert.Contains(_logSink.Events, e => e.Level == LogEventLevel.Error);
    }

    [Fact]
    public void AlertStaysUpWhileItsActionRuns_AndASecondClickDoesNothing()
    {
        // On the UI thread, as in the app, so the action's continuation comes back to it.
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(_ui);
        try
        {
            var runs = 0;
            var finish = new TaskCompletionSource();
            var upload = new CoveAction("Upload", () => { runs++; return finish.Task; });
            Publish("Saved clip.mp4", upload);

            _pill.Click(upload);
            _pill.Click(upload);
            Wait(AlertQueue.ShowTime);

            Assert.Equal(1, runs);
            Assert.DoesNotContain("hide", _pill.Calls);

            finish.SetResult();
            _ui.RunAll();
            Assert.Equal("hide", _pill.Calls[^1]);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    [Fact]
    public void AlertsWhileAPanelIsOpen_AreHeld_AndOnlyTheMostImportantShowsWhenItCloses()
    {
        _pill.OpenPanel();
        Publish("Low Tide · Marlow Bay", AlertPriority.SongChanged);
        Publish("IMG_2041.heic downloaded", AlertPriority.DownloadFinished);
        Publish("Night Drive · Marlow Bay", AlertPriority.SongChanged);
        Assert.Empty(_pill.Calls);

        _pill.ClosePanel();
        Wait(AlertQueue.ShowTime);

        Assert.Equal(new[] { "show IMG_2041.heic downloaded", "hide" }, _pill.Calls);
    }

    [Fact]
    public void AmongEquallyImportantHeldAlerts_TheNewestShows()
    {
        _pill.OpenPanel();
        Publish("Low Tide · Marlow Bay", AlertPriority.SongChanged);
        Publish("Night Drive · Marlow Bay", AlertPriority.SongChanged);

        _pill.ClosePanel();

        Assert.Equal(new[] { "show Night Drive · Marlow Bay" }, _pill.Calls);
    }

    [Fact]
    public void HeldAlertOlderThanAMinute_IsDropped()
    {
        _pill.OpenPanel();
        Publish("IMG_2041.heic downloaded", AlertPriority.DownloadFinished);
        Wait(AlertQueue.HeldAlertMaxAge + TimeSpan.FromSeconds(1));
        Publish("Low Tide · Marlow Bay", AlertPriority.SongChanged);

        _pill.ClosePanel();

        Assert.Equal(new[] { "show Low Tide · Marlow Bay" }, _pill.Calls);
    }

    [Theory]
    [InlineData(AlertPriority.JobFailed, "Couldn't convert Essay.docx")]
    [InlineData(AlertPriority.TimerFinished, "Focus done")]
    public void HeldFailureOrTimerDone_StillShows_HoweverOld(AlertPriority priority, string message)
    {
        _pill.OpenPanel();
        Publish(message, priority);
        Wait(TimeSpan.FromMinutes(5));

        _pill.ClosePanel();

        Assert.Equal(new[] { $"show {message}" }, _pill.Calls);
    }

    [Fact]
    public void HeldMicInUse_IsDroppedAfterAMinute()
    {
        // If the mic is still live, the mic module raises the alert again (S-12).
        _pill.OpenPanel();
        Publish("Mic on · Discord", AlertPriority.MicInUse);
        Wait(AlertQueue.HeldAlertMaxAge + TimeSpan.FromSeconds(1));

        _pill.ClosePanel();

        Assert.Empty(_pill.Calls);
    }

    [Fact]
    public void PanelClosing_WithNothingHeld_ShowsNothing()
    {
        _pill.OpenPanel();

        _pill.ClosePanel();

        Assert.Empty(_pill.Calls);
    }

    [Fact]
    public void AlertCutOffByAPanel_IsNotShownAgain_ButOneThatArrivedMeanwhileIs()
    {
        Publish("First");
        _pill.OpenPanel(); // the panel takes the pill's place
        Publish("Second"); // waits behind First, whose countdown is still running
        Wait(AlertQueue.ShowTime); // First's time is up; Second is turned down and held

        _pill.ClosePanel();

        Assert.Equal(new[] { "show First", "show Second" }, _pill.Calls);
    }

    // "Saved" from a second job, started from the panel while the first job's "Saved" was showing.
    [Fact]
    public void AfterAPanelCutAnAlertOff_TheNextOneShowsAtOnce_ForItsFullTime()
    {
        Publish("Saved one.jpg");
        Wait(TimeSpan.FromSeconds(1));
        _pill.OpenPanel();
        _pill.ClosePanel();

        Publish("Saved two.jpg");
        Assert.Equal(new[] { "show Saved one.jpg", "show Saved two.jpg" }, _pill.Calls);

        // Past the first one's time, but not the second one's.
        Wait(AlertQueue.ShowTime - TimeSpan.FromMilliseconds(1));
        Assert.Equal(2, _pill.Calls.Count);

        Wait(TimeSpan.FromMilliseconds(1));
        Assert.Equal("hide", _pill.Calls[^1]);
    }

    [Fact]
    public void AlertsWaitingBehindOneAPanelCutOff_AreHeldToo_AndOnlyTheMostImportantShows()
    {
        Publish("Saved photo.jpg", AlertPriority.JobCompleted);
        Publish("Song", AlertPriority.SongChanged);
        _pill.OpenPanel();
        Publish("Couldn't finish clip.mp4", AlertPriority.JobFailed);

        // Before the first one's time runs out.
        _pill.ClosePanel();

        Assert.Equal(new[] { "show Saved photo.jpg", "show Couldn't finish clip.mp4" }, _pill.Calls);
        Wait(AlertQueue.UrgentShowTime);
        Assert.Equal("hide", _pill.Calls[^1]);
    }

    // The card's done-when: ten mixed alerts at once, in priority order, with duplicates merged.
    [Fact]
    public void BurstOfTenMixedAlerts_ShowsInPriorityOrder_WithDuplicatesMerged()
    {
        _bus.Publish(Song("Low Tide · Marlow Bay"));
        _bus.Publish(Download("a.zip"));
        _bus.Publish(Saved("one.jpg"));
        _bus.Publish(Download("b.zip"));
        _bus.Publish(Mic("Mic on · Discord"));
        _bus.Publish(Song("Night Drive · Marlow Bay"));
        _bus.Publish(Failure("Couldn't convert Essay.docx"));
        _bus.Publish(Saved("two.jpg"));
        _bus.Publish(TimerDone("Focus done"));
        _bus.Publish(Download("c.zip"));
        _ui.RunAll();

        // Everything is in by now. The mic, the most important, is on screen; the rest follow it.
        Assert.Equal("show Mic on · Discord", _pill.Calls[^1]);
        _pill.Calls.Clear();
        for (var i = 0; i < 6; i++)
        {
            Wait(AlertQueue.UrgentShowTime); // long enough for any of them
        }

        Assert.Equal(
            new[]
            {
                "show Focus done",
                "show Couldn't convert Essay.docx",
                "show Saved 2 files",
                "show 3 files downloaded",
                "show Night Drive · Marlow Bay",
                "hide",
            },
            _pill.Calls);
    }

    [Fact]
    public void MoreImportantAlert_TakesOverAtOnce_AndTheOtherComesBackForItsFullTime()
    {
        Publish("Song", AlertPriority.SongChanged);
        Wait(TimeSpan.FromSeconds(3));
        Publish("Focus done", AlertPriority.TimerFinished);
        Assert.Equal(new[] { "show Song", "show Focus done" }, _pill.Calls);

        Wait(AlertQueue.UrgentShowTime);
        Assert.Equal("show Song", _pill.Calls[^1]);

        Wait(AlertQueue.ShowTime - TimeSpan.FromMilliseconds(1));
        Assert.Equal("show Song", _pill.Calls[^1]);

        Wait(TimeSpan.FromMilliseconds(1));
        Assert.Equal("hide", _pill.Calls[^1]);
    }

    [Fact]
    public void AlertThatWasReplaced_ComesBackBeforeEquallyImportantOnesThatArrivedLater()
    {
        Publish("First", AlertPriority.JobCompleted);
        Publish("Second", AlertPriority.JobCompleted);
        Publish("Focus done", AlertPriority.TimerFinished);
        _pill.Calls.Clear();

        Wait(AlertQueue.UrgentShowTime);
        Wait(AlertQueue.ShowTime);

        Assert.Equal(new[] { "show First", "show Second" }, _pill.Calls);
    }

    [Fact]
    public void MoreImportantAlert_WaitsWhileAButtonsActionRuns()
    {
        // On the UI thread, as in the app, so the action's continuation comes back to it.
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(_ui);
        try
        {
            var finish = new TaskCompletionSource();
            var upload = new CoveAction("Upload", () => finish.Task);
            Publish("Saved clip.mp4", upload);
            _pill.Click(upload);

            Publish("Focus done", AlertPriority.TimerFinished);
            Assert.Equal("show Saved clip.mp4", _pill.Calls[^1]);

            finish.SetResult();
            _ui.RunAll();
            Assert.Equal(new[] { "show Saved clip.mp4", "show Focus done" }, _pill.Calls);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    [Fact]
    public void DownloadsCloseTogether_ShareTheAlertOnScreen_WhichLosesItsButtonAndStartsItsTimeAgain()
    {
        var convert = new CoveAction("Convert", () => Task.CompletedTask);
        Publish(Download("a.heic") with { Actions = [convert] });
        Wait(TimeSpan.FromSeconds(3));
        Publish(Download("b.heic") with { Actions = [convert] });

        Assert.Equal(new[] { "show a.heic downloaded", "show 2 files downloaded" }, _pill.Calls);
        Assert.Empty(_pill.LastAlert!.Actions); // a button belongs to one file

        Wait(AlertQueue.ShowTime - TimeSpan.FromMilliseconds(1));
        Assert.DoesNotContain("hide", _pill.Calls);
        Wait(TimeSpan.FromMilliseconds(1));
        Assert.Equal("hide", _pill.Calls[^1]);
    }

    [Fact]
    public void SteadyDownloads_StartANewAlert_FiveSecondsAfterTheFirst()
    {
        // At 0, 2, 4 and 6 s: the last one is too late for the first alert, though it's still showing.
        foreach (var name in new[] { "a.zip", "b.zip", "c.zip", "d.zip" })
        {
            Publish(Download(name));
            Wait(TimeSpan.FromSeconds(2));
        }

        Assert.Equal(
            new[]
            {
                "show a.zip downloaded",
                "show 2 files downloaded",
                "show 3 files downloaded",
                "show d.zip downloaded",
            },
            _pill.Calls);
    }

    [Fact]
    public void DownloadAfterTheAlertHasGone_GetsItsOwn()
    {
        Publish(Download("a.zip"));
        Wait(AlertQueue.ShowTime);
        Publish(Download("b.zip")); // within five seconds, but there's nothing left to add it to

        Assert.Equal(new[] { "show a.zip downloaded", "hide", "show b.zip downloaded" }, _pill.Calls);
    }

    [Fact]
    public void DownloadWhileTheAlertsButtonIsAtWork_GetsItsOwnAlertAfterwards()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(_ui);
        try
        {
            var finish = new TaskCompletionSource();
            var convert = new CoveAction("Convert", () => finish.Task);
            Publish(Download("a.heic") with { Actions = [convert] });
            _pill.Click(convert);

            Publish(Download("b.heic"));
            Assert.Equal(new[] { "show a.heic downloaded" }, _pill.Calls);

            finish.SetResult();
            _ui.RunAll();
            Assert.Equal("show b.heic downloaded", _pill.Calls[^1]);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    [Fact]
    public void DownloadsWhileAPanelIsOpen_ShareTheAlertThatShowsWhenItCloses()
    {
        _pill.OpenPanel();
        Publish(Download("a.zip"));
        Publish(Download("b.zip"));

        _pill.ClosePanel();

        Assert.Equal(new[] { "show 2 files downloaded" }, _pill.Calls);
    }

    [Fact]
    public void DownloadsAfterAPanelCoveredTheAlert_AreCountedWithoutTheOneAlreadySeen()
    {
        Publish(Download("a.zip"));
        _pill.OpenPanel();
        Publish(Download("b.zip"));
        Publish(Download("c.zip"));

        _pill.ClosePanel();

        Assert.Equal(new[] { "show a.zip downloaded", "show 2 files downloaded" }, _pill.Calls);
    }

    [Fact]
    public void ScreenshotAlert_IsNotCountedAsADownload()
    {
        Publish(Download("a.zip"));
        Publish(new CoveEvent(CoveEventTypes.FileArrived, "test", AlertPriority.ScreenshotSaved, "Screenshot saved"));
        Wait(AlertQueue.ShowTime);

        Assert.Equal(new[] { "show a.zip downloaded", "show Screenshot saved" }, _pill.Calls);
    }

    [Fact]
    public void FinishedJobs_ShareOneAlert_ThatCountsTheirFiles()
    {
        Publish(Saved("one.jpg"));
        Publish(Saved("two.jpg", "three.jpg", "four.jpg"));

        Assert.Equal(new[] { "show Saved one.jpg", "show Saved 4 files" }, _pill.Calls);
    }

    [Fact]
    public void JobThatCouldntConvertEveryFile_KeepsItsOwnAlert()
    {
        var partly = Saved("one.jpg", "two.jpg") with { Message = "Saved 2 files. Couldn't convert notes.png" };
        Publish(Saved("photo.jpg"));
        Publish(partly);
        Wait(AlertQueue.ShowTime);

        Assert.Equal(new[] { "show Saved photo.jpg", "show Saved 2 files. Couldn't convert notes.png" }, _pill.Calls);
    }

    // The queue recognises a plain "Saved ..." by its wording, so the two have to stay the same.
    [Fact]
    public async Task FinishedJobsFromTheRealJobService_AreMerged()
    {
        var jobEvents = new RecordingEventBus();
        var service = new JobService(jobEvents, [new FakeJobRunner { StepDelay = TimeSpan.Zero }]);
        using var ended = new CountdownEvent(2);
        jobEvents.Subscribe(JobEventTypes.Completed, _ => ended.Signal());
        service.Start(new Job(JobKind.Convert, [@"C:\Test\one.heic"], new Dictionary<string, string>()));
        service.Start(new Job(JobKind.Convert, [@"C:\Test\two.heic"], new Dictionary<string, string>()));
        Assert.True(await Task.Run(() => ended.Wait(TimeSpan.FromSeconds(10))));

        foreach (var completed in jobEvents.Events.Where(e => e.Type == JobEventTypes.Completed))
        {
            Publish(completed);
        }

        Assert.Equal("show Saved 2 files", _pill.Calls[^1]);
    }

    [Fact]
    public void Failures_AreNeverMerged_SoEachKeepsItsButton()
    {
        var retry = new CoveAction("Retry", () => Task.CompletedTask);
        Publish(Failure("Couldn't convert a.png") with { Actions = [retry] });
        Publish(Failure("Couldn't convert b.png") with { Actions = [retry] });
        Wait(AlertQueue.UrgentShowTime);

        Assert.Equal(new[] { "show Couldn't convert a.png", "show Couldn't convert b.png" }, _pill.Calls);
        Assert.Single(_pill.LastAlert!.Actions);
    }

    [Fact]
    public void TimersCloseTogether_ShareOneAlert()
    {
        Publish(TimerDone("Focus done"));
        Publish(TimerDone("Tea done"));

        Assert.Equal("show 2 timers done", _pill.Calls[^1]);
    }

    [Fact]
    public void SkippingThroughSongs_ShowsOnlyTheNewest_WithItsButton()
    {
        var open = new CoveAction("Open", () => Task.CompletedTask);
        Publish("Saved photo.jpg", AlertPriority.JobCompleted);
        Publish(Song("Low Tide · Marlow Bay"));
        Publish(Song("Night Drive · Marlow Bay") with { Actions = [open] });
        Wait(AlertQueue.ShowTime);
        Assert.Same(open, Assert.Single(_pill.LastAlert!.Actions));
        Wait(AlertQueue.ShowTime);

        Assert.Equal(new[] { "show Saved photo.jpg", "show Night Drive · Marlow Bay", "hide" }, _pill.Calls);
    }

    [Fact]
    public void MicInUse_AndMicMuted_AreDifferentAlerts()
    {
        Publish(Mic("Mic on · Discord"));
        Publish(new CoveEvent(CoveEventTypes.MicStateChanged, "test", AlertPriority.MicMuteChanged, "Mic muted"));
        Wait(AlertQueue.UrgentShowTime);

        Assert.Equal(new[] { "show Mic on · Discord", "show Mic muted" }, _pill.Calls);
    }

    [Theory]
    [InlineData(AlertPriority.MicInUse)]
    [InlineData(AlertPriority.TimerFinished)]
    [InlineData(AlertPriority.JobFailed)]
    public void UrgentAlert_StaysForEightSeconds(AlertPriority priority)
    {
        Publish("Urgent", priority);

        Wait(TimeSpan.FromSeconds(8) - TimeSpan.FromMilliseconds(1));
        Assert.DoesNotContain("hide", _pill.Calls);

        Wait(TimeSpan.FromMilliseconds(1));
        Assert.Equal("hide", _pill.Calls[^1]);
    }

    [Fact]
    public void EveryOtherAlert_StaysForFourSeconds()
    {
        AlertPriority[] urgent = [AlertPriority.MicInUse, AlertPriority.TimerFinished, AlertPriority.JobFailed];
        foreach (var priority in Enum.GetValues<AlertPriority>().Except(urgent))
        {
            _pill.Calls.Clear();
            Publish("Not urgent", priority);
            Wait(TimeSpan.FromSeconds(4));

            Assert.Equal(new[] { "show Not urgent", "hide" }, _pill.Calls);
        }
    }

    [Fact]
    public void MouseOnTheAlert_PausesItsCountdown_WhichCarriesOnWhenItLeaves()
    {
        Publish("Saved photo.jpg");
        Wait(TimeSpan.FromSeconds(3));

        _pill.MoveMouse(onAlert: true);
        Wait(TimeSpan.FromMinutes(1));
        Assert.DoesNotContain("hide", _pill.Calls);

        // One second was left.
        _pill.MoveMouse(onAlert: false);
        Wait(TimeSpan.FromMilliseconds(999));
        Assert.DoesNotContain("hide", _pill.Calls);
        Wait(TimeSpan.FromMilliseconds(1));
        Assert.Equal("hide", _pill.Calls[^1]);
    }

    [Fact]
    public void MouseOnTheAlertTwice_PausesItTwice()
    {
        Publish("Saved photo.jpg");
        for (var i = 0; i < 2; i++)
        {
            Wait(TimeSpan.FromSeconds(1));
            _pill.MoveMouse(onAlert: true);
            Wait(TimeSpan.FromSeconds(10));
            _pill.MoveMouse(onAlert: false);
        }

        // Two of its four seconds are left.
        Wait(TimeSpan.FromMilliseconds(1999));
        Assert.DoesNotContain("hide", _pill.Calls);
        Wait(TimeSpan.FromMilliseconds(1));
        Assert.Equal("hide", _pill.Calls[^1]);
    }

    // The timer had already fired, but the UI thread heard about the mouse first.
    [Fact]
    public void MouseArrivingJustAsTheTimeRunsOut_KeepsTheAlert()
    {
        Publish("Saved photo.jpg");
        _time.Advance(AlertQueue.ShowTime);
        _pill.MoveMouse(onAlert: true);
        _ui.RunAll();
        Assert.DoesNotContain("hide", _pill.Calls);

        _pill.MoveMouse(onAlert: false);
        Wait(TimeSpan.Zero);
        Assert.Equal("hide", _pill.Calls[^1]);
    }

    [Fact]
    public void MoreImportantAlert_WaitsForTheMouse_ThenTakesOver_AndTheOtherComesBack()
    {
        Publish("Saved photo.jpg", AlertPriority.JobCompleted);
        _pill.MoveMouse(onAlert: true);
        Publish("Song", AlertPriority.SongChanged);
        Publish("Focus done", AlertPriority.TimerFinished);
        Assert.Equal(new[] { "show Saved photo.jpg" }, _pill.Calls);

        _pill.MoveMouse(onAlert: false);
        Assert.Equal("show Focus done", _pill.Calls[^1]);

        Wait(AlertQueue.UrgentShowTime);
        Assert.Equal("show Saved photo.jpg", _pill.Calls[^1]);
        Wait(AlertQueue.ShowTime);
        Assert.Equal("show Song", _pill.Calls[^1]);
    }

    [Fact]
    public void DownloadWhileTheMouseIsOnOne_DoesntChangeIt_AndGetsItsOwnAlertAfterwards()
    {
        Publish(Download("a.zip"));
        _pill.MoveMouse(onAlert: true);
        Publish(Download("b.zip"));
        Publish(Download("c.zip"));
        Assert.Equal(new[] { "show a.zip downloaded" }, _pill.Calls);

        _pill.MoveMouse(onAlert: false);
        Wait(AlertQueue.ShowTime);

        Assert.Equal(new[] { "show a.zip downloaded", "show 2 files downloaded" }, _pill.Calls);
    }

    [Fact]
    public void AfterAButtonClick_TheNextAlertsCountdownRuns_ThoughTheMouseIsStillThere()
    {
        var open = new CoveAction("Open", () => Task.CompletedTask);
        Publish("Saved photo.jpg", open);
        Publish("Saved clip.mp4");
        _pill.MoveMouse(onAlert: true);

        _pill.Click(open);
        Assert.Equal("show Saved clip.mp4", _pill.Calls[^1]);

        Wait(AlertQueue.ShowTime);
        Assert.Equal("hide", _pill.Calls[^1]);
    }

    [Fact]
    public void MouseLeavingWhileAButtonsActionRuns_LeavesTheAlertUpUntilItFinishes()
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(_ui);
        try
        {
            var finish = new TaskCompletionSource();
            var upload = new CoveAction("Upload", () => finish.Task);
            Publish("Saved clip.mp4", upload);
            _pill.MoveMouse(onAlert: true);
            _pill.Click(upload);

            _pill.MoveMouse(onAlert: false);
            Wait(AlertQueue.UrgentShowTime);
            Assert.DoesNotContain("hide", _pill.Calls);

            finish.SetResult();
            _ui.RunAll();
            Assert.Equal("hide", _pill.Calls[^1]);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    [Fact]
    public void PanelOpenedOverAnAlertTheMouseIsOn_EndsThatAlert()
    {
        Publish("Saved one.jpg");
        _pill.MoveMouse(onAlert: true);
        _pill.OpenPanel(); // the pill doesn't say the mouse left
        Publish("Saved two.jpg");

        _pill.ClosePanel();
        Assert.Equal(new[] { "show Saved one.jpg", "show Saved two.jpg" }, _pill.Calls);

        Wait(AlertQueue.ShowTime);
        Assert.Equal("hide", _pill.Calls[^1]);
    }

    [Fact]
    public void AlertWithTwoButtons_LogsAWarning()
    {
        Publish(
            "Saved Essay.pdf",
            new CoveAction("Open", () => Task.CompletedTask),
            new CoveAction("Show in folder", () => Task.CompletedTask));

        Assert.Contains(_logSink.Events, e => e.Level == LogEventLevel.Warning);
    }

    [Fact]
    public void AfterDispose_NothingShowsOrHides()
    {
        Publish("First");

        _queue.Dispose();
        Publish("Second");
        Wait(AlertQueue.ShowTime);

        Assert.Equal(new[] { "show First" }, _pill.Calls);
    }

    [Fact]
    public void RemoveFrom_DropsThatModulesShowingAndWaitingAlerts()
    {
        Publish(new CoveEvent("test.alert", "media", AlertPriority.DownloadFinished, "song"));
        Publish(new CoveEvent("test.alert", "media", AlertPriority.DownloadFinished, "another song"));
        Publish("download");

        _queue.RemoveFrom("media");

        Assert.Equal(new[] { "show song", "show download" }, _pill.Calls);
    }

    [Fact]
    public void RemoveFrom_WithNothingElseWaiting_HidesThePill()
    {
        Publish(new CoveEvent("test.alert", "media", AlertPriority.DownloadFinished, "song"));

        _queue.RemoveFrom("media");

        Assert.Equal(new[] { "show song", "hide" }, _pill.Calls);
    }

    // A type of its own, so these are never merged.
    private void Publish(string message, params CoveAction[] actions) =>
        Publish(new CoveEvent("test.alert", "test", AlertPriority.DownloadFinished, message) { Actions = actions });

    private void Publish(string message, AlertPriority priority) =>
        Publish(new CoveEvent("test.alert", "test", priority, message));

    // The kinds of alert the queue knows how to merge.
    private static CoveEvent Download(string name) =>
        new(CoveEventTypes.FileArrived, "test", AlertPriority.DownloadFinished, $"{name} downloaded");

    private static CoveEvent Saved(params string[] names) =>
        new(
            JobEventTypes.Completed,
            "test",
            AlertPriority.JobCompleted,
            names.Length == 1 ? $"Saved {names[0]}" : $"Saved {names.Length} files",
            new JobResult(Guid.NewGuid(), true, names.Select(name => $@"C:\Test\{name}").ToList(), null, null, null));

    private static CoveEvent TimerDone(string message) =>
        new(CoveEventTypes.TimerFinished, "test", AlertPriority.TimerFinished, message);

    private static CoveEvent Song(string message) =>
        new(CoveEventTypes.SongChanged, "test", AlertPriority.SongChanged, message);

    private static CoveEvent Mic(string message) =>
        new(CoveEventTypes.MicStateChanged, "test", AlertPriority.MicInUse, message);

    private static CoveEvent Failure(string message) =>
        new(JobEventTypes.Failed, "test", AlertPriority.JobFailed, message);

    private void Publish(CoveEvent coveEvent)
    {
        _bus.Publish(coveEvent);
        _ui.RunAll();
    }

    private void Wait(TimeSpan time)
    {
        _time.Advance(time);
        _ui.RunAll();
    }

    /// <summary>
    /// Stands in for the pill: records what the queue asks of it, and turns alerts down while a
    /// "panel" is open, as the real pill does.
    /// </summary>
    private sealed class FakeAlertDisplay : IAlertDisplay
    {
        private bool _panelOpen;
        private bool _alertShowing;

        public event EventHandler? PanelClosed;

        public event EventHandler<CoveAction>? ActionClicked;

        public event EventHandler<bool>? AlertHoverChanged;

        public List<string> Calls { get; } = new();

        public CoveEvent? LastAlert { get; private set; }

        public bool ShowAlert(CoveEvent alert)
        {
            if (_panelOpen)
            {
                return false;
            }

            Calls.Add($"show {alert.Message}");
            LastAlert = alert;
            _alertShowing = true;
            return true;
        }

        public void HideAlert()
        {
            if (!_alertShowing)
            {
                return;
            }

            Calls.Add("hide");
            _alertShowing = false;
        }

        // Like the real pill, a panel takes the place of any alert on screen.
        public void OpenPanel()
        {
            _panelOpen = true;
            _alertShowing = false;
        }

        public void ClosePanel()
        {
            _panelOpen = false;
            PanelClosed?.Invoke(this, EventArgs.Empty);
        }

        public void Click(CoveAction action) => ActionClicked?.Invoke(this, action);

        public void MoveMouse(bool onAlert) => AlertHoverChanged?.Invoke(this, onAlert);
    }

    /// <summary>A clock that only moves when the test says so, with timers that fire as it passes them.</summary>
    private sealed class ManualTimeProvider : TimeProvider
    {
        private readonly List<ManualTimer> _timers = new();
        private DateTimeOffset _now = new(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new ManualTimer(callback, state, _now + dueTime);
            _timers.Add(timer);
            return timer;
        }

        public void Advance(TimeSpan time)
        {
            _now += time;
            foreach (var timer in _timers.Where(timer => timer.IsDue(_now)).ToList())
            {
                timer.Fire();
            }
        }

        // The queue's timers fire once and are never changed, only replaced.
        private sealed class ManualTimer(TimerCallback callback, object? state, DateTimeOffset dueAt) : ITimer
        {
            private bool _done;

            public bool IsDue(DateTimeOffset now) => !_done && now >= dueAt;

            public void Fire()
            {
                _done = true;
                callback(state);
            }

            public bool Change(TimeSpan dueTime, TimeSpan period) =>
                throw new NotSupportedException("The alert queue never changes a timer.");

            public void Dispose() => _done = true;

            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }

    /// <summary>
    /// Stands in for the UI thread: posted work waits until the test calls <see cref="RunAll"/>.
    /// </summary>
    private sealed class ManualUiContext : SynchronizationContext
    {
        private readonly ConcurrentQueue<(SendOrPostCallback Callback, object? State)> _queue = new();

        public override void Post(SendOrPostCallback d, object? state) => _queue.Enqueue((d, state));

        public void RunAll()
        {
            while (_queue.TryDequeue(out var work))
            {
                work.Callback(work.State);
            }
        }
    }

    /// <summary>Keeps every log event in memory so tests can check what was logged.</summary>
    private sealed class CapturingSink : ILogEventSink
    {
        public ConcurrentQueue<LogEvent> Events { get; } = new();

        public void Emit(LogEvent logEvent) => Events.Enqueue(logEvent);
    }
}
