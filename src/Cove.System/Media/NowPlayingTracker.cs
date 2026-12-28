using Cove.Core.Contracts;
using Serilog;

namespace Cove.SystemModules.Media;

/// <summary>
/// Watches the media source and publishes song and playback changes on the event bus.
/// </summary>
public sealed class NowPlayingTracker : IDisposable
{
    private const string SourceId = "media";

    private readonly IMediaSessionSource _source;
    private readonly IEventBus _bus;

    // Change events can arrive close together; this makes sure they're checked one at a time,
    // so two checks never compare against the same "last" snapshot at once.
    private readonly SemaphoreSlim _gate = new(1, 1);

    private MediaSnapshot? _last;

    // The last song each app was seen with, so every app can alert on its own new songs.
    private readonly Dictionary<string, SongInfo> _songs = new(StringComparer.Ordinal);

    // True until the first check: what's already open then isn't news, apart from the current song.
    private bool _isFirstCheck = true;

    /// <summary>Creates a tracker that reads from <paramref name="source"/> and publishes on <paramref name="bus"/>.</summary>
    public NowPlayingTracker(IMediaSessionSource source, IEventBus bus)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(bus);
        _source = source;
        _bus = bus;
    }

    /// <summary>
    /// Starts watching: listens for changes, connects to Windows, then reads what's playing right now.
    /// </summary>
    /// <param name="cancellationToken">Cancelled if Cove is quitting while this is still starting.</param>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        // Subscribe first, so a change that happens right after connecting isn't missed.
        _source.Changed += OnSourceChanged;
        _source.AnyPlayerChanged += OnSourceChanged;
        await _source.StartAsync(cancellationToken);
        await CheckAsync();
    }

    /// <summary>Stops listening for changes. The source itself is disposed by whoever created it.</summary>
    public void Dispose()
    {
        _source.Changed -= OnSourceChanged;
        _source.AnyPlayerChanged -= OnSourceChanged;
        _gate.Dispose();
    }

    // Event handlers must be async void, so an exception here would crash Cove.
    // Catch it and log instead (CLAUDE.md 10.2).
    private async void OnSourceChanged(object? sender, EventArgs e)
    {
        try
        {
            await CheckAsync();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Couldn't read the media session");
        }
    }

    // Reads what's playing now, compares it with last time, and publishes what changed.
    private async Task CheckAsync()
    {
        // One check at a time (see _gate).
        await _gate.WaitAsync();
        try
        {
            MediaSnapshot? current = await _source.ReadCurrentAsync();
            PublishNewSongs(await _source.ReadAllAsync(), current?.Song.SourceAppId);

            // Play/pause is about the current player only.
            MediaSnapshot? previous = _last;
            if (current is null)
            {
                _last = null;
                return;
            }

            if (string.IsNullOrWhiteSpace(current.Song.Title))
            {
                return;
            }

            _last = current;

            if (previous is null || previous.IsPlaying != current.IsPlaying)
            {
                PublishPlaybackChanged(current);
            }
        }
        finally
        {
            // Always let the next check in, even if reading failed.
            _gate.Release();
        }
    }

    // Alerts for each app that started a new song. currentAppId is the current player's.
    private void PublishNewSongs(IReadOnlyList<MediaSnapshot> players, string? currentAppId)
    {
        // Forget apps that closed, so their songs count as new if they come back.
        var open = players.Select(player => player.Song.SourceAppId).ToHashSet(StringComparer.Ordinal);
        foreach (string closed in _songs.Keys.Where(appId => !open.Contains(appId)).ToList())
        {
            _songs.Remove(closed);
        }

        foreach (var (song, isPlaying) in players)
        {
            // Some players report no title for a moment. Keeping the old song means it doesn't
            // alert again when its title comes back.
            if (string.IsNullOrWhiteSpace(song.Title))
            {
                continue;
            }

            // A song that isn't playing is left until it does, so a video that only loads stays quiet.
            if (!_isFirstCheck && !isPlaying)
            {
                continue;
            }

            _songs.TryGetValue(song.SourceAppId, out var previous);
            if (!IsNewSong(previous, song))
            {
                continue;
            }

            _songs[song.SourceAppId] = song;
            if (!_isFirstCheck || song.SourceAppId == currentAppId)
            {
                PublishSongChanged(song);
            }
        }

        _isFirstCheck = false;
    }

    private void PublishSongChanged(SongInfo song)
    {
        // "Title · Artist", or just the title when the player gives no artist.
        string message = string.IsNullOrEmpty(song.Artist) ? song.Title : $"{song.Title} · {song.Artist}";

        // This log line is what the card's done-when checks.
        Log.Information("Song changed: {Title}", song.Title);
        // One button: the pill shows at most one (SPEC.md §7).
        // It skips the app the alert is about, which may not be the current player.
        var next = new CoveAction("Next", () => _source.NextAsync(song.SourceAppId));
        _bus.Publish(new CoveEvent(CoveEventTypes.SongChanged, SourceId, AlertPriority.SongChanged, message, song)
        {
            Actions = [next],
        });
    }

    private void PublishPlaybackChanged(MediaSnapshot current)
    {
        var playback = new PlaybackInfo(current.IsPlaying, current.Song.SourceAppId);

        // No Message: play/pause updates Peek and the Now Playing panel, but never shows an Alert.
        _bus.Publish(new CoveEvent(CoveEventTypes.PlaybackChanged, SourceId, AlertPriority.SongChanged, null, playback));
    }

    // True when current is a different song from previous. Pausing or resuming is NOT a new song.
    // Compares title, artist and app only. Not AlbumArt: it's a byte[], and players often send the
    // same song again a moment later once the picture has loaded, which would look like a "new" song.
    private static bool IsNewSong(SongInfo? previous, SongInfo current)
    {
        if (previous is null)
        {
            // Nothing was playing before, so anything playing now is new.
            return true;
        }

        bool sameSong = previous.Title == current.Title
            && previous.Artist == current.Artist
            && previous.SourceAppId == current.SourceAppId;

        return !sameSong;
    }
}