using Cove.SystemModules.Audio;

namespace Cove.Tests.SystemModules.Audio;

public sealed class VolumeCommandTests
{
    private readonly FakeAudioMixer _mixer = new()
    {
        State = FakeAudioMixer.With(
            FakeAudioMixer.App("chrome", "Google Chrome"),
            FakeAudioMixer.App("spotify", "Spotify")),
    };

    [Theory]
    [InlineData("40", "master 40", "Volume 40%")]
    [InlineData("spotify 20", "spotify 20", "Spotify volume 20%")]
    [InlineData("chrome 35%", "chrome 35", "Google Chrome volume 35%")]
    [InlineData("google chrome to 5", "chrome 5", "Google Chrome volume 5%")]
    [InlineData("spot 0", "spotify 0", "Spotify volume 0%")]
    public async Task SetsTheMasterOrAnAppsVolume(string arguments, string change, string message)
    {
        var result = await Run(arguments);

        Assert.True(result.Succeeded);
        Assert.Equal(message, result.Message);
        Assert.Equal<string>([change], _mixer.Changes);
    }

    [Theory]
    [InlineData("")]
    [InlineData("loud")]
    [InlineData("140")]
    [InlineData("-5")]
    [InlineData("40 spotify")]
    public async Task WithoutAUsableNumber_ChangesNothing(string arguments)
    {
        var result = await Run(arguments);

        Assert.False(result.Succeeded);
        Assert.Empty(_mixer.Changes);
    }

    [Fact]
    public async Task AnAppThatIsNotThere_IsNamedInTheMessage()
    {
        var result = await Run("discord 50");

        Assert.False(result.Succeeded);
        Assert.Contains("discord", result.Message);
        Assert.Empty(_mixer.Changes);
    }

    [Fact]
    public async Task WhileTheModuleIsOff_SaysSo()
    {
        var command = new VolumeCommand(() => null);

        var result = await command.RunAsync("40", CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal("Media and Mixer is turned off", result.Message);
    }

    private Task<Cove.Core.Contracts.CommandResult> Run(string arguments) =>
        new VolumeCommand(() => _mixer).RunAsync(arguments, CancellationToken.None);
}
