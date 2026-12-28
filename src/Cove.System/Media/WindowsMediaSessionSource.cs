using System.IO;
using System.Runtime.InteropServices;
using Cove.Core.Contracts;
using Serilog;
using Windows.Foundation;
using Windows.Media.Control;
using Windows.Storage.Streams;

namespace Cove.SystemModules.Media;

/// <summary>
/// The real <see cref="IMediaSessionSource"/>: reads what's playing from Windows' media session manager
/// (the same players shown in the Windows volume flyout: Spotify, browser tabs, VLC…).
/// </summary>
/// <remarks>
/// <para>
/// Windows API: <c>GlobalSystemMediaTransportControlsSessionManager</c> in <c>Windows.Media.Control</c>.
/// It has one "current" session (the player Windows thinks you care about), which we follow until the
/// user picks another app with <see cref="SelectPlayer"/>. We watch the manager for sessions opening,
/// closing or changing, and the followed session for song, play/pause and position changes.
/// </para>
/// <para>
/// Players come and go at any time, so every read handles "no player" and "the player just closed".
/// Windows raises these events on background threads.
/// </para>
/// </remarks>
public sealed class WindowsMediaSessionSource : IMediaSessionSource
{
    // Album art bigger than this is skipped. Thumbnails are normally well under 1 MB; the cap stops a
    // misbehaving player from making Cove hold a huge image in memory.
    private const long MaxAlbumArtBytes = 5 * 1024 * 1024;

    // Guards _manager, _session, _pickedAppId and _disposed: Windows events can arrive on any thread.
    private readonly object _lock = new();
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _session;
    private bool _disposed;

    // The app the user picked, or null to follow Windows' current session.
    private string? _pickedAppId;

    // Every open session, watched for song alerts from any app. Guarded by _lock.
    private readonly List<GlobalSystemMediaTransportControlsSession> _watched = new();

    /// <inheritdoc />
    public event EventHandler? AnyPlayerChanged;

    /// <inheritdoc />
    public event EventHandler? Changed;

    /// <inheritdoc />
    public event EventHandler? TimelineChanged;

    /// <inheritdoc />
    public event EventHandler? PlayersChanged;

    /// <inheritdoc />
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask(cancellationToken);

        lock (_lock)
        {
            if (_disposed)
            {
                // Turned off while we were waiting for Windows.
                return;
            }

            _manager = manager;
            _manager.CurrentSessionChanged += OnCurrentSessionChanged;
            _manager.SessionsChanged += OnSessionsChanged;
            FollowSession();
            WatchAll();
        }
    }

    /// <inheritdoc />
    public async Task<MediaSnapshot?> ReadCurrentAsync()
    {
        GlobalSystemMediaTransportControlsSession? session;
        lock (_lock)
        {
            session = _session;
        }

        return session is null ? null : await ReadSessionAsync(session);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<MediaSnapshot>> ReadAllAsync()
    {
        List<GlobalSystemMediaTransportControlsSession> sessions;
        lock (_lock)
        {
            sessions = _watched.DistinctBy(session => session.SourceAppUserModelId).ToList();
        }

        var snapshots = new List<MediaSnapshot>();
        foreach (var session in sessions)
        {
            if (await ReadSessionAsync(session) is { } snapshot)
            {
                snapshots.Add(snapshot);
            }
        }

        return snapshots;
    }

    /// <inheritdoc />
    public async Task<bool> NextAsync(string appId)
    {
        GlobalSystemMediaTransportControlsSession? session;
        lock (_lock)
        {
            session = FindSession(appId);
        }

        if (session is null)
        {
            return false;
        }

        try
        {
            return await session.TrySkipNextAsync().AsTask();
        }
        catch (COMException ex)
        {
            Log.Debug(ex, "Media session went away while skipping");
            return false;
        }
    }

    // One app's song and whether it's playing, or null if it closed meanwhile.
    private static async Task<MediaSnapshot?> ReadSessionAsync(GlobalSystemMediaTransportControlsSession session)
    {
        try
        {
            var properties = await session.TryGetMediaPropertiesAsync().AsTask();

            if (properties is null)
            {
                return null;
            }

            // Some players briefly report an empty title while switching tracks. It's passed on, so the
            // tracker can tell that apart from the player closing.
            byte[]? albumArt = await ReadAlbumArtAsync(properties.Thumbnail);
            var song = new SongInfo(properties.Title ?? string.Empty, properties.Artist ?? string.Empty, albumArt, session.SourceAppUserModelId);
            bool isPlaying = session.GetPlaybackInfo()?.PlaybackStatus
                == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

            return new MediaSnapshot(song, isPlaying);
        }
        catch (COMException ex)
        {
            // The player closed while we were reading it. Report "nothing playing"; if another player
            // takes over, Windows raises CurrentSessionChanged and we read again.
            Log.Debug(ex, "Media session went away while reading it");
            return null;
        }
    }

    /// <inheritdoc />
    public MediaTimeline? ReadTimeline()
    {
        GlobalSystemMediaTransportControlsSession? session;
        lock (_lock)
        {
            session = _session;
        }

        if (session is null)
        {
            return null;
        }

        try
        {
            var timeline = session.GetTimelineProperties();
            var playback = session.GetPlaybackInfo();
            return new MediaTimeline(
                timeline.Position - timeline.StartTime,
                timeline.EndTime - timeline.StartTime,
                playback?.Controls.IsPlaybackPositionEnabled == true,
                playback?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                timeline.LastUpdatedTime,
                playback?.PlaybackRate ?? 1);
        }
        catch (COMException ex)
        {
            Log.Debug(ex, "Media session went away while reading its position");
            return null;
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<MediaPlayerInfo> ListPlayers()
    {
        lock (_lock)
        {
            if (_manager is null)
            {
                return [];
            }

            try
            {
                string? selected = _session?.SourceAppUserModelId;

                // One entry per app: the app id is all we have to tell sessions apart.
                return _manager.GetSessions()
                    .DistinctBy(session => session.SourceAppUserModelId)
                    .Select(session => new MediaPlayerInfo(
                        session.SourceAppUserModelId,
                        session.GetPlaybackInfo()?.PlaybackStatus
                            == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                        session.SourceAppUserModelId == selected))
                    .ToList();
            }
            catch (COMException ex)
            {
                Log.Debug(ex, "A media session went away while listing players");
                return [];
            }
        }
    }

    /// <inheritdoc />
    public void SelectPlayer(string appId)
    {
        ArgumentException.ThrowIfNullOrEmpty(appId);
        lock (_lock)
        {
            if (_manager is null || FindSession(appId) is null)
            {
                return;
            }

            _pickedAppId = appId;
            FollowSession();
        }

        RaiseChanged();
        TimelineChanged?.Invoke(this, EventArgs.Empty);
        PlayersChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc />
    public Task<bool> PlayAsync() => ControlAsync(session => session.TryPlayAsync());

    /// <inheritdoc />
    public Task<bool> PauseAsync() => ControlAsync(session => session.TryPauseAsync());

    /// <inheritdoc />
    public Task<bool> NextAsync() => ControlAsync(session => session.TrySkipNextAsync());

    /// <inheritdoc />
    public Task<bool> PreviousAsync() => ControlAsync(session => session.TrySkipPreviousAsync());

    /// <inheritdoc />
    // Windows wants the position in ticks (units of 100 nanoseconds), which is what TimeSpan.Ticks gives.
    // The song's timeline doesn't always start at zero, so add where it starts (see ReadTimeline).
    public Task<bool> SeekAsync(TimeSpan position) =>
        ControlAsync(session => session.TryChangePlaybackPositionAsync(
            (session.GetTimelineProperties().StartTime + position).Ticks));

    /// <summary>Stops listening to Windows.</summary>
    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            if (_manager is not null)
            {
                _manager.CurrentSessionChanged -= OnCurrentSessionChanged;
                _manager.SessionsChanged -= OnSessionsChanged;
                _manager = null;
            }

            WatchSession(null);
            WatchAll();
        }
    }

    // Moves the any-app subscriptions to the sessions open now (to none once _manager is null).
    // Call only while holding _lock.
    private void WatchAll()
    {
        foreach (var session in _watched)
        {
            session.MediaPropertiesChanged -= OnAnyPropertiesChanged;
            session.PlaybackInfoChanged -= OnAnyPlaybackChanged;
        }

        _watched.Clear();
        if (_manager is null)
        {
            return;
        }

        foreach (var session in _manager.GetSessions())
        {
            session.MediaPropertiesChanged += OnAnyPropertiesChanged;
            session.PlaybackInfoChanged += OnAnyPlaybackChanged;
            _watched.Add(session);
        }
    }

    private void OnAnyPropertiesChanged(
        GlobalSystemMediaTransportControlsSession sender, MediaPropertiesChangedEventArgs args) =>
        AnyPlayerChanged?.Invoke(this, EventArgs.Empty);

    private void OnAnyPlaybackChanged(
        GlobalSystemMediaTransportControlsSession sender, PlaybackInfoChangedEventArgs args) =>
        AnyPlayerChanged?.Invoke(this, EventArgs.Empty);

    // Moves our subscriptions from the old current session to the new one (or to none).
    // Call only while holding _lock.
    private void WatchSession(GlobalSystemMediaTransportControlsSession? session)
    {
        if (_session is not null)
        {
            _session.MediaPropertiesChanged -= OnMediaPropertiesChanged;
            _session.PlaybackInfoChanged -= OnPlaybackInfoChanged;
            _session.TimelinePropertiesChanged -= OnTimelinePropertiesChanged;
        }

        _session = session;

        if (_session is not null)
        {
            _session.MediaPropertiesChanged += OnMediaPropertiesChanged;
            _session.PlaybackInfoChanged += OnPlaybackInfoChanged;
            _session.TimelinePropertiesChanged += OnTimelinePropertiesChanged;
        }
    }

    // Watches the picked app's session, or Windows' current one if nothing is picked or the picked
    // app has closed. Call only while holding _lock.
    private void FollowSession()
    {
        if (_manager is null)
        {
            return;
        }

        var picked = _pickedAppId is null ? null : FindSession(_pickedAppId);
        if (picked is null)
        {
            _pickedAppId = null;
        }

        WatchSession(picked ?? _manager.GetCurrentSession());
    }

    private GlobalSystemMediaTransportControlsSession? FindSession(string appId) =>
        _manager?.GetSessions().FirstOrDefault(session => session.SourceAppUserModelId == appId);

    private void OnCurrentSessionChanged(
        GlobalSystemMediaTransportControlsSessionManager sender, CurrentSessionChangedEventArgs args) => Refollow();

    private void OnSessionsChanged(
        GlobalSystemMediaTransportControlsSessionManager sender, SessionsChangedEventArgs args)
    {
        lock (_lock)
        {
            if (!_disposed)
            {
                WatchAll();
            }
        }

        Refollow();
        PlayersChanged?.Invoke(this, EventArgs.Empty);
        AnyPlayerChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Refollow()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            FollowSession();
        }

        RaiseChanged();
        TimelineChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnTimelinePropertiesChanged(
        GlobalSystemMediaTransportControlsSession sender, TimelinePropertiesChangedEventArgs args) =>
        TimelineChanged?.Invoke(this, EventArgs.Empty);

    private void OnMediaPropertiesChanged(
        GlobalSystemMediaTransportControlsSession sender, MediaPropertiesChangedEventArgs args) => RaiseChanged();

    private void OnPlaybackInfoChanged(
        GlobalSystemMediaTransportControlsSession sender, PlaybackInfoChangedEventArgs args) => RaiseChanged();

    private void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

    // Sends one control to the current player. Windows' Try… methods answer true or false
    // themselves; we add false for "no player" and for "the player closed while we asked".
    private async Task<bool> ControlAsync(
        Func<GlobalSystemMediaTransportControlsSession, IAsyncOperation<bool>> control)
    {
        GlobalSystemMediaTransportControlsSession? session;
        lock (_lock)
        {
            session = _session;
        }

        if (session is null)
        {
            return false;
        }

        try
        {
            return await control(session).AsTask();
        }
        catch (COMException ex)
        {
            Log.Debug(ex, "Media session went away while sending a control");
            return false;
        }
    }

    private static async Task<byte[]?> ReadAlbumArtAsync(IRandomAccessStreamReference? thumbnail)
    {
        if (thumbnail is null)
        {
            return null;
        }

        try
        {
            using IRandomAccessStreamWithContentType stream = await thumbnail.OpenReadAsync().AsTask();
            if (stream.Size == 0 || stream.Size > MaxAlbumArtBytes)
            {
                return null;
            }

            using var memory = new MemoryStream();
            await stream.AsStreamForRead().CopyToAsync(memory);
            return memory.ToArray();
        }
        catch (Exception ex) when (ex is COMException or IOException)
        {
            // Missing art isn't worth failing the whole read: show the song without a picture.
            Log.Warning(ex, "Couldn't read album art");
            return null;
        }
    }
}
