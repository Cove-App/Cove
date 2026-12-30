using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Cove.SystemModules.Media;
using Cove.UI.Kit;
using Serilog;

namespace Cove.SystemModules.Audio;

/// <summary>
/// The Mixer tab's logic: the master volume and a row per app (card S-10), and the output and
/// microphone to use (card S-11).
/// </summary>
/// <remarks>
/// Create and use it on the UI thread. The mixer raises its event on background threads; it is posted
/// back through the given context. Dispose it when the panel closes.
/// </remarks>
public sealed partial class MixerViewModel : ObservableObject, IDisposable
{
    private readonly IAudioMixer? _mixer;
    private readonly IAppIconReader _icons;
    private readonly SynchronizationContext _ui;
    private readonly Dictionary<string, ImageSource?> _iconsByPath = new(StringComparer.OrdinalIgnoreCase);

    private IReadOnlyList<AudioApp> _apps = [];

    // Counts reads, so a slow one that finishes late doesn't overwrite a newer one.
    private int _version;
    private bool _disposed;

    [ObservableProperty]
    private bool _hasDevice;

    // Shown under the rows when there's nothing to list; null otherwise.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    private string? _message;

    // Shown when Windows refused to change the device; null otherwise.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSwitchError))]
    private string? _switchError;

    /// <param name="mixer">The mixer, or null while the module is off.</param>
    /// <param name="icons">Looks up each app's icon.</param>
    /// <param name="ui">The UI thread's context.</param>
    /// <param name="openSoundSettings">Opens Windows' Sound settings. Left out, it really does; tests pass their own.</param>
    public MixerViewModel(
        IAudioMixer? mixer,
        IAppIconReader icons,
        SynchronizationContext ui,
        Action? openSoundSettings = null)
    {
        ArgumentNullException.ThrowIfNull(icons);
        ArgumentNullException.ThrowIfNull(ui);
        _mixer = mixer;
        _icons = icons;
        _ui = ui;
        Master = new MixerRow(
            string.Empty,
            "Master volume",
            (_, percent) => Change(audio => audio.SetMasterVolume(percent)),
            (_, muted) => Change(audio => audio.SetMasterMute(muted)));
        Output = new DevicePicker(Glyphs.Headphone, "Choose the output", Toggle, Choose);
        Microphone = new DevicePicker(Glyphs.Microphone, "Choose the microphone", Toggle, Choose);
        OpenSoundSettingsCommand = new RelayCommand(openSoundSettings ?? OpenSoundSettings);

        if (_mixer is not null)
        {
            _mixer.Changed += OnMixerChanged;
        }
    }

    public MixerRow Master { get; }

    public ObservableCollection<MixerRow> Apps { get; } = new();

    /// <summary>Which output to use.</summary>
    public DevicePicker Output { get; }

    /// <summary>Which microphone to use.</summary>
    public DevicePicker Microphone { get; }

    /// <summary>The fallback button: Windows' own Sound settings.</summary>
    public IRelayCommand OpenSoundSettingsCommand { get; }

    public bool HasMessage => Message is not null;

    public bool HasSwitchError => SwitchError is not null;

    /// <summary>Reads everything again from the mixer.</summary>
    public async Task RefreshAsync()
    {
        if (_disposed || _mixer is null)
        {
            return;
        }

        int version = ++_version;
        try
        {
            var state = await _mixer.ReadAsync();
            if (_disposed || version != _version)
            {
                return;
            }

            Show(state);
            await ShowIconsAsync(state.Apps);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Couldn't read the volume mixer");
        }
    }

    /// <summary>Turns one media player's app up or down, if the mixer has it.</summary>
    /// <param name="mediaAppId">The player's id, or null if nothing is playing.</param>
    /// <param name="change">How much, in percent.</param>
    public void ChangeVolumeOf(string? mediaAppId, int change)
    {
        if (AudioAppMatcher.ForMediaApp(_apps, mediaAppId) is { } app
            && Apps.FirstOrDefault(row => row.Id == app.Id) is { } found)
        {
            found.Volume = Math.Clamp(found.Volume + change, 0, 100);
        }
    }

    /// <summary>Folds both device lists away.</summary>
    /// <returns>True if one was open.</returns>
    public bool CloseDevicePickers()
    {
        var wasOpen = Output.IsOpen || Microphone.IsOpen;
        Output.IsOpen = false;
        Microphone.IsOpen = false;
        return wasOpen;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_mixer is not null)
        {
            _mixer.Changed -= OnMixerChanged;
        }
    }

    // Rows are kept where possible, so keyboard focus isn't lost when the list changes.
    private void Show(AudioMixerState state)
    {
        _apps = state.Apps;
        HasDevice = state.HasDevice;
        Master.Show(state.Volume, state.IsMuted);

        for (var i = Apps.Count - 1; i >= 0; i--)
        {
            if (state.Apps.All(app => app.Id != Apps[i].Id))
            {
                Apps.RemoveAt(i);
            }
        }

        for (var i = 0; i < state.Apps.Count; i++)
        {
            var app = state.Apps[i];
            var row = Apps.FirstOrDefault(existing => existing.Id == app.Id);
            if (row is null)
            {
                row = new MixerRow(app.Id, app.Name, SetAppVolume, SetAppMute);
                Apps.Insert(i, row);
            }

            row.Show(app.Volume, app.IsMuted);
        }

        Message = !state.HasDevice ? "There's no sound output"
            : state.Apps.Count == 0 ? "No apps are using sound"
            : null;

        Output.Show(state.Outputs);
        Microphone.Show(state.Microphones);
    }

    // Opens one list at a time, or closes it.
    private void Toggle(DevicePicker picker)
    {
        var open = !picker.IsOpen;
        CloseDevicePickers();
        picker.IsOpen = open;
    }

    private void Choose(DevicePicker picker, AudioDevice device)
    {
        picker.IsOpen = false;
        if (_mixer is null || _disposed || device.IsDefault)
        {
            return;
        }

        var switched = false;
        try
        {
            switched = _mixer.SetDefaultDevice(device.Id);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Couldn't change the default device");
        }

        SwitchError = switched ? null : "Windows didn't switch. Try Sound settings.";
        _ = RefreshAsync();
    }

    private static void OpenSoundSettings()
    {
        try
        {
            Process.Start(new ProcessStartInfo("ms-settings:sound") { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Couldn't open Sound settings");
        }
    }

    private async Task ShowIconsAsync(IReadOnlyList<AudioApp> apps)
    {
        foreach (var app in apps)
        {
            if (app.ExecutablePath is not { } path)
            {
                continue;
            }

            if (!_iconsByPath.TryGetValue(path, out var icon))
            {
                icon = ImageBytes.ToImage(await _icons.ReadAsync(path));
                _iconsByPath[path] = icon;
            }

            if (Apps.FirstOrDefault(row => row.Id == app.Id) is { } found)
            {
                found.Icon = icon;
            }
        }
    }

    private void SetAppVolume(MixerRow row, int percent) => Change(mixer => mixer.SetAppVolume(row.Id, percent));

    private void SetAppMute(MixerRow row, bool muted) => Change(mixer => mixer.SetAppMute(row.Id, muted));

    private void Change(Action<IAudioMixer> change)
    {
        if (_mixer is null || _disposed)
        {
            return;
        }

        try
        {
            change(_mixer);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Couldn't change a volume");
        }
    }

    private void OnMixerChanged(object? sender, EventArgs e) => _ui.Post(_ => _ = RefreshAsync(), null);
}
