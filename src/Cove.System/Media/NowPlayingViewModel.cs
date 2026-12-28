using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Cove.UI.Kit;
using Serilog;

namespace Cove.SystemModules.Media;

/// <summary>
/// The Now Playing panel's logic (card S-05): what's playing, where it is, and the controls.
/// </summary>
/// <remarks>
/// Create and use it on the UI thread. The media source raises its events on background threads; they
/// are posted back through the given context. Dispose it when the panel closes.
/// </remarks>
public sealed partial class NowPlayingViewModel : ObservableObject, IDisposable
{
    private const string NothingPlaying = "Nothing playing";

    private readonly IMediaSessionSource? _source;
    private readonly IAppDetailsReader _apps;
    private readonly SynchronizationContext _ui;
    private readonly TimeProvider _time;

    private MediaTimeline? _timeline;

    // Counts reads, so a slow one that finishes late doesn't overwrite a newer one.
    private int _version;

    // True while this class sets a bound property, so it isn't taken for the user's choice.
    private bool _updating;
    private bool _disposed;

    [ObservableProperty]
    private string _title = NothingPlaying;

    [ObservableProperty]
    private string _artist = string.Empty;

    [ObservableProperty]
    private ImageSource? _cover;

    [ObservableProperty]
    private string _appName = string.Empty;

    [ObservableProperty]
    private ImageSource? _appIcon;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlayPauseGlyph), nameof(PlayPauseLabel))]
    private bool _isPlaying;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PlayPauseCommand), nameof(NextCommand), nameof(PreviousCommand))]
    private bool _hasPlayer;

    [ObservableProperty]
    private bool _canSeek;

    [ObservableProperty]
    private double _positionSeconds;

    [ObservableProperty]
    private double _durationSeconds;

    [ObservableProperty]
    private string _positionText = string.Empty;

    [ObservableProperty]
    private string _durationText = string.Empty;

    [ObservableProperty]
    private bool _hasManyPlayers;

    [ObservableProperty]
    private PlayerChoice? _selectedPlayer;

    /// <param name="source">The media source, or null while the module is off.</param>
    /// <param name="apps">Looks up the playing app's name and icon.</param>
    /// <param name="ui">The UI thread's context.</param>
    /// <param name="time">The clock. Leave it out for the real one; tests pass their own.</param>
    public NowPlayingViewModel(
        IMediaSessionSource? source,
        IAppDetailsReader apps,
        SynchronizationContext ui,
        TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(apps);
        ArgumentNullException.ThrowIfNull(ui);
        _source = source;
        _apps = apps;
        _ui = ui;
        _time = time ?? TimeProvider.System;

        if (_source is not null)
        {
            _source.Changed += OnSourceChanged;
            _source.TimelineChanged += OnTimelineChanged;
            _source.PlayersChanged += OnSourceChanged;
        }
    }

    /// <summary>The apps with media open, for the switcher.</summary>
    public ObservableCollection<PlayerChoice> Players { get; } = new();

    public string PlayPauseGlyph => IsPlaying ? Glyphs.Pause : Glyphs.Play;

    public string PlayPauseLabel => IsPlaying ? "Pause" : "Play";

    /// <summary>True while the user drags the seek bar, so the clock doesn't move it away.</summary>
    public bool IsDragging { get; private set; }

    /// <summary>Reads everything again from the source.</summary>
    public async Task RefreshAsync()
    {
        if (_disposed || _source is null)
        {
            return;
        }

        int version = ++_version;
        try
        {
            var snapshot = await _source.ReadCurrentAsync();
            if (_disposed || version != _version)
            {
                return;
            }

            await ShowPlayersAsync(version);
            if (_disposed || version != _version)
            {
                return;
            }

            HasPlayer = snapshot is not null;
            IsPlaying = snapshot?.IsPlaying ?? false;
            // The title can be blank for a moment while a player switches tracks.
            Title = string.IsNullOrWhiteSpace(snapshot?.Song.Title) ? NothingPlaying : snapshot.Song.Title;
            Artist = snapshot?.Song.Artist ?? string.Empty;
            Cover = ToImage(snapshot?.Song.AlbumArt);

            var app = snapshot is null ? null : await _apps.ReadAsync(snapshot.Song.SourceAppId);
            if (_disposed || version != _version)
            {
                return;
            }

            AppName = app?.Name ?? string.Empty;
            AppIcon = ToImage(app?.Icon);
            ReadTimeline();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Couldn't show what's playing");
        }
    }

    /// <summary>Moves the seek bar along. The view calls this a few times a second.</summary>
    public void UpdatePosition()
    {
        if (IsDragging)
        {
            return;
        }

        var position = _timeline?.PositionAt(_time.GetUtcNow()) ?? TimeSpan.Zero;
        var duration = _timeline?.Duration ?? TimeSpan.Zero;

        _updating = true;
        DurationSeconds = duration.TotalSeconds;
        PositionSeconds = position.TotalSeconds;
        _updating = false;

        // Blank rather than 0:00 when the player doesn't say how long the song is.
        PositionText = duration > TimeSpan.Zero ? Format(position) : string.Empty;
        DurationText = duration > TimeSpan.Zero ? Format(duration) : string.Empty;
    }

    public void StartDrag() => IsDragging = true;

    public void EndDrag()
    {
        IsDragging = false;
        Seek(TimeSpan.FromSeconds(PositionSeconds));
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_source is not null)
        {
            _source.Changed -= OnSourceChanged;
            _source.TimelineChanged -= OnTimelineChanged;
            _source.PlayersChanged -= OnSourceChanged;
        }
    }

    partial void OnPositionSecondsChanged(double value)
    {
        // The user moved the bar with a click or the keys. A drag seeks once, when it ends.
        if (!_updating && !IsDragging)
        {
            Seek(TimeSpan.FromSeconds(value));
        }
    }

    partial void OnSelectedPlayerChanged(PlayerChoice? value)
    {
        if (!_updating && value is not null)
        {
            _source?.SelectPlayer(value.AppId);
        }
    }

    [RelayCommand(CanExecute = nameof(HasPlayer))]
    private Task PlayPauseAsync() => SendAsync(source => IsPlaying ? source.PauseAsync() : source.PlayAsync());

    [RelayCommand(CanExecute = nameof(HasPlayer))]
    private Task NextAsync() => SendAsync(source => source.NextAsync());

    [RelayCommand(CanExecute = nameof(HasPlayer))]
    private Task PreviousAsync() => SendAsync(source => source.PreviousAsync());

    private async Task SendAsync(Func<IMediaSessionSource, Task<bool>> control)
    {
        if (_source is null)
        {
            return;
        }

        try
        {
            await control(_source);
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "A media control failed");
        }
    }

    private async void Seek(TimeSpan position)
    {
        if (_source is null || _timeline is not { CanSeek: true })
        {
            return;
        }

        // Show the new position at once; the player reports it a moment later.
        _timeline = _timeline with { Position = position, UpdatedAt = _time.GetUtcNow() };
        UpdatePosition();
        await SendAsync(source => source.SeekAsync(position));
    }

    private void ReadTimeline()
    {
        _timeline = _source?.ReadTimeline();
        CanSeek = _timeline is { CanSeek: true } && _timeline.Duration > TimeSpan.Zero;
        UpdatePosition();
    }

    private async Task ShowPlayersAsync(int version)
    {
        var players = _source?.ListPlayers() ?? [];
        var choices = new List<PlayerChoice>();
        foreach (var player in players)
        {
            choices.Add(new PlayerChoice(player.AppId, (await _apps.ReadAsync(player.AppId)).Name));
        }

        if (_disposed || version != _version)
        {
            return;
        }

        _updating = true;

        // Rebuilt only when it changed, so keyboard focus in the switcher isn't lost.
        if (!Players.SequenceEqual(choices))
        {
            Players.Clear();
            choices.ForEach(Players.Add);
        }

        var selected = players.FirstOrDefault(player => player.IsSelected)?.AppId;
        SelectedPlayer = Players.FirstOrDefault(choice => choice.AppId == selected);
        HasManyPlayers = Players.Count > 1;
        _updating = false;
    }

    private void OnSourceChanged(object? sender, EventArgs e) => _ui.Post(_ => _ = RefreshAsync(), null);

    private void OnTimelineChanged(object? sender, EventArgs e) => _ui.Post(
        _ =>
        {
            if (!_disposed)
            {
                ReadTimeline();
            }
        },
        null);

    private static string Format(TimeSpan time) =>
        time.ToString(time >= TimeSpan.FromHours(1) ? @"h\:mm\:ss" : @"m\:ss");

    // Null for no picture, or one that can't be decoded, which shows the placeholder.
    private static ImageSource? ToImage(byte[]? bytes)
    {
        if (bytes is null || bytes.Length == 0)
        {
            return null;
        }

        try
        {
            var image = new BitmapImage();
            using var stream = new MemoryStream(bytes);
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "Couldn't decode a picture");
            return null;
        }
    }
}
