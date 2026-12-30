using Cove.Core.Contracts;

namespace Cove.SystemModules.Audio;

/// <summary>"vol 40" sets the master volume, and "vol spotify 20" one app's (card S-10).</summary>
/// <param name="getMixer">Returns the mixer, or null while the media module is off.</param>
public sealed class VolumeCommand(Func<IAudioMixer?> getMixer) : ICoveCommand
{
    /// <inheritdoc />
    public string Name => "vol";

    /// <inheritdoc />
    public IReadOnlyList<string> Aliases => ["volume"];

    /// <inheritdoc />
    public string Description => "Set the volume, or one app's volume.";

    /// <inheritdoc />
    public string ArgumentHint => "<app> <0-100>";

    /// <inheritdoc />
    public IReadOnlyList<string> SpokenArguments => Array.Empty<string>();

    /// <inheritdoc />
    public async Task<CommandResult> RunAsync(string arguments, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // The number comes last; anything before it names an app: "google chrome 35%".
        var words = arguments.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        if (words.Count == 0 || !int.TryParse(words[^1].TrimEnd('%'), out int percent) || percent is < 0 or > 100)
        {
            return CommandResult.Fail("Give a number from 0 to 100, such as \"vol 40\"");
        }

        words.RemoveAt(words.Count - 1);
        if (words.Count > 0 && words[^1].Equals("to", StringComparison.OrdinalIgnoreCase))
        {
            words.RemoveAt(words.Count - 1);
        }

        if (getMixer() is not { } mixer)
        {
            return CommandResult.Fail("Media and Mixer is turned off");
        }

        var state = await mixer.ReadAsync();
        if (!state.HasDevice)
        {
            return CommandResult.Fail("There's no sound output to change");
        }

        if (words.Count == 0)
        {
            mixer.SetMasterVolume(percent);
            return CommandResult.Ok($"Volume {percent}%");
        }

        string wanted = string.Join(' ', words);
        if (AudioAppMatcher.Find(state.Apps, wanted) is not { } app)
        {
            return CommandResult.Fail($"No app called \"{wanted}\" is using sound");
        }

        mixer.SetAppVolume(app.Id, percent);
        return CommandResult.Ok($"{app.Name} volume {percent}%");
    }
}
