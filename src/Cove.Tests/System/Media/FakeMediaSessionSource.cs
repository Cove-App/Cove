using Cove.SystemModules.Media;

namespace Cove.Tests.SystemModules.Media;

/// <summary>
/// A pretend media player for tests. Set what's "playing", and it raises Changed like Windows would.
/// Records which controls were sent to it.
/// </summary>
internal sealed class FakeMediaSessionSource : IMediaSessionSource
{
    private readonly List<string> _controls = new();
    private MediaSnapshot? _current;

    public event EventHandler? Changed;

    public event EventHandler? TimelineChanged;

    public event EventHandler? PlayersChanged;

    /// <summary>What ReadTimeline answers.</summary>
    public MediaTimeline? Timeline { get; private set; }

    /// <summary>What ListPlayers answers.</summary>
    public IReadOnlyList<MediaPlayerInfo> Players { get; private set; } = [];

    /// <summary>True once StartAsync was called.</summary>
    public bool Started { get; private set; }

    /// <summary>True once Dispose was called.</summary>
    public bool Disposed { get; private set; }

    /// <summary>When true, StartAsync throws, like Windows refusing to connect.</summary>
    public bool FailToStart { get; init; }

    /// <summary>What every control answers: true = "the player accepted it".</summary>
    public bool ControlsSucceed { get; set; } = true;

    /// <summary>The controls sent so far, in order, e.g. "play", "next", "seek 00:01:30".</summary>
    public IReadOnlyList<string> Controls => _controls;

    /// <summary>How many methods are listening to Changed (to check Dispose unsubscribes).</summary>
    public int ListenerCount => Changed?.GetInvocationList().Length ?? 0;

    public event EventHandler? AnyPlayerChanged;

    // What each app is playing, the current one included.
    private readonly Dictionary<string, MediaSnapshot> _apps = new();

    /// <summary>Sets what's playing without raising Changed (for the state before StartAsync).</summary>
    public void SetInitial(MediaSnapshot? snapshot) => SetCurrent(snapshot);

    /// <summary>Pretends the player changed to <paramref name="snapshot"/> (null = player closed).</summary>
    public void ChangeTo(MediaSnapshot? snapshot)
    {
        SetCurrent(snapshot);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Pretends an app that isn't the current player changed.</summary>
    public void ChangeOtherTo(MediaSnapshot snapshot)
    {
        _apps[snapshot.Song.SourceAppId] = snapshot;
        AnyPlayerChanged?.Invoke(this, EventArgs.Empty);
    }

    public Task<IReadOnlyList<MediaSnapshot>> ReadAllAsync() =>
        Task.FromResult<IReadOnlyList<MediaSnapshot>>(_apps.Values.ToList());

    public Task<bool> NextAsync(string appId) => Record($"next {appId}");

    private void SetCurrent(MediaSnapshot? snapshot)
    {
        if (snapshot is not null)
        {
            _apps[snapshot.Song.SourceAppId] = snapshot;
        }
        else if (_current is not null)
        {
            _apps.Remove(_current.Song.SourceAppId);
        }

        _current = snapshot;
    }

    /// <summary>Pretends the player reported a new position.</summary>
    public void ChangeTimelineTo(MediaTimeline? timeline)
    {
        Timeline = timeline;
        TimelineChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Pretends apps opened or closed their media.</summary>
    public void ChangePlayersTo(params MediaPlayerInfo[] players)
    {
        Players = players;
        PlayersChanged?.Invoke(this, EventArgs.Empty);
    }

    public MediaTimeline? ReadTimeline() => Timeline;

    public IReadOnlyList<MediaPlayerInfo> ListPlayers() => Players;

    public void SelectPlayer(string appId) => _controls.Add($"select {appId}");

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (FailToStart)
        {
            throw new InvalidOperationException("Fake: couldn't connect to the media manager.");
        }

        Started = true;
        return Task.CompletedTask;
    }

    public Task<MediaSnapshot?> ReadCurrentAsync() => Task.FromResult(_current);

    public Task<bool> PlayAsync() => Record("play");

    public Task<bool> PauseAsync() => Record("pause");

    public Task<bool> NextAsync() => Record("next");

    public Task<bool> PreviousAsync() => Record("previous");

    public Task<bool> SeekAsync(TimeSpan position) => Record($"seek {position}");

    public void Dispose() => Disposed = true;

    private Task<bool> Record(string control)
    {
        _controls.Add(control);
        return Task.FromResult(ControlsSucceed);
    }
}
