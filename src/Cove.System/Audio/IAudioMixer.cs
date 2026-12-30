namespace Cove.SystemModules.Audio;

/// <summary>
/// The volumes on the default output: the master volume and each app's. An interface so the Mixer can
/// be tested without audio devices.
/// </summary>
public interface IAudioMixer : IDisposable
{
    /// <summary>
    /// Raised when a volume, an app or the output device changes. Raised on a background thread, and
    /// the handler must not call back into the mixer from it.
    /// </summary>
    event EventHandler? Changed;

    /// <summary>Reads the master volume and every app with audio open.</summary>
    Task<AudioMixerState> ReadAsync();

    /// <param name="percent">0 to 100.</param>
    void SetMasterVolume(int percent);

    void SetMasterMute(bool muted);

    /// <param name="appId">An <see cref="AudioApp.Id"/> from the last read.</param>
    /// <param name="percent">0 to 100.</param>
    void SetAppVolume(string appId, int percent);

    /// <param name="appId">An <see cref="AudioApp.Id"/> from the last read.</param>
    /// <param name="muted">True to mute it.</param>
    void SetAppMute(string appId, bool muted);

    /// <summary>Makes an output or a microphone Windows' default, for calls too.</summary>
    /// <param name="deviceId">An <see cref="AudioDevice.Id"/> from the last read.</param>
    /// <returns>False if Windows refused.</returns>
    bool SetDefaultDevice(string deviceId);
}
