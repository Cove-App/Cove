using CommunityToolkit.Mvvm.ComponentModel;
using Cove.SystemModules.Audio;

namespace Cove.SystemModules.Media;

/// <summary>The Media and Mixer panel's two tabs. It opens on Now Playing.</summary>
public sealed partial class MediaPanelViewModel : ObservableObject, IDisposable
{
    // How much Up and Down change the playing app's volume: the same step as a keyboard's volume keys.
    private const int VolumeStep = 2;

    // 0 is Now Playing, 1 is the Mixer.
    [ObservableProperty]
    private int _selectedTab;

    public MediaPanelViewModel(NowPlayingViewModel nowPlaying, MixerViewModel mixer)
    {
        ArgumentNullException.ThrowIfNull(nowPlaying);
        ArgumentNullException.ThrowIfNull(mixer);
        NowPlaying = nowPlaying;
        Mixer = mixer;
    }

    public NowPlayingViewModel NowPlaying { get; }

    public MixerViewModel Mixer { get; }

    /// <summary>Turns the app that's playing up or down (Up and Down on Now Playing).</summary>
    public void ChangePlayingVolume(bool up) =>
        Mixer.ChangeVolumeOf(NowPlaying.SourceAppId, up ? VolumeStep : -VolumeStep);

    public void Dispose()
    {
        NowPlaying.Dispose();
        Mixer.Dispose();
    }
}
