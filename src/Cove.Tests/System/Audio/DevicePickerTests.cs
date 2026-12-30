using Cove.SystemModules.Audio;

namespace Cove.Tests.SystemModules.Audio;

/// <summary>Choosing the output and the microphone in the Mixer (card S-11).</summary>
public sealed class DevicePickerTests : IDisposable
{
    private static readonly AudioDevice Speakers = new("speakers", "Speakers", IsDefault: true);
    private static readonly AudioDevice Headphones = new("headphones", "Headphones", IsDefault: false);
    private static readonly AudioDevice Webcam = new("webcam", "Webcam microphone", IsDefault: true);

    private readonly FakeAudioMixer _mixer = new()
    {
        State = FakeAudioMixer.With() with { Outputs = [Headphones, Speakers], Microphones = [Webcam] },
    };

    private readonly MixerViewModel _model;
    private int _settingsOpened;

    public DevicePickerTests()
    {
        _model = new MixerViewModel(_mixer, new NoIcons(), new ImmediateContext(), () => _settingsOpened++);
    }

    public void Dispose() => _model.Dispose();

    [Fact]
    public async Task EachRow_ShowsTheDeviceInUse()
    {
        await _model.RefreshAsync();

        Assert.Equal("Speakers", _model.Output.CurrentName);
        Assert.Equal("Webcam microphone", _model.Microphone.CurrentName);
        Assert.Equal(new[] { "Headphones", "Speakers" }, _model.Output.Devices.Select(device => device.Name));
    }

    [Fact]
    public async Task OpeningOneList_ClosesTheOther()
    {
        await _model.RefreshAsync();

        _model.Output.ToggleCommand.Execute(null);
        _model.Microphone.ToggleCommand.Execute(null);

        Assert.False(_model.Output.IsOpen);
        Assert.True(_model.Microphone.IsOpen);
        Assert.True(_model.CloseDevicePickers());
        Assert.False(_model.CloseDevicePickers());
    }

    [Fact]
    public async Task PickingAnotherDevice_SwitchesToIt_AndClosesTheList()
    {
        await _model.RefreshAsync();
        _model.Output.ToggleCommand.Execute(null);

        _model.Output.ChooseCommand.Execute(Headphones);

        Assert.Equal<string>(["default headphones"], _mixer.Changes);
        Assert.False(_model.Output.IsOpen);
        Assert.Null(_model.SwitchError);
    }

    [Fact]
    public async Task PickingTheDeviceAlreadyInUse_ChangesNothing()
    {
        await _model.RefreshAsync();

        _model.Output.ChooseCommand.Execute(Speakers);

        Assert.Empty(_mixer.Changes);
    }

    [Fact]
    public async Task IfWindowsRefuses_TheRowsSaySo()
    {
        _mixer.SwitchSucceeds = false;
        await _model.RefreshAsync();

        _model.Output.ChooseCommand.Execute(Headphones);

        Assert.True(_model.HasSwitchError);
        Assert.Contains("Sound settings", _model.SwitchError);
    }

    [Fact]
    public void TheSoundSettingsButton_OpensThem()
    {
        _model.OpenSoundSettingsCommand.Execute(null);

        Assert.Equal(1, _settingsOpened);
    }

    [Fact]
    public void TheDeviceInUse_IsTickedAndAnnounced()
    {
        Assert.Equal("\u2713 Speakers", Speakers.Label);
        Assert.Equal("Speakers, in use", Speakers.SpokenName);
        Assert.Equal("Headphones", Headphones.Label);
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
