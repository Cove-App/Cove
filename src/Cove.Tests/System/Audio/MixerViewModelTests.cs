using Cove.SystemModules.Audio;

namespace Cove.Tests.SystemModules.Audio;

public sealed class MixerViewModelTests : IDisposable
{
    private readonly FakeAudioMixer _mixer = new();
    private readonly MixerViewModel _model;

    public MixerViewModelTests()
    {
        _mixer.State = FakeAudioMixer.With(
            FakeAudioMixer.App("chrome", "Google Chrome", volume: 80),
            FakeAudioMixer.App("spotify", "Spotify", volume: 60));
        _model = new MixerViewModel(_mixer, new NoIcons(), new ImmediateContext());
    }

    public void Dispose() => _model.Dispose();

    [Fact]
    public async Task ShowsTheMasterVolume_AndARowPerApp_WithoutChangingAnything()
    {
        await _model.RefreshAsync();

        Assert.Equal(50, _model.Master.Volume);
        Assert.Equal(new[] { "Google Chrome", "Spotify" }, _model.Apps.Select(row => row.Name));
        Assert.Equal(new[] { 80d, 60d }, _model.Apps.Select(row => row.Volume));
        Assert.Null(_model.Message);
        Assert.Empty(_mixer.Changes);
    }

    [Fact]
    public async Task MovingASlider_SetsThatVolume()
    {
        await _model.RefreshAsync();

        _model.Apps[0].Volume = 25.4;
        _model.Master.Volume = 30;

        Assert.Equal<string>(["chrome 25", "master 30"], _mixer.Changes);
    }

    [Fact]
    public async Task Muting_SetsTheMute_AndChangesTheButtonsName()
    {
        await _model.RefreshAsync();

        _model.Apps[1].ToggleMuteCommand.Execute(null);

        Assert.Equal<string>(["spotify mute True"], _mixer.Changes);
        Assert.Equal("Unmute Spotify", _model.Apps[1].MuteLabel);
    }

    [Fact]
    public async Task AppsComingAndGoing_AddAndRemoveRows_KeepingTheOthers()
    {
        await _model.RefreshAsync();
        var spotify = _model.Apps[1];

        _mixer.ChangeTo(FakeAudioMixer.With(
            FakeAudioMixer.App("discord", "Discord"),
            FakeAudioMixer.App("spotify", "Spotify", volume: 10)));

        Assert.Equal(new[] { "Discord", "Spotify" }, _model.Apps.Select(row => row.Name));
        Assert.Same(spotify, _model.Apps[1]);
        Assert.Equal(10, spotify.Volume);
        Assert.Empty(_mixer.Changes);
    }

    [Fact]
    public async Task WhileDragging_NewsFromWindows_DoesNotMoveTheSlider()
    {
        await _model.RefreshAsync();
        _model.Apps[1].IsDragging = true;

        _mixer.ChangeTo(FakeAudioMixer.With(FakeAudioMixer.App("spotify", "Spotify", volume: 5)));

        Assert.Equal(60, _model.Apps.Single().Volume);
    }

    [Theory]
    [InlineData("Spotify.exe")]
    [InlineData("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify")]
    public async Task ThePlayingApp_CanBeTurnedUpAndDown(string mediaAppId)
    {
        await _model.RefreshAsync();

        _model.ChangeVolumeOf(mediaAppId, -2);

        Assert.Equal<string>(["spotify 58"], _mixer.Changes);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("308046B0AF4A39CB")] // Firefox's id doesn't name its process
    public async Task APlayerThatCannotBeMatched_ChangesNothing(string? mediaAppId)
    {
        await _model.RefreshAsync();

        _model.ChangeVolumeOf(mediaAppId, 2);

        Assert.Empty(_mixer.Changes);
    }

    [Fact]
    public async Task WithNoOutputDevice_SaysSo()
    {
        _mixer.State = AudioMixerState.NoDevice;

        await _model.RefreshAsync();

        Assert.False(_model.HasDevice);
        Assert.Equal("There's no sound output", _model.Message);
        Assert.Empty(_model.Apps);
    }

    [Fact]
    public void AfterDispose_ChangesAreIgnored()
    {
        _model.Dispose();

        _mixer.ChangeTo(FakeAudioMixer.With(FakeAudioMixer.App("discord", "Discord")));

        Assert.Empty(_model.Apps);
        Assert.Equal(0, _mixer.ListenerCount);
    }

    private sealed class NoIcons : IAppIconReader
    {
        public Task<byte[]?> ReadAsync(string executablePath) => Task.FromResult<byte[]?>(null);
    }

    // Runs posted work straight away, in place of the UI thread.
    private sealed class ImmediateContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state) => d(state);
    }
}
