using Cove.Core.Contracts;
using Serilog;

namespace Cove.Core.Events;

/// <summary>
/// Turns events that carry a <see cref="CoveEvent.Message"/> into alerts on the pill, one at a time.
/// </summary>
/// <remarks>
/// <para>
/// The most important waiting alert shows next, and the oldest among equals, each for
/// <see cref="ShowTime"/> or <see cref="UrgentShowTime"/>; the pill changes straight from one to the
/// next. A more important alert takes over at once, and the one it replaced comes back afterwards for
/// its full time. Alerts of one kind that arrive within <see cref="MergeWindow"/> share one alert
/// (<see cref="AlertMerging"/>), and one that's already showing changes in place. S-15 adds quiet time.
/// </para>
/// <para>
/// While the mouse is on an alert its countdown is paused and nothing takes its place or merges into it,
/// so it can't change just as the user clicks its button (Lead, 2026-12-27).
/// </para>
/// <para>
/// While a panel or the Menu is open the pill turns alerts down, and they're held. When it closes, at
/// most one shows ("one thing at a time", SPEC.md §1): the most important wins, and the newest among
/// equals. Held alerts older than <see cref="HeldAlertMaxAge"/> are dropped, except failures and
/// "timer done", since a module can't take an alert back yet (K-08). An alert the panel opened over
/// isn't shown again.
/// </para>
/// <para>Use on the UI thread. Timer callbacks are posted back to it, as the event bus does.</para>
/// </remarks>
public sealed class AlertQueue : IDisposable
{
    /// <summary>How long an alert stays up (SPEC.md §5).</summary>
    public static readonly TimeSpan ShowTime = TimeSpan.FromSeconds(4);

    /// <summary>How long the mic, a finished timer or a failure stays up (CLAUDE.md 9.3).</summary>
    public static readonly TimeSpan UrgentShowTime = TimeSpan.FromSeconds(8);

    /// <summary>
    /// A held alert older than this is stale, e.g. a download the user already dealt with in the
    /// panel. Decided by the Lead on 2026-11-27, until K-08 lets modules withdraw alerts.
    /// </summary>
    public static readonly TimeSpan HeldAlertMaxAge = TimeSpan.FromSeconds(60);

    /// <summary>
    /// Alerts of one kind share one alert if they arrive this soon after the first of them (CLAUDE.md
    /// 9.3). Counted from the first, so a steady stream still ends one alert and starts another.
    /// </summary>
    public static readonly TimeSpan MergeWindow = TimeSpan.FromSeconds(5);

    private readonly IAlertDisplay _display;
    private readonly SynchronizationContext _uiContext;
    private readonly TimeProvider _time;
    private readonly ILogger? _logger;
    private readonly IDisposable _subscription;

    // Alerts waiting for the one on screen to finish, and alerts turned down while a panel is open.
    // Equally important ones are in the order they arrived.
    private readonly List<Pending> _waiting = new();

    private Pending? _current;
    private ITimer? _hideTimer;
    private DateTimeOffset _hideAt;
    private TimeSpan _timeLeft; // while the mouse is on the alert
    private bool _hovered;
    private bool _actionRunning;
    private bool _disposed;

    /// <param name="bus">Where alert events arrive. The queue subscribes to every event.</param>
    /// <param name="display">The pill.</param>
    /// <param name="uiContext">The UI thread's context; pass <see cref="SynchronizationContext.Current"/> on the UI thread.</param>
    /// <param name="time">The clock and timers. Leave it out for the real ones; tests pass a fake.</param>
    /// <param name="logger">Where failures are logged. Leave it out to use Cove's log; tests pass their own.</param>
    public AlertQueue(
        IEventBus bus,
        IAlertDisplay display,
        SynchronizationContext uiContext,
        TimeProvider? time = null,
        ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(display);
        ArgumentNullException.ThrowIfNull(uiContext);
        _display = display;
        _uiContext = uiContext;
        _time = time ?? TimeProvider.System;
        _logger = logger;

        _display.PanelClosed += OnPanelClosed;
        _display.ActionClicked += OnActionClicked;
        _display.AlertHoverChanged += OnAlertHoverChanged;

        // SubscribeAll is meant for the alert queue and logging (IEventBus).
        _subscription = bus.SubscribeAll(OnEvent);
    }

    // Looked up each time rather than stored, so a queue created before logging starts still logs.
    private ILogger Logger => _logger ?? Log.Logger;

    // The user is reading or using the alert on screen, so it mustn't end or change by itself.
    private bool IsCurrentInUse => _hovered || _actionRunning;

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _subscription.Dispose();
        _display.PanelClosed -= OnPanelClosed;
        _display.ActionClicked -= OnActionClicked;
        _display.AlertHoverChanged -= OnAlertHoverChanged;
        _hideTimer?.Dispose();
        _waiting.Clear();
    }

    /// <summary>
    /// Takes back the waiting and showing alerts a module published, for when it's switched off (card S-08).
    /// </summary>
    /// <param name="source">The module's id, as in <see cref="CoveEvent.Source"/>.</param>
    public void RemoveFrom(string source)
    {
        if (_disposed)
        {
            return;
        }

        _waiting.RemoveAll(pending => pending.Alert.Source == source);
        if (_current?.Alert.Source == source)
        {
            ShowNext();
        }
    }

    // Runs on the UI thread (the bus delivers there).
    private void OnEvent(CoveEvent coveEvent)
    {
        // An event without a message is never an alert (CoveEvent's contract).
        if (_disposed || coveEvent.Message is null)
        {
            return;
        }

        if (coveEvent.Actions.Count > 1)
        {
            // The design allows one action per alert (SPEC.md §7); the contract allows two until K-08.
            Logger.Warning(
                "Alert {EventType} from {Source} has {Count} buttons; the pill shows only the first",
                coveEvent.Type,
                coveEvent.Source,
                coveEvent.Actions.Count);
        }

        var now = _time.GetUtcNow();
        if (TryMerge(coveEvent, now))
        {
            return;
        }

        // A more important alert takes over at once (Lead, 2026-12-27), unless the user is using the
        // one showing.
        var pending = new Pending([coveEvent], now);
        var isNext = _current is null
            || (!IsCurrentInUse && coveEvent.Priority > _current.Alert.Priority);
        if (!isNext || !TryShow(pending))
        {
            _waiting.Add(pending);
        }
    }

    // Adds the event to an alert of its kind that's waiting or showing. False if it needs its own alert.
    private bool TryMerge(CoveEvent coveEvent, DateTimeOffset now)
    {
        var index = _waiting.FindLastIndex(pending => pending.Accepts(coveEvent, now));
        if (index >= 0)
        {
            _waiting[index] = _waiting[index].With(coveEvent);
            return true;
        }

        if (_current is null || IsCurrentInUse || !_current.Accepts(coveEvent, now))
        {
            return false;
        }

        // Turned down means a panel covers the current alert, which won't come back, so the event waits instead.
        var merged = _current.With(coveEvent);
        if (!_display.ShowAlert(merged.Alert))
        {
            return false;
        }

        _current = merged;
        StartHideTimer(merged, ShowTimeFor(merged.Alert));
        return true;
    }

    // Shows the alert in place of any current one, which goes back to waiting. False while a panel is open.
    private bool TryShow(Pending pending)
    {
        if (!_display.ShowAlert(pending.Alert))
        {
            return false;
        }

        if (_current is not null)
        {
            // First in line: it was showing, so it's older than any equally important one waiting.
            _waiting.Insert(0, _current);
        }

        _current = pending;
        StartHideTimer(pending, ShowTimeFor(pending.Alert));
        return true;
    }

    // Shows the most important waiting alert, if it's more important than the current one or there is none.
    private bool TryShowNextWaiting()
    {
        // MaxBy picks the first of equals, which is the oldest.
        var next = _waiting.MaxBy(pending => pending.Alert.Priority);
        if (next is null
            || (_current is not null && next.Alert.Priority <= _current.Alert.Priority)
            || !TryShow(next))
        {
            return false;
        }

        _waiting.Remove(next);
        return true;
    }

    private void StartHideTimer(Pending pending, TimeSpan showTime)
    {
        StopHideTimer();
        _hideAt = _time.GetUtcNow() + showTime;

        // TimeProvider timers fire on a thread-pool thread, and the pill must only be touched on the UI thread.
        _hideTimer = _time.CreateTimer(
            _ => _uiContext.Post(_ => OnShowTimeUp(pending), null),
            null,
            showTime,
            Timeout.InfiniteTimeSpan);
    }

    private void StopHideTimer()
    {
        _hideTimer?.Dispose();
        _hideTimer = null;
    }

    private void OnShowTimeUp(Pending pending)
    {
        // Not the current one any more if it was replaced or merged just as its time ran out. One the user
        // is using stays up: until the mouse leaves, or until its button's action finishes.
        if (_disposed || IsCurrentInUse || !ReferenceEquals(pending, _current))
        {
            return;
        }

        ShowNext();
    }

    // Moves on from the current alert: straight to the most important waiting one, or hides the pill.
    // If a panel opened meanwhile, the alert is turned down and all of them stay until it closes.
    private void ShowNext()
    {
        ForgetCurrent();
        if (!TryShowNextWaiting())
        {
            _display.HideAlert();
        }
    }

    // The mouse isn't on the next alert until it moves there (IAlertDisplay.AlertHoverChanged).
    private void ForgetCurrent()
    {
        StopHideTimer();
        _current = null;
        _hovered = false;
    }

    private void OnAlertHoverChanged(object? sender, bool hovered)
    {
        if (_disposed || _current is null || hovered == _hovered)
        {
            return;
        }

        _hovered = hovered;
        if (_actionRunning)
        {
            // There's no countdown to pause: the queue moves on when the action finishes.
            return;
        }

        if (hovered)
        {
            // Never below zero, if its time ran out in this very moment.
            var left = _hideAt - _time.GetUtcNow();
            _timeLeft = left > TimeSpan.Zero ? left : TimeSpan.Zero;
            StopHideTimer();
            return;
        }

        // Something more important may have arrived meanwhile, and had to wait for the mouse.
        if (!TryShowNextWaiting())
        {
            StartHideTimer(_current, _timeLeft);
        }
    }

    private void OnPanelClosed(object? sender, EventArgs e)
    {
        // While a button's action runs, its alert stays the current one; the queue moves on afterwards.
        if (_disposed || _actionRunning)
        {
            return;
        }

        // The panel took the place of the alert that was showing, so that one is over. Otherwise the next
        // alert would wait for its time to run out, with nothing on screen.
        ForgetCurrent();
        if (_waiting.Count == 0)
        {
            return;
        }

        // Newest first, so MaxBy picks the newest of equally important alerts.
        var now = _time.GetUtcNow();
        var best = Enumerable.Reverse(_waiting)
            .Where(pending => NeverGoesStale(pending.Alert) || now - pending.ReceivedAt <= HeldAlertMaxAge)
            .MaxBy(pending => pending.Alert.Priority);

        Logger.Debug("A panel closed with {Count} alerts held; showing at most one", _waiting.Count);
        _waiting.Clear();
        if (best is not null && !TryShow(best))
        {
            _waiting.Add(best);
        }
    }

    // A button runs on the UI thread (CoveAction's contract). async void because it's an event
    // handler, so everything in it is caught and logged (CLAUDE.md 10.2).
    private async void OnActionClicked(object? sender, CoveAction action)
    {
        try
        {
            var pending = _current;
            if (_disposed || _actionRunning || pending is null
                || !pending.Alert.Actions.Any(a => ReferenceEquals(a, action)))
            {
                return;
            }

            // The alert stays up while its action runs; a second click does nothing.
            _actionRunning = true;
            StopHideTimer();
            try
            {
                await action.InvokeAsync();
            }
            catch (Exception ex)
            {
                // Exception messages can contain file paths, which only go in Debug logs (CLAUDE.md 10.3).
                Logger.Error(
                    "The {Label} button on alert {EventType} threw {Error}",
                    action.Label,
                    pending.Alert.Type,
                    ex.GetType().Name);
                Logger.Debug(ex, "Alert button {Label} failed", action.Label);
            }
            finally
            {
                _actionRunning = false;
            }

            if (!_disposed && ReferenceEquals(pending, _current))
            {
                ShowNext();
            }
        }
        catch (Exception ex)
        {
            Logger.Error("Moving on after an alert button failed ({Error})", ex.GetType().Name);
            Logger.Debug(ex, "Alert queue failure after a button click");
        }
    }

    // The alerts people most need to notice stay up longer. Muting the mic isn't one of them: the user
    // just did that.
    private static TimeSpan ShowTimeFor(CoveEvent alert) =>
        alert.Priority is AlertPriority.MicInUse or AlertPriority.TimerFinished or AlertPriority.JobFailed
            ? UrgentShowTime
            : ShowTime;

    // Worth showing however long the panel was open (Lead, 2026-11-27). "Mic in use" isn't: if the
    // mic is still live, the mic module raises it again.
    private static bool NeverGoesStale(CoveEvent alert) =>
        alert.Priority is AlertPriority.JobFailed or AlertPriority.TimerFinished;

    /// <summary>
    /// One alert, made of one event or several merged ones. A class, not a record: two alerts that say
    /// the same are still two alerts.
    /// </summary>
    /// <param name="events">What it's made of, oldest first.</param>
    /// <param name="receivedAt">When the first event arrived.</param>
    private sealed class Pending(IReadOnlyList<CoveEvent> events, DateTimeOffset receivedAt)
    {
        public CoveEvent Alert { get; } = AlertMerging.Merge(events);

        public DateTimeOffset ReceivedAt => receivedAt;

        public bool Accepts(CoveEvent next, DateTimeOffset now) =>
            now - receivedAt <= MergeWindow && AlertMerging.CanMerge(events[^1], next);

        public Pending With(CoveEvent next) => new([.. events, next], receivedAt);
    }
}
