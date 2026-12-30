using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Cove.UI.Kit;

namespace Cove.SystemModules.Audio;

/// <summary>One slider in the Mixer: the master volume or one app's.</summary>
public sealed partial class MixerRow : ObservableObject
{
    private readonly Action<MixerRow, int> _setVolume;
    private readonly Action<MixerRow, bool> _setMuted;

    // True while Show sets the values, so that isn't taken for the user changing them.
    private bool _showing;

    [ObservableProperty]
    private ImageSource? _icon;

    [ObservableProperty]
    private double _volume;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MuteGlyph), nameof(MuteLabel))]
    private bool _isMuted;

    /// <param name="id">The app's <see cref="AudioApp.Id"/>; empty for the master volume.</param>
    /// <param name="name">What the row is called.</param>
    /// <param name="setVolume">Called when the user moves the slider.</param>
    /// <param name="setMuted">Called when the user mutes or unmutes.</param>
    public MixerRow(string id, string name, Action<MixerRow, int> setVolume, Action<MixerRow, bool> setMuted)
    {
        ArgumentNullException.ThrowIfNull(setVolume);
        ArgumentNullException.ThrowIfNull(setMuted);
        Id = id;
        Name = name;
        _setVolume = setVolume;
        _setMuted = setMuted;
        ToggleMuteCommand = new RelayCommand(() => IsMuted = !IsMuted);
    }

    public string Id { get; }

    public string Name { get; }

    public IRelayCommand ToggleMuteCommand { get; }

    /// <summary>True while the user drags the slider, so news from Windows doesn't move it away.</summary>
    public bool IsDragging { get; set; }

    public string MuteGlyph => IsMuted ? Glyphs.Mute : Glyphs.Volume;

    // These two are what screen readers say.
    public string MuteLabel => IsMuted ? $"Unmute {Name}" : $"Mute {Name}";

    public string SliderName => $"{Name} volume";

    /// <summary>Shows what Windows says.</summary>
    internal void Show(int volume, bool muted)
    {
        _showing = true;
        if (!IsDragging)
        {
            Volume = volume;
        }

        IsMuted = muted;
        _showing = false;
    }

    partial void OnVolumeChanged(double value)
    {
        if (!_showing)
        {
            _setVolume(this, (int)Math.Round(value));
        }
    }

    partial void OnIsMutedChanged(bool value)
    {
        if (!_showing)
        {
            _setMuted(this, value);
        }
    }
}
