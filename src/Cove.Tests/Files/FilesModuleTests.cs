using Cove.Core.Contracts;
using Cove.Files;
using Cove.Files.Sources;
using Cove.Tests.Files.Jobs;

namespace Cove.Tests.Files;

public sealed class FilesModuleTests : IAsyncLifetime
{
    // Paths are only names here: the fake folders stand in for the watched ones.
    private const string DownloadsFolder = @"C:\Users\Test\Downloads";
    private const string ScreenshotsFolder = @"C:\Users\Test\Pictures\Screenshots";

    private readonly RecordingEventBus _bus = new();
    private readonly FakeFolder _downloads = new();
    private readonly FakeFolder _screenshots = new();
    private bool _screenshotsFolderExists = true;
    private int _foldersLookedUp;
    private FilesModule _module = null!; // set in InitializeAsync, which xUnit runs before every test

    public async Task InitializeAsync()
    {
        _module = new FilesModule(_bus, FindFolders, Watch);
        await _module.EnableAsync(CancellationToken.None);
    }

    public Task DisposeAsync() => _module.DisableAsync();

    [Fact]
    public void Download_PublishesFileArrived_WithItsAlert_StraightAway()
    {
        _downloads.Arrive(@"C:\Users\Test\Downloads\IMG_2041.heic");

        var arrived = Assert.Single(_bus.Events);
        Assert.Equal(CoveEventTypes.FileArrived, arrived.Type);
        Assert.Equal(FilesModule.ModuleId, arrived.Source);
        Assert.Equal(AlertPriority.DownloadFinished, arrived.Priority);
        Assert.Equal("IMG_2041.heic downloaded", arrived.Message);
        Assert.Equal(new FileArrival(@"C:\Users\Test\Downloads\IMG_2041.heic", FileArrivalKind.Download), arrived.Data);
    }

    // The alert queue merges them into "2 files downloaded" (C-11, AlertQueueTests).
    [Fact]
    public void DownloadsArrivingTogether_EachGetTheirOwnEventAndAlert()
    {
        _downloads.Arrive(@"C:\Users\Test\Downloads\photo1.jpg");
        _downloads.Arrive(@"C:\Users\Test\Downloads\photo2.jpg");

        Assert.Equal(new[] { "photo1.jpg downloaded", "photo2.jpg downloaded" }, _bus.Events.Select(e => e.Message));
    }

    [Fact]
    public void Screenshot_PublishesStraightAway_WithItsAlertAndNoButton()
    {
        _screenshots.Arrive(@"C:\Users\Test\Pictures\Screenshots\Screenshot 2026-11-28.png");

        var arrived = Assert.Single(_bus.Events);
        Assert.Equal("Screenshot saved", arrived.Message);
        Assert.Empty(arrived.Actions);
        Assert.Equal(AlertPriority.ScreenshotSaved, arrived.Priority);
        Assert.Equal(FileArrivalKind.Screenshot, arrived.GetData<FileArrival>()?.Kind);
    }

    [Fact]
    public async Task AHeicDownload_HasAConvertButton_ForThatFile()
    {
        var converted = await UseModuleThatConverts();

        _downloads.Arrive(@"C:\Users\Test\Downloads\IMG_2041.HEIC");
        var action = Assert.Single(Assert.Single(_bus.Events).Actions);
        await action.InvokeAsync();

        Assert.Equal("Convert", action.Label);
        Assert.Equal<string>([@"C:\Users\Test\Downloads\IMG_2041.HEIC"], converted);
    }

    [Theory]
    [InlineData("photo.jpg")]
    [InlineData("Essay.docx")]
    [InlineData("clip.mp4")]
    public async Task OtherDownloads_HaveNoButtonYet(string name)
    {
        await UseModuleThatConverts();

        _downloads.Arrive($@"C:\Users\Test\Downloads\{name}");

        Assert.Empty(Assert.Single(_bus.Events).Actions);
    }

    [Fact]
    public async Task MissingScreenshotsFolder_DownloadsAreStillWatched()
    {
        await _module.DisableAsync();
        _screenshotsFolderExists = false;
        await _module.EnableAsync(CancellationToken.None);

        _downloads.Arrive(@"C:\Users\Test\Downloads\IMG_2041.heic");

        Assert.Single(_bus.Events);
    }

    [Fact]
    public async Task TurningOff_StopsWatching()
    {
        await _module.DisableAsync();

        _downloads.Arrive(@"C:\Users\Test\Downloads\IMG_2041.heic");

        Assert.Empty(_bus.Events);
        Assert.True(_downloads.Disposed);
        Assert.True(_screenshots.Disposed);
    }

    [Fact]
    public async Task TurningOnAgain_LooksForTheFoldersAgain()
    {
        await _module.DisableAsync();
        await _module.EnableAsync(CancellationToken.None);

        Assert.Equal(2, _foldersLookedUp);
    }

    // Swaps in a module with a Convert button; returns the paths that button was asked to convert.
    private async Task<List<string>> UseModuleThatConverts()
    {
        var converted = new List<string>();
        await _module.DisableAsync();
        _module = new FilesModule(_bus, FindFolders, Watch, converted.Add);
        await _module.EnableAsync(CancellationToken.None);
        return converted;
    }

    private (string Downloads, string Screenshots) FindFolders()
    {
        _foldersLookedUp++;
        return (DownloadsFolder, ScreenshotsFolder);
    }

    private FakeFolder? Watch(string folder, FileArrivalKind kind) => kind switch
    {
        FileArrivalKind.Download when folder == DownloadsFolder => _downloads.Reset(),
        FileArrivalKind.Screenshot when folder == ScreenshotsFolder && _screenshotsFolderExists => _screenshots.Reset(),
        _ => null,
    };

    /// <summary>Stands in for a watched folder: the test says when a file arrives.</summary>
    private sealed class FakeFolder : IArrivalSource
    {
        public event EventHandler<string>? Arrived;

        public bool Disposed { get; private set; }

        public void Arrive(string path) => Arrived?.Invoke(this, path);

        public FakeFolder Reset()
        {
            Disposed = false;
            return this;
        }

        public void Dispose() => Disposed = true;
    }
}
