using Cove.Core.Contracts;
using Cove.SystemModules.Media;

namespace Cove.Tests.SystemModules.Media;

public sealed class NowPlayingViewModelTests : IDisposable
{
    private readonly FakeMediaSessionSource _source = new();
    private readonly NowPlayingViewModel _model;

    public NowPlayingViewModelTests()
    {
        _model = new NowPlayingViewModel(_source, new FakeApps(), new ImmediateContext(), new StoppedClock());
    }

    public void Dispose() => _model.Dispose();

    [Fact]
    public async Task WithNothingPlaying_SaysSo_AndTheButtonsAreOff()
    {
        await _model.RefreshAsync();

        Assert.Equal("Nothing playing", _model.Title);
        Assert.False(_model.PlayPauseCommand.CanExecute(null));
        Assert.False(_model.CanSeek);
    }

    [Fact]
    public void ANewSong_IsShown()
    {
        _source.ChangeTo(Snapshot("Song A", isPlaying: true));

        Assert.Equal("Song A", _model.Title);
        Assert.Equal("Artist", _model.Artist);
        Assert.Equal("App Spotify.exe", _model.AppName);
        Assert.Equal("Pause", _model.PlayPauseLabel);
    }

    [Fact]
    public void ABlankTitle_IsShownAsNothingPlaying()
    {
        _source.ChangeTo(Snapshot(string.Empty, isPlaying: true));

        Assert.Equal("Nothing playing", _model.Title);
    }

    [Theory]
    [InlineData(true, "pause")]
    [InlineData(false, "play")]
    public void PlayPause_SendsTheOppositeOfWhatIsHappening(bool isPlaying, string expected)
    {
        _source.ChangeTo(Snapshot("Song A", isPlaying));

        _model.PlayPauseCommand.Execute(null);

        Assert.Equal<string>([expected], _source.Controls);
    }

    [Fact]
    public void TheTimeline_FillsTheSeekBar_WithoutSeeking()
    {
        _source.ChangeTimelineTo(Timeline(canSeek: true));

        Assert.Equal(60, _model.PositionSeconds);
        Assert.Equal(180, _model.DurationSeconds);
        Assert.Equal("1:00", _model.PositionText);
        Assert.Equal("3:00", _model.DurationText);
        Assert.Empty(_source.Controls);
    }

    [Fact]
    public void MovingTheSeekBar_Seeks()
    {
        _source.ChangeTimelineTo(Timeline(canSeek: true));

        _model.PositionSeconds = 90;

        Assert.Equal<string>(["seek 00:01:30"], _source.Controls);
    }

    [Fact]
    public void Dragging_SeeksOnce_WhenItEnds()
    {
        _source.ChangeTimelineTo(Timeline(canSeek: true));

        _model.StartDrag();
        _model.PositionSeconds = 80;
        _model.PositionSeconds = 90;
        Assert.Empty(_source.Controls);
        _model.EndDrag();

        Assert.Equal<string>(["seek 00:01:30"], _source.Controls);
    }

    [Fact]
    public void APlayerThatCannotSeek_IsNotAskedTo()
    {
        _source.ChangeTimelineTo(Timeline(canSeek: false));

        _model.PositionSeconds = 90;

        Assert.False(_model.CanSeek);
        Assert.Empty(_source.Controls);
    }

    [Fact]
    public void TheSwitcher_AppearsWithASecondApp_AndPickingOneSelectsIt()
    {
        _source.ChangePlayersTo(
            new MediaPlayerInfo("Spotify.exe", IsPlaying: true, IsSelected: true),
            new MediaPlayerInfo("Chrome", IsPlaying: false, IsSelected: false));

        Assert.True(_model.HasManyPlayers);
        Assert.Equal("Spotify.exe", _model.SelectedPlayer?.AppId);
        Assert.Empty(_source.Controls);

        _model.SelectedPlayer = _model.Players[1];

        Assert.Equal<string>(["select Chrome"], _source.Controls);
    }

    [Fact]
    public void AfterDispose_ChangesAreIgnored()
    {
        _model.Dispose();

        _source.ChangeTo(Snapshot("Song A", isPlaying: true));

        Assert.Equal("Nothing playing", _model.Title);
        Assert.Equal(0, _source.ListenerCount);
    }

    [Theory]
    [InlineData("Spotify.exe", "Spotify")]
    [InlineData("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", "Spotify")]
    [InlineData("Chrome", "Chrome")]
    public void AnUnknownApp_IsNamedFromItsId(string appId, string expected)
    {
        Assert.Equal(expected, WindowsAppDetailsReader.NameFromId(appId));
    }

    private static MediaSnapshot Snapshot(string title, bool isPlaying) =>
        new(new SongInfo(title, "Artist", null, "Spotify.exe"), isPlaying);

    // A minute into a three-minute song, paused.
    private static MediaTimeline Timeline(bool canSeek) => new(
        TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(180), canSeek, IsPlaying: false, DateTimeOffset.UnixEpoch);

    private sealed class FakeApps : IAppDetailsReader
    {
        public Task<AppDetails> ReadAsync(string appId) => Task.FromResult(new AppDetails($"App {appId}", null));
    }

    // Runs posted work straight away, in place of the UI thread.
    private sealed class ImmediateContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state) => d(state);
    }

    private sealed class StoppedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    }
}
