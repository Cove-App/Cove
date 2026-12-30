namespace Cove.SystemModules.Audio;

/// <summary>One app in the mixer.</summary>
/// <param name="Id">Identifies it in <see cref="IAudioMixer"/>'s calls.</param>
/// <param name="Name">What people call it, e.g. "Google Chrome".</param>
/// <param name="ProcessName">Its process, e.g. "chrome"; empty for System sounds.</param>
/// <param name="ExecutablePath">Where its program is, for its icon; null if Windows won't say.</param>
/// <param name="Volume">0 to 100, as Windows' Volume Mixer shows it.</param>
/// <param name="IsMuted">True while it's muted.</param>
public sealed record AudioApp(
    string Id,
    string Name,
    string ProcessName,
    string? ExecutablePath,
    int Volume,
    bool IsMuted);
