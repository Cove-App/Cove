using Cove.Core.Contracts;
using Cove.SystemModules.Audio;

namespace Cove.SystemModules.Media;

/// <summary>
/// The Media and Mixer panel: M in the Cove key Menu, Ctrl+Alt+M anywhere. It has two tabs, Now Playing
/// (card S-05) and Mixer (card S-10), and opens on Now Playing.
/// </summary>
/// <param name="source">The module's media source; returns null while the module is off.</param>
/// <param name="apps">Looks up the playing app's name and icon.</param>
/// <param name="mixer">The module's mixer; returns null while the module is off.</param>
/// <param name="icons">Looks up the mixer's app icons.</param>
public sealed class NowPlayingPanel(
    Func<IMediaSessionSource?> source,
    IAppDetailsReader apps,
    Func<IAudioMixer?> mixer,
    IAppIconReader icons) : IPanel
{
    /// <summary>The panel's id, for <see cref="IPanelHost.OpenPanel"/>.</summary>
    public const string PanelId = "media";

    // The open panel's state; each opening starts afresh.
    private MediaPanelViewModel? _open;

    public string Id => PanelId;

    public string Title => "Media and Mixer";

    public char MenuLetter => 'M';

    public object CreateView()
    {
        _open?.Dispose();

        // Panels are created on the UI thread, so this is the UI thread's context.
        var ui = SynchronizationContext.Current
            ?? throw new InvalidOperationException("The media panel must be created on the UI thread.");
        _open = new MediaPanelViewModel(
            new NowPlayingViewModel(source(), apps, ui),
            new MixerViewModel(mixer(), icons, ui));
        return new MediaView { DataContext = _open };
    }

    public void OnOpened(object? parameter)
    {
        _ = _open?.NowPlaying.RefreshAsync();
        _ = _open?.Mixer.RefreshAsync();
    }

    public void OnClosed()
    {
        _open?.Dispose();
        _open = null;
    }
}
