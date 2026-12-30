namespace Cove.SystemModules.Audio;

/// <summary>An output or a microphone Windows can use.</summary>
/// <param name="Id">Identifies it in <see cref="IAudioMixer.SetDefaultDevice"/>.</param>
/// <param name="Name">What Windows calls it, e.g. "Speakers (Realtek Audio)".</param>
/// <param name="IsDefault">True for the one Windows is using.</param>
public sealed record AudioDevice(string Id, string Name, bool IsDefault)
{
    /// <summary>The name in the list, with a tick on the one in use.</summary>
    public string Label => IsDefault ? $"\u2713 {Name}" : Name;

    /// <summary>What screen readers say.</summary>
    public string SpokenName => IsDefault ? $"{Name}, in use" : Name;
}
