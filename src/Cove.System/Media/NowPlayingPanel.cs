using Cove.Core.Contracts;

namespace Cove.SystemModules.Media;

/// <summary>The Now Playing panel: M in the Cove key Menu, Ctrl+Alt+M anywhere.</summary>
/// <param name="source">The module's media source; returns null while the module is off.</param>
/// <param name="apps">Looks up app names and icons.</param>
public sealed class NowPlayingPanel(Func<IMediaSessionSource?> source, IAppDetailsReader apps) : IPanel
{
    /// <summary>The panel's id, for <see cref="IPanelHost.OpenPanel"/>.</summary>
    public const string PanelId = "media";

    // The open panel's state; each opening starts afresh.
    private NowPlayingViewModel? _open;

    public string Id => PanelId;

    public string Title => "Now Playing";

    public char MenuLetter => 'M';

    public object CreateView()
    {
        _open?.Dispose();

        // Panels are created on the UI thread, so this is the UI thread's context.
        var ui = SynchronizationContext.Current
            ?? throw new InvalidOperationException("The Now Playing panel must be created on the UI thread.");
        _open = new NowPlayingViewModel(source(), apps, ui);
        return new NowPlayingView { DataContext = _open };
    }

    public void OnOpened(object? parameter) => _ = _open?.RefreshAsync();

    public void OnClosed()
    {
        _open?.Dispose();
        _open = null;
    }
}
