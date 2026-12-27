using Cove.Files.Sources;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Cove.Tests.Files.Sources;

// F-07: a fake clipboard and a fake "clipboard changed" signal, so no real clipboard is touched.
public sealed class CopiedFilesTests : IDisposable
{
    private readonly FakeClipboard _clipboard = new();
    private readonly FakeListener _listener = new();
    private readonly List<IReadOnlyList<string>> _reports = [];
    private readonly CapturingSink _sink = new();
    private readonly Logger _logger;

    public CopiedFilesTests() =>
        _logger = new LoggerConfiguration().MinimumLevel.Debug().WriteTo.Sink(_sink).CreateLogger();

    public void Dispose() => _logger.Dispose();

    [Fact]
    public void Watching_ReportsWhatIsCopiedRightAway()
    {
        _clipboard.Next(@"C:\Photos\a.jpg", @"C:\Photos\b.jpg");

        using var watch = Start();

        Assert.Equal([[@"C:\Photos\a.jpg", @"C:\Photos\b.jpg"]], _reports);
    }

    [Fact]
    public void Watching_ReportsAnEmptyList_WhenNothingIsCopied()
    {
        using var watch = Start();

        Assert.Equal([[]], _reports);
    }

    [Fact]
    public void EachNewCopy_IsReported_AndCopyingSomethingElseEmptiesTheList()
    {
        using var watch = Start();

        _clipboard.Next(@"C:\a.jpg", @"C:\b.jpg");
        _listener.Change();
        _clipboard.Next(); // e.g. some text was copied
        _listener.Change();

        Assert.Equal([[], [@"C:\a.jpg", @"C:\b.jpg"], []], _reports);
    }

    [Fact]
    public void Watching_StartsListeningBeforeTheFirstRead()
    {
        bool? listeningAtFirstRead = null;
        _clipboard.OnRead = () => listeningAtFirstRead ??= _listener.IsListening;

        using var watch = Start();

        Assert.True(listeningAtFirstRead);
    }

    [Fact]
    public void ABusyClipboard_IsTriedAgain_AfterAShortWait()
    {
        var waits = new List<TimeSpan>();
        _clipboard.Busy(times: 2);
        _clipboard.Next(@"C:\a.jpg");

        using var watch = Start(wait => { waits.Add(wait); return Task.CompletedTask; });

        Assert.Equal([[@"C:\a.jpg"]], _reports);
        Assert.Equal([CopiedFiles.RetryDelay, CopiedFiles.RetryDelay], waits);
    }

    [Fact]
    public void AClipboardThatStaysBusy_GivesAnEmptyList_AndAWarning()
    {
        _clipboard.Busy(times: 100);
        _clipboard.Next(@"C:\secret\a.jpg");

        using var watch = Start();

        Assert.Equal([[]], _reports);
        Assert.Equal(CopiedFiles.Attempts, _clipboard.Reads);
        Assert.Contains(_sink.Events, e => e.Level == LogEventLevel.Warning);
    }

    [Fact]
    public void AReadThatFails_IsLogged_WithoutThrowing()
    {
        _clipboard.OnRead = () => throw new InvalidOperationException(@"C:\secret\a.jpg");

        using var watch = Start();

        Assert.Contains(_sink.Events, e => e.Level == LogEventLevel.Error);
        Assert.Empty(_reports);
    }

    [Fact]
    public void ANewerCopy_WinsOverAnOlderReadStillWaitingOnABusyClipboard()
    {
        var wait = new TaskCompletionSource();
        _clipboard.Busy(times: 1);
        _clipboard.Next(@"C:\old.jpg");
        using var watch = Start(_ => wait.Task); // the first read is waiting to try again

        _clipboard.Next(@"C:\new.jpg");
        _listener.Change();
        wait.SetResult(); // the old read wakes up, sees a newer one, and stops

        Assert.Equal([[@"C:\new.jpg"]], _reports);
    }

    [Fact]
    public void AfterDispose_NothingIsReported_AndListeningStops()
    {
        var wait = new TaskCompletionSource();
        _clipboard.Busy(times: 1);
        var watch = Start(_ => wait.Task);

        watch.Dispose();
        wait.SetResult();

        Assert.Empty(_reports);
        Assert.False(_listener.IsListening);
    }

    [Fact]
    public void Dispose_CanBeCalledTwice()
    {
        var watch = Start();

        watch.Dispose();
        watch.Dispose();

        Assert.Equal(1, _listener.Stops);
    }

    [Fact]
    public void BlanksAndDuplicates_AreLeftOut_InTheClipboardsOrder()
    {
        _clipboard.Next(@"C:\b.jpg", "", @"C:\a.jpg", @"c:\B.JPG", "  ");

        using var watch = Start();

        Assert.Equal([[@"C:\b.jpg", @"C:\a.jpg"]], _reports);
    }

    [Fact]
    public void Logs_NeverNameTheCopiedFiles()
    {
        _clipboard.Next(@"C:\secret\a.jpg");
        using var watch = Start();
        _clipboard.Busy(times: 100);
        _listener.Change();
        _clipboard.OnRead = () => throw new InvalidOperationException(@"C:\secret\a.jpg");
        _listener.Change();

        Assert.NotEmpty(_sink.Events);
        Assert.DoesNotContain(_sink.Events, e => e.RenderMessage().Contains("secret", StringComparison.Ordinal) || e.Exception is not null);
    }

    private CopiedFiles Start(Func<TimeSpan, Task>? delay = null) =>
        new(_clipboard, _listener.Listen, delay ?? (_ => Task.CompletedTask), () => _logger, _reports.Add);

    private sealed class FakeClipboard : IClipboardReader
    {
        private IReadOnlyList<string> _paths = [];
        private int _busy;

        public int Reads { get; private set; }

        public Action? OnRead { get; set; }

        public void Next(params string[] paths) => _paths = paths;

        public void Busy(int times) => _busy = times;

        public bool TryRead(out IReadOnlyList<string> paths)
        {
            Reads++;
            OnRead?.Invoke();
            if (_busy > 0)
            {
                _busy--;
                paths = [];
                return false;
            }

            paths = _paths;
            return true;
        }
    }

    private sealed class FakeListener
    {
        private Action? _changed;

        public bool IsListening => _changed is not null;

        public int Stops { get; private set; }

        public IDisposable Listen(Action changed)
        {
            _changed = changed;
            return new Stop(() => { _changed = null; Stops++; });
        }

        public void Change() => _changed?.Invoke();

        private sealed class Stop(Action stop) : IDisposable
        {
            public void Dispose() => stop();
        }
    }

    private sealed class CapturingSink : ILogEventSink
    {
        public List<LogEvent> Events { get; } = [];

        public void Emit(LogEvent logEvent) => Events.Add(logEvent);
    }
}
