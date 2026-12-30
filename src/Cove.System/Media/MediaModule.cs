using Cove.Core.Contracts;
using Cove.SystemModules.Audio;

namespace Cove.SystemModules.Media;

/// <summary>
/// The Media and Mixer module: watches what's playing in Windows, publishes song and play/pause changes,
/// controls each app's volume, and provides the "play", "pause", "next", "previous" and "vol" commands.
/// </summary>
public sealed class MediaModule : IModule
{
    /// <summary>This module's id, also the <see cref="CoveEvent.Source"/> of its events.</summary>
    public const string ModuleId = "media";

    private readonly IEventBus _bus;
    private readonly Func<IMediaSessionSource> _createSource;
    private readonly Func<IAudioMixer>? _createMixer;
    private IMediaSessionSource? _source;
    private NowPlayingTracker? _tracker;
    private IAudioMixer? _mixer;

    /// <summary>Creates the module, using Windows' media session manager and audio devices.</summary>
    public MediaModule(IEventBus bus)
        : this(bus, () => new WindowsMediaSessionSource(), () => new WindowsAudioMixer())
    {
    }

    /// <summary>
    /// Creates the module with a custom media source and mixer. Tests use this to pass fakes, so they
    /// need no real player or audio device.
    /// </summary>
    /// <param name="bus">Where song and play/pause changes are published.</param>
    /// <param name="createSource">Makes a new source each time the module is turned on.</param>
    /// <param name="createMixer">Makes a new mixer each time the module is turned on; left out, there's none.</param>
    public MediaModule(IEventBus bus, Func<IMediaSessionSource> createSource, Func<IAudioMixer>? createMixer = null)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(createSource);
        _bus = bus;
        _createSource = createSource;
        _createMixer = createMixer;

        Commands =
        [
            new MediaControlCommand("play", ["resume"], "Play the current song.", () => _source, s => s.PlayAsync()),
            new MediaControlCommand("pause", [], "Pause the current song.", () => _source, s => s.PauseAsync()),
            new MediaControlCommand("next", ["skip"], "Skip to the next song.", () => _source, s => s.NextAsync()),
            new MediaControlCommand("previous", ["back"], "Go back to the previous song.", () => _source, s => s.PreviousAsync()),
            new VolumeCommand(() => _mixer),
        ];

        // The panel reads the current source and mixer each time it opens, so it follows the module
        // being switched off and on.
        Panels =
        [
            new NowPlayingPanel(() => _source, new WindowsAppDetailsReader(), () => _mixer, new WindowsAppIconReader()),
        ];
    }

    /// <inheritdoc />
    public IReadOnlyList<IPanel> Panels { get; }

    /// <inheritdoc />
    public string Id => ModuleId;

    /// <inheritdoc />
    public string DisplayName => "Media and Mixer";

    /// <inheritdoc />
    public string Description => "Shows what's playing, and controls it and each app's volume.";

    /// <inheritdoc />
    public IReadOnlyList<ICoveCommand> Commands { get; }

    /// <inheritdoc />
    public async Task EnableAsync(CancellationToken cancellationToken)
    {
        var source = _createSource();
        var tracker = new NowPlayingTracker(source, _bus);
        try
        {
            await tracker.StartAsync(cancellationToken);
        }
        catch
        {
            // Didn't start: release what we made, then let the module loader log and disable us.
            tracker.Dispose();
            source.Dispose();
            throw;
        }

        _source = source;
        _tracker = tracker;

        // Opens no device until it's first used.
        _mixer = _createMixer?.Invoke();
    }

    /// <inheritdoc />
    public Task DisableAsync()
    {
        // Tracker first, so it stops listening before the source it listens to goes away.
        _tracker?.Dispose();
        _source?.Dispose();
        _mixer?.Dispose();
        _tracker = null;
        _source = null;
        _mixer = null;
        return Task.CompletedTask;
    }
}
