using System.Runtime.InteropServices;
using Cove.Files.Sources;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Cove.Tests.Files.Sources;

public sealed class CurrentFileSourceTests : IDisposable
{
    private const nint ExplorerWindow = 0x1234;

    private readonly Logger _logger = new LoggerConfiguration().CreateLogger();

    public void Dispose() => _logger.Dispose();

    [Fact]
    public void GetCurrentFiles_ReturnsEmpty_WithoutAskingExplorer_WhenNoWindowIsInFront()
    {
        var explorer = new FakeExplorer(@"C:\a.jpg");
        var source = new CurrentFileSource(() => 0, explorer, _ => true, () => _logger);

        Assert.Empty(source.GetCurrentFiles());
        Assert.Empty(explorer.AskedAbout);
    }

    [Fact]
    public void GetCurrentFiles_AsksAboutTheWindowInFront()
    {
        var explorer = new FakeExplorer(@"C:\a.jpg");
        var source = new CurrentFileSource(() => ExplorerWindow, explorer, _ => true, () => _logger);

        source.GetCurrentFiles();

        Assert.Equal([ExplorerWindow], explorer.AskedAbout);
    }

    [Fact]
    public void GetCurrentFiles_ReturnsExactlyTheSelectedFiles_InExplorersOrder()
    {
        var explorer = new FakeExplorer(@"C:\Photos\c.jpg", @"C:\Photos\a.heic", @"C:\Photos\b.png");
        var source = new CurrentFileSource(() => ExplorerWindow, explorer, _ => true, () => _logger);

        Assert.Equal([@"C:\Photos\c.jpg", @"C:\Photos\a.heic", @"C:\Photos\b.png"], source.GetCurrentFiles());
    }

    [Fact]
    public void GetCurrentFiles_ReturnsEmpty_ForAnAppThatIsNotExplorer()
    {
        var source = new CurrentFileSource(() => ExplorerWindow, new FakeExplorer(), _ => true, () => _logger);

        Assert.Empty(source.GetCurrentFiles());
    }

    [Fact]
    public void GetCurrentFiles_SkipsFoldersVirtualItemsAndMissingFiles()
    {
        string[] realFiles = [@"C:\Photos\a.jpg", @"C:\Photos\b.jpg"];
        var explorer = new FakeExplorer(
            @"C:\Photos\a.jpg",
            @"C:\Photos\Holiday",                               // a folder
            "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}",          // "This PC"
            @"C:\Photos\gone.jpg",                              // deleted since
            "",
            @"C:\Photos\b.jpg");
        var source = new CurrentFileSource(() => ExplorerWindow, explorer, realFiles.Contains, () => _logger);

        Assert.Equal(realFiles, source.GetCurrentFiles());
    }

    [Fact]
    public void GetCurrentFiles_ListsAFileOnce_EvenIfExplorerReportsItTwice()
    {
        var explorer = new FakeExplorer(@"C:\Photos\a.jpg", @"C:\PHOTOS\A.JPG", @"C:\Photos\b.jpg");
        var source = new CurrentFileSource(() => ExplorerWindow, explorer, _ => true, () => _logger);

        Assert.Equal([@"C:\Photos\a.jpg", @"C:\Photos\b.jpg"], source.GetCurrentFiles());
    }

    [Fact]
    public void GetCurrentFiles_ReturnsEmpty_InsteadOfThrowing_WhenTheShellFails()
    {
        var explorer = new FakeExplorer { Failure = new COMException("Explorer is restarting") };
        var source = new CurrentFileSource(() => ExplorerWindow, explorer, _ => true, () => _logger);

        Assert.Empty(source.GetCurrentFiles());
    }

    [Fact]
    public void GetCurrentFiles_LogsToTheLoggerOfTheMoment_NotTheOneWhenItWasMade()
    {
        // The app makes this source before it sets up logging, so an early logger would lose every line.
        using var early = new LoggerConfiguration().CreateLogger();
        ILogger logger = early;
        var source = new CurrentFileSource(() => ExplorerWindow, new FakeExplorer(@"C:\a.jpg"), _ => true, () => logger);
        var sink = new CapturingSink();
        using var later = new LoggerConfiguration().WriteTo.Sink(sink).CreateLogger();
        logger = later;

        source.GetCurrentFiles();

        Assert.Contains(sink.Events, e => e.MessageTemplate.Text.StartsWith("Explorer selection", StringComparison.Ordinal));
    }

    private sealed class FakeExplorer(params string[] selection) : IExplorerSelection
    {
        public List<nint> AskedAbout { get; } = [];

        public Exception? Failure { get; init; }

        public IReadOnlyList<string> GetSelectedPaths(nint window)
        {
            AskedAbout.Add(window);
            return Failure is null ? selection : throw Failure;
        }
    }

    private sealed class CapturingSink : ILogEventSink
    {
        public List<LogEvent> Events { get; } = [];

        public void Emit(LogEvent logEvent) => Events.Add(logEvent);
    }
}
