namespace Cove.SystemModules.Media;

/// <summary>
/// Tells Cove what's playing in Windows' media players (Spotify, browser tabs, VLC…) and when it changes.
/// The real one talks to Windows; tests use a fake so they don't need a real player.
/// </summary>
/// <remarks>
/// Call <see cref="StartAsync"/> once, then read with <see cref="ReadCurrentAsync"/> whenever
/// <see cref="Changed"/> fires. Dispose to stop listening to Windows.
/// </remarks>
public interface IMediaSessionSource : IDisposable
{
    /// <summary>
    /// Fires when anything about the current player changes: a new song, play or pause, or a player
    /// opening or closing. Call <see cref="ReadCurrentAsync"/> to find out what changed.
    /// Raised on a background thread, so don't touch WPF objects in the handler.
    /// </summary>
    event EventHandler? Changed;

    /// <summary>
    /// Fires when the current song's position or length is reported again. Separate from
    /// <see cref="Changed"/> because it can fire often. Raised on a background thread.
    /// </summary>
    event EventHandler? TimelineChanged;

    /// <summary>Fires when an app opens or closes its media. Raised on a background thread.</summary>
    event EventHandler? PlayersChanged;

    /// <summary>
    /// Fires when any app's song or play state changes, not only the current player's. Raised on a
    /// background thread.
    /// </summary>
    event EventHandler? AnyPlayerChanged;

    /// <summary>Reads what every app with media open is playing, paused ones included.</summary>
    Task<IReadOnlyList<MediaSnapshot>> ReadAllAsync();

    /// <summary>Asks <paramref name="appId"/> to skip to its next track, whether or not it's the current player.</summary>
    /// <returns>True if the app accepted; false if it has no media open or ignored the request.</returns>
    Task<bool> NextAsync(string appId);

    /// <summary>Connects to Windows' media session manager and starts watching for changes.</summary>
    /// <param name="cancellationToken">Cancelled if Cove is quitting while this is still starting.</param>
    Task StartAsync(CancellationToken cancellationToken);

    /// <summary>Reads what's playing right now.</summary>
    /// <returns>The current song and whether it's playing, or null if no player is open.</returns>
    Task<MediaSnapshot?> ReadCurrentAsync();

    /// <summary>Reads where the current song is.</summary>
    /// <returns>Its position and length, or null if no player is open.</returns>
    MediaTimeline? ReadTimeline();

    /// <summary>Every app with media open, paused ones included.</summary>
    IReadOnlyList<MediaPlayerInfo> ListPlayers();

    /// <summary>
    /// Makes <paramref name="appId"/> the current player, for reading and controls, until it closes.
    /// Does nothing if that app has no media open.
    /// </summary>
    void SelectPlayer(string appId);

    /// <summary>Asks the current player to play.</summary>
    /// <returns>True if the player accepted; false if there's no player or it ignored the request.</returns>
    Task<bool> PlayAsync();

    /// <summary>Asks the current player to pause.</summary>
    /// <returns>True if the player accepted; false if there's no player or it ignored the request.</returns>
    Task<bool> PauseAsync();

    /// <summary>Asks the current player to skip to the next track.</summary>
    /// <returns>True if the player accepted; false if there's no player or it ignored the request.</returns>
    Task<bool> NextAsync();

    /// <summary>Asks the current player to go back to the previous track.</summary>
    /// <returns>True if the player accepted; false if there's no player or it ignored the request.</returns>
    Task<bool> PreviousAsync();

    /// <summary>Asks the current player to jump to <paramref name="position"/> in the current track.</summary>
    /// <param name="position">Where to jump to, from the start of the track.</param>
    /// <returns>True if the player accepted; false if there's no player or it can't seek (many browser tabs can't).</returns>
    Task<bool> SeekAsync(TimeSpan position);
}
