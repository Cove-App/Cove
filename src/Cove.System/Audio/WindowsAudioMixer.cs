using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using Serilog;

namespace Cove.SystemModules.Audio;

/// <summary>
/// The real <see cref="IAudioMixer"/>: the volumes Windows' Volume Mixer shows for the default output,
/// and the devices to choose from, through NAudio.
/// </summary>
/// <remarks>
/// <para>
/// Windows API: Core Audio. Each app playing through a device has one or more audio sessions, each with
/// its own volume and mute (<c>IAudioSessionManager2</c> and <c>ISimpleAudioVolume</c>). Changing the
/// default device uses an undocumented interface (see PolicyConfig.cs).
/// </para>
/// <para>
/// Nothing is opened until the first use. Reads run on the thread pool, because Windows only reports new
/// sessions to threads of its "multithreaded" kind, which the UI thread isn't.
/// </para>
/// </remarks>
public sealed class WindowsAudioMixer : IAudioMixer
{
    private const string SystemSoundsId = "system-sounds";

    // Guards everything below: reads run on the thread pool, changes come from the UI thread.
    private readonly object _lock = new();
    private readonly Dictionary<string, Session> _sessions = new(StringComparer.Ordinal);
    private MMDeviceEnumerator? _enumerator;
    private MMDeviceNotificationClient? _notifications;
    private MMDevice? _device;
    private bool _disposed;

    // Set from an audio thread when Windows picks another output, e.g. headphones are plugged in.
    private volatile bool _deviceChanged;

    /// <inheritdoc />
    public event EventHandler? Changed;

    /// <inheritdoc />
    public Task<AudioMixerState> ReadAsync() => Task.Run(Read);

    /// <inheritdoc />
    public void SetMasterVolume(int percent) =>
        OnDevice(device => device.AudioEndpointVolume.MasterVolumeLevelScalar = ToScalar(percent));

    /// <inheritdoc />
    public void SetMasterMute(bool muted) => OnDevice(device => device.AudioEndpointVolume.Mute = muted);

    /// <inheritdoc />
    public void SetAppVolume(string appId, int percent) =>
        OnSessions(appId, control => control.SimpleAudioVolume.Volume = ToScalar(percent));

    /// <inheritdoc />
    public void SetAppMute(string appId, bool muted) =>
        OnSessions(appId, control => control.SimpleAudioVolume.Mute = muted);

    /// <inheritdoc />
    public bool SetDefaultDevice(string deviceId)
    {
        ArgumentException.ThrowIfNullOrEmpty(deviceId);
        try
        {
            var policy = (IPolicyConfig)(object)new PolicyConfigClient();

            // Windows keeps a default for each role; all three, so calls move too (card S-11).
            foreach (var role in new[] { Role.Console, Role.Multimedia, Role.Communications })
            {
                Marshal.ThrowExceptionForHR(policy.SetDefaultEndpoint(deviceId, role));
            }

            return true;
        }
        catch (Exception ex)
        {
            // Undocumented, so any kind of failure is possible after a Windows update.
            Log.Warning(ex, "Windows didn't change the default device");
            return false;
        }
    }

    /// <summary>Lets go of the device and stops listening to Windows.</summary>
    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            CloseDevice();
            _notifications?.Dispose();
            _enumerator?.Dispose();
            _notifications = null;
            _enumerator = null;
        }
    }

    private static int ToPercent(float scalar) => (int)Math.Round(scalar * 100);

    private static float ToScalar(int percent) => Math.Clamp(percent, 0, 100) / 100f;

    // A device or app can go away just as we change it; that isn't worth more than a log line.
    private static void Try(Action change)
    {
        try
        {
            change();
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "Couldn't change a volume");
        }
    }

    // One app from its sessions, or null if they all just ended.
    private static AudioApp? ReadApp(IGrouping<string, Session> sessions)
    {
        var volumes = new List<(float Volume, bool Muted)>();
        foreach (var session in sessions)
        {
            try
            {
                var volume = session.Control.SimpleAudioVolume;
                volumes.Add((volume.Volume, volume.Mute));
            }
            catch (Exception ex)
            {
                Log.Debug(ex, "Couldn't read an audio session");
            }
        }

        if (volumes.Count == 0)
        {
            return null;
        }

        var app = sessions.First().App;
        return new AudioApp(
            app.Id,
            app.Name,
            app.ProcessName,
            app.ExecutablePath,
            ToPercent(volumes[0].Volume),
            volumes.All(volume => volume.Muted));
    }

    // Which app a session belongs to, or null if its process has gone.
    private static AppDescription? Describe(AudioSessionControl control)
    {
        if (control.IsSystemSoundsSession)
        {
            return new AppDescription(SystemSoundsId, "System sounds", string.Empty, null);
        }

        try
        {
            using var process = Process.GetProcessById((int)control.GetProcessID);
            string processName = process.ProcessName;
            string? path = PathOf(process);

            // Grouped by program, so an app with several processes gets one row.
            return new AppDescription(path ?? processName, DescriptionOf(path) ?? processName, processName, path);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    // Null for processes Cove may not look into, such as ones run as administrator.
    private static string? PathOf(Process process)
    {
        try
        {
            return process.MainModule?.FileName;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            return null;
        }
    }

    // The name the program gives itself, e.g. "Google Chrome".
    private static string? DescriptionOf(string? path)
    {
        if (path is null)
        {
            return null;
        }

        try
        {
            string? description = FileVersionInfo.GetVersionInfo(path).FileDescription;
            return string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }

    private AudioMixerState Read()
    {
        lock (_lock)
        {
            if (!TryOpen(out var device))
            {
                // There can still be a microphone to choose.
                return AudioMixerState.NoDevice with { Microphones = Devices(DataFlow.Capture) };
            }

            UpdateSessions(device);
            var apps = _sessions.Values
                .GroupBy(session => session.App.Id)
                .Select(ReadApp)
                .OfType<AudioApp>()
                .OrderBy(app => app.Id == SystemSoundsId) // System sounds last
                .ThenBy(app => app.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
            var master = device.AudioEndpointVolume;
            return new AudioMixerState(true, ToPercent(master.MasterVolumeLevelScalar), master.Mute, apps)
            {
                Outputs = Devices(DataFlow.Render),
                Microphones = Devices(DataFlow.Capture),
            };
        }
    }

    // Every device of one kind that can be used now, with Windows' choice marked. Under _lock.
    private List<AudioDevice> Devices(DataFlow flow)
    {
        var devices = new List<AudioDevice>();
        if (_enumerator is null)
        {
            return devices;
        }

        string? defaultId = null;
        if (_enumerator.TryGetDefaultAudioEndpoint(flow, Role.Multimedia, out var current))
        {
            using (current)
            {
                defaultId = current.ID;
            }
        }

        using var all = _enumerator.EnumerateAudioEndPoints(flow, DeviceState.Active);
        foreach (MMDevice found in all)
        {
            using (found)
            {
                devices.Add(new AudioDevice(found.ID, found.FriendlyName, found.ID == defaultId));
            }
        }

        return devices.OrderBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    // Opens the default output, again if Windows has picked another. Call only while holding _lock.
    private bool TryOpen([NotNullWhen(true)] out MMDevice? device)
    {
        device = null;
        if (_disposed)
        {
            return false;
        }

        if (_enumerator is null)
        {
            _enumerator = new MMDeviceEnumerator();
            _notifications = _enumerator.CreateNotificationClient(useSynchronizationContext: false);
            _notifications.DefaultDeviceChanged += (_, e) =>
            {
                // On an audio thread: only note it; the next read opens the new device.
                if (e.Flow == DataFlow.Render)
                {
                    _deviceChanged = true;
                }

                RaiseChanged();
            };

            // Headphones or a microphone plugged in or out changes what can be picked.
            _notifications.DeviceAdded += (_, _) => RaiseChanged();
            _notifications.DeviceRemoved += (_, _) => RaiseChanged();
            _notifications.DeviceStateChanged += (_, _) => RaiseChanged();
        }

        if (_deviceChanged)
        {
            _deviceChanged = false;
            CloseDevice();
        }

        if (_device is null
            && _enumerator.TryGetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia, out var found))
        {
            found.AudioEndpointVolume.OnVolumeNotification += _ => RaiseChanged();
            found.AudioSessionManager.OnSessionCreated += (_, _) => RaiseChanged();
            _device = found;
        }

        device = _device;
        return device is not null;
    }

    // Starts following sessions that are new and lets go of ones that have ended. Under _lock.
    private void UpdateSessions(MMDevice device)
    {
        var manager = device.AudioSessionManager;
        manager.RefreshSessions();
        var sessions = manager.Sessions;
        var open = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < sessions.Count; i++)
        {
            var control = sessions[i];
            try
            {
                if (control.State != AudioSessionState.AudioSessionStateExpired)
                {
                    string id = control.GetSessionInstanceIdentifier;
                    open.Add(id);
                    if (!_sessions.ContainsKey(id) && Describe(control) is { } app)
                    {
                        var watcher = new SessionWatcher(RaiseChanged);
                        control.RegisterEventClient(watcher);
                        _sessions.Add(id, new Session(control, watcher, app));
                        continue; // kept, so not disposed below
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Debug(ex, "Couldn't follow an audio session");
            }

            control.Dispose();
        }

        foreach (string ended in _sessions.Keys.Where(key => !open.Contains(key)).ToList())
        {
            Release(ended);
        }
    }

    private void Release(string id)
    {
        if (_sessions.Remove(id, out var session))
        {
            Try(() =>
            {
                session.Control.UnRegisterEventClient(session.Watcher);
                session.Control.Dispose();
            });
        }
    }

    private void CloseDevice()
    {
        foreach (string id in _sessions.Keys.ToList())
        {
            Release(id);
        }

        _device?.Dispose();
        _device = null;
    }

    private void OnDevice(Action<MMDevice> change)
    {
        lock (_lock)
        {
            if (TryOpen(out var device))
            {
                Try(() => change(device));
            }
        }
    }

    private void OnSessions(string appId, Action<AudioSessionControl> change)
    {
        lock (_lock)
        {
            foreach (var session in _sessions.Values.Where(session => session.App.Id == appId))
            {
                Try(() => change(session.Control));
            }
        }
    }

    private void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

    private sealed record AppDescription(string Id, string Name, string ProcessName, string? ExecutablePath);

    private sealed record Session(AudioSessionControl Control, SessionWatcher Watcher, AppDescription App);

    // What Windows tells us about one session. These arrive on audio threads.
    private sealed class SessionWatcher(Action changed) : IAudioSessionEventsHandler
    {
        public void OnVolumeChanged(float volume, bool isMuted) => changed();

        public void OnStateChanged(AudioSessionState state) => changed();

        public void OnSessionDisconnected(AudioSessionDisconnectReason disconnectReason) => changed();

        public void OnDisplayNameChanged(string displayName)
        {
        }

        public void OnIconPathChanged(string iconPath)
        {
        }

        public void OnChannelVolumeChanged(uint channelCount, nint newVolumes, uint channelIndex)
        {
        }

        public void OnGroupingParamChanged(ref Guid groupingId)
        {
        }
    }
}
