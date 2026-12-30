namespace Cove.SystemModules.Audio;

/// <summary>What <see cref="IAudioMixer.ReadAsync"/> found on the default output.</summary>
/// <param name="HasDevice">False when there's no output device; the rest is then empty.</param>
/// <param name="Volume">The master volume, 0 to 100.</param>
/// <param name="IsMuted">Whether the whole output is muted.</param>
/// <param name="Apps">Every app with audio open, in the order to show them.</param>
public sealed record AudioMixerState(bool HasDevice, int Volume, bool IsMuted, IReadOnlyList<AudioApp> Apps)
{
    /// <summary>There's no output device.</summary>
    public static AudioMixerState NoDevice { get; } = new(false, 0, false, []);

    /// <summary>The outputs that can be picked.</summary>
    public IReadOnlyList<AudioDevice> Outputs { get; init; } = [];

    /// <summary>The microphones that can be picked.</summary>
    public IReadOnlyList<AudioDevice> Microphones { get; init; } = [];
}
