using Cove.SystemModules.Audio;

namespace Cove.Tests.SystemModules.Audio;

/// <summary>
/// A pretend mixer for tests. Set what Windows would report, and see what was changed.
/// </summary>
internal sealed class FakeAudioMixer : IAudioMixer
{
    private readonly List<string> _changes = new();

    public event EventHandler? Changed;

    /// <summary>What ReadAsync answers.</summary>
    public AudioMixerState State { get; set; } = new(true, 50, false, []);

    /// <summary>The changes asked for, in order, e.g. "master 40" or "spotify mute True".</summary>
    public IReadOnlyList<string> Changes => _changes;

    /// <summary>What SetDefaultDevice answers: false pretends Windows refused.</summary>
    public bool SwitchSucceeds { get; set; } = true;

    public bool Disposed { get; private set; }

    /// <summary>How many are listening to Changed (to check Dispose unsubscribes).</summary>
    public int ListenerCount => Changed?.GetInvocationList().Length ?? 0;

    /// <summary>An app as the mixer reports one; its id is its process name.</summary>
    public static AudioApp App(string process, string name, int volume = 100, bool muted = false) =>
        new(process, name, process, null, volume, muted);

    /// <summary>A working device with these apps.</summary>
    public static AudioMixerState With(params AudioApp[] apps) => new(true, 50, false, apps);

    /// <summary>Pretends Windows reported a change.</summary>
    public void ChangeTo(AudioMixerState state)
    {
        State = state;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public Task<AudioMixerState> ReadAsync() => Task.FromResult(State);

    public void SetMasterVolume(int percent) => _changes.Add($"master {percent}");

    public void SetMasterMute(bool muted) => _changes.Add($"master mute {muted}");

    public void SetAppVolume(string appId, int percent) => _changes.Add($"{appId} {percent}");

    public void SetAppMute(string appId, bool muted) => _changes.Add($"{appId} mute {muted}");

    public bool SetDefaultDevice(string deviceId)
    {
        _changes.Add($"default {deviceId}");
        return SwitchSucceeds;
    }

    public void Dispose() => Disposed = true;
}
