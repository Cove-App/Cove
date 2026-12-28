using Cove.Core.Contracts;
using Cove.Core.Events;
using Cove.UI.Menu;
using Serilog;

namespace Cove.UI.Pill;

/// <summary>
/// Decides what the pill shows (Hidden, Alert, Progress, Menu or Panel) and where keyboard focus goes.
/// Modules open panels through <see cref="IPanelHost"/>; the <see cref="AlertQueue"/> shows alerts
/// through <see cref="IAlertDisplay"/>.
/// </summary>
/// <remarks>
/// <para>
/// Focus belongs to each state (<see cref="PillStateExtensions.TakesFocus"/>). Entering a state that
/// takes it remembers the window that had it, so Esc or <see cref="ClosePanel"/> can give it back
/// (the cursor returns to the same spot in Word). Moving between two such states keeps that window.
/// Focus only goes back if the pill still has it: a user who moved to another app stays there.
/// </para>
/// <para>
/// A click on another window closes the Menu or panel without moving focus: the user just chose where it
/// goes. A panel that waits for input (<see cref="IPanel.ClosesOnOutsideClick"/> false) stays open
/// instead. Clicking back into it makes the app the user came from the one that gets focus back.
/// </para>
/// <para>
/// "/" turns the Menu into the command bar, and Esc turns it back (Lead, 2026-12-28). It's still the Menu:
/// it closes in the same ways, and when a command has worked.
/// </para>
/// <para>
/// Progress stays until the work ends, and gives way to everything else: an alert, the Menu or a panel
/// shows in its place, and progress comes back afterwards.
/// </para>
/// <para>
/// Panels are module code, so anything they throw is logged and the panel is closed; Cove keeps
/// running (CLAUDE.md 10.3). Use this class on the UI thread only, like the window it drives.
/// </para>
/// </remarks>
public sealed class PillController : IPanelHost, IAlertDisplay, IProgressDisplay
{
    private readonly IPillView _view;
    private readonly Func<IPanel, bool> _isOn;
    private readonly Func<CommandBarViewModel>? _createCommandBar;
    private readonly ILogger? _logger;
    private readonly Dictionary<string, IPanel> _panels = new(StringComparer.Ordinal);

    private IPanel? _openPanel;

    // Set while the Menu is showing it in place of its tiles.
    private CommandBarViewModel? _commandBar;

    // What panels open with if they're chosen in the Menu, by panel id.
    private IReadOnlyDictionary<string, object?>? _menuParameters;

    // Work that's still running; it may be behind an alert or a panel.
    private PillProgress? _progress;

    // Where focus goes when the pill leaves a state that takes it; 0 while it's in one that doesn't.
    private nint _focusToReturn;

    /// <param name="view">The pill's window.</param>
    /// <param name="panels">
    /// Every panel modules offer, also while a module is off. A duplicate id or menu letter is logged and skipped.
    /// </param>
    /// <param name="isOn">
    /// Whether a panel's module is on. Asked each time the Menu or a panel opens, so it follows the
    /// switches in Settings. Left out, every panel is on.
    /// </param>
    /// <param name="createCommandBar">Makes the command bar, each time "/" is chosen. Left out, "/" does nothing.</param>
    /// <param name="logger">Where panel failures are logged. Leave it out to use Cove's log; tests pass their own.</param>
    public PillController(
        IPillView view,
        IEnumerable<IPanel> panels,
        Func<IPanel, bool>? isOn = null,
        Func<CommandBarViewModel>? createCommandBar = null,
        ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(panels);
        _view = view;
        _isOn = isOn ?? (_ => true);
        _createCommandBar = createCommandBar;
        _logger = logger;
        Register(panels);

        // Esc only reaches the pill when the panel didn't use it to step back.
        _view.EscapePressed += (_, _) => OnEscapePressed();
        _view.CloseRequested += (_, _) => Close(returnFocus: true);
        _view.ClickedOutside += (_, _) => OnClickedOutside();
        _view.ClickedWhileUnfocused += (_, _) => OnClickedWhileUnfocused();
        _view.MenuPanelChosen += (_, panelId) => ChooseFromMenu(panelId);
        _view.AlertActionClicked += OnAlertActionClicked;
        _view.AlertHoverChanged += OnAlertHoverChanged;
    }

    /// <summary>Raised after a panel or the Menu closes, so alerts held while it was open can show (C-07).</summary>
    public event EventHandler? PanelClosed;

    /// <inheritdoc />
    public event EventHandler<CoveAction>? ActionClicked;

    /// <inheritdoc />
    public event EventHandler<bool>? AlertHoverChanged;

    /// <summary>Raised when the user picks Settings in the Menu, after the Menu has closed.</summary>
    public event EventHandler? SettingsRequested;

    /// <summary>What the pill is showing now.</summary>
    public PillState State { get; private set; } = PillState.Hidden;

    // Looked up each time rather than stored, so a controller created before logging starts still logs.
    private ILogger Logger => _logger ?? Log.Logger;

    /// <inheritdoc />
    public void OpenPanel(string panelId, object? parameter = null)
    {
        if (!_panels.TryGetValue(panelId, out var panel))
        {
            Logger.Warning("No panel has the id {PanelId}, so nothing opened", panelId);
            return;
        }

        if (!_isOn(panel))
        {
            Logger.Information("Panel {PanelId}'s module is off, so nothing opened", panelId);
            return;
        }

        // Swapping panels: focus still goes back to the original app when the last one closes.
        RememberFocusedWindow();
        LeaveOpenPanel();

        if (!TryShow(panel))
        {
            if (State.TakesFocus())
            {
                // The Menu or the panel before it is still on screen, with nothing behind it.
                EndPanel(returnFocus: true);
            }

            _focusToReturn = 0;
            return;
        }

        _openPanel = panel;
        State = PillState.Panel;

        try
        {
            panel.OnOpened(parameter);
        }
        catch (Exception ex)
        {
            LogPanelFailure(panel, nameof(IPanel.OnOpened), ex);
            ClosePanel();
        }
    }

    /// <inheritdoc />
    /// <remarks>Leaves the Menu alone: a module closing its panel late mustn't close what the user opened since.</remarks>
    public void ClosePanel()
    {
        if (_openPanel is not null)
        {
            Close(returnFocus: true);
        }
    }

    /// <summary>Opens the Cove key Menu, in place of whatever is showing. An open panel closes.</summary>
    /// <param name="panelParameters">
    /// What panels open with if the user chooses them, by panel id. Read these before calling: once the
    /// Menu has focus, the app the user was in is no longer in front.
    /// </param>
    public void OpenMenu(IReadOnlyDictionary<string, object?>? panelParameters = null)
    {
        RememberFocusedWindow();
        LeaveOpenPanel();
        _menuParameters = panelParameters;
        State = PillState.Menu;
        _view.ShowMenu(MenuTiles.For(_panels.Values, _isOn));
    }

    /// <summary>Closes the Menu and gives focus back. Does nothing if it isn't open.</summary>
    public void CloseMenu()
    {
        if (State == PillState.Menu)
        {
            Close(returnFocus: true);
        }
    }

    /// <summary>
    /// Opens a panel as its tile in the Menu does, with what <see cref="OpenMenu"/> was given for it; also
    /// from the command bar. Does nothing if the Menu isn't open.
    /// </summary>
    public void ChooseFromMenu(string panelId)
    {
        if (State != PillState.Menu)
        {
            return;
        }

        if (panelId == MenuTiles.SettingsId)
        {
            // The Settings window takes focus, so it isn't given back.
            Close(returnFocus: false);
            SettingsRequested?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (panelId == MenuTiles.CommandBarId)
        {
            OpenCommandBar();
            return;
        }

        OpenPanel(panelId, _menuParameters?.GetValueOrDefault(panelId));
    }

    /// <summary>Shows an alert without taking focus, in place of any alert already showing.</summary>
    /// <returns>
    /// False while a panel or the Menu is open: the alert isn't shown, and the alert queue holds it
    /// until <see cref="PanelClosed"/>.
    /// </returns>
    public bool ShowAlert(CoveEvent alert)
    {
        ArgumentNullException.ThrowIfNull(alert);
        if (State.TakesFocus())
        {
            return false;
        }

        State = PillState.Alert;
        _view.ShowAlert(alert);
        return true;
    }

    /// <summary>Ends the alert, if one is showing: the pill goes back to progress, or hides.</summary>
    public void HideAlert()
    {
        if (State == PillState.Alert)
        {
            ShowProgressOrHide();
        }
    }

    /// <inheritdoc />
    public void ShowProgress(PillProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        _progress = progress;
        if (State is PillState.Hidden or PillState.Progress)
        {
            ShowProgressOrHide();
        }
    }

    /// <inheritdoc />
    public void HideProgress()
    {
        _progress = null;
        if (State == PillState.Progress)
        {
            ShowProgressOrHide();
        }
    }

    // IPanel's contract: a duplicate id or menu letter would make OpenPanel or the Menu ambiguous,
    // so the second panel is skipped.
    private void Register(IEnumerable<IPanel> panels)
    {
        var lettersInUse = new HashSet<char>();
        foreach (var panel in panels)
        {
            if (_panels.ContainsKey(panel.Id))
            {
                Logger.Error("Two panels have the id {PanelId}; only the first is used", panel.Id);
                continue;
            }

            // The Menu treats 'd' and 'D' as the same key.
            if (!lettersInUse.Add(char.ToUpperInvariant(panel.MenuLetter)))
            {
                Logger.Error(
                    "Panel {PanelId} uses menu letter {Letter}, which another panel already has; it was skipped",
                    panel.Id,
                    panel.MenuLetter);
                continue;
            }

            _panels.Add(panel.Id, panel);
        }
    }

    private bool TryShow(IPanel panel)
    {
        object? view;
        try
        {
            view = panel.CreateView();
        }
        catch (Exception ex)
        {
            LogPanelFailure(panel, nameof(IPanel.CreateView), ex);
            return false;
        }

        if (view is not null && _view.ShowPanel(panel.Title, view))
        {
            return true;
        }

        // IPanel's contract: CreateView must return a WPF element built from the UI kit.
        Logger.Error(
            "Panel {PanelId} returned {ViewType}, which the pill can't show",
            panel.Id,
            view?.GetType().Name ?? "null");
        return false;
    }

    // Passed on to the alert queue, which runs the action. A click that lands as the alert is
    // replaced by a panel is ignored.
    private void OnAlertActionClicked(object? sender, CoveAction action)
    {
        if (State == PillState.Alert)
        {
            ActionClicked?.Invoke(this, action);
        }
    }

    // Passed on to the alert queue, which pauses the alert's countdown.
    private void OnAlertHoverChanged(object? sender, bool hovered)
    {
        if (State == PillState.Alert)
        {
            AlertHoverChanged?.Invoke(this, hovered);
        }
    }

    // One level at a time: from the command bar back to the Menu's tiles, and from there it closes.
    private void OnEscapePressed()
    {
        if (_commandBar is null)
        {
            Close(returnFocus: true);
        }
        else
        {
            OpenMenu(_menuParameters);
        }
    }

    private void OpenCommandBar()
    {
        if (_createCommandBar is null)
        {
            return;
        }

        _commandBar = _createCommandBar();
        _commandBar.Succeeded += OnCommandSucceeded;
        _view.ShowCommandBar(_commandBar);
    }

    // The command may have opened a panel, or the user may have moved on while it ran. Then the bar is
    // already gone, and what's open now stays.
    private void OnCommandSucceeded(object? sender, EventArgs e)
    {
        if (_commandBar is not null && ReferenceEquals(sender, _commandBar))
        {
            Close(returnFocus: true);
        }
    }

    private void OnClickedOutside()
    {
        if (State == PillState.Menu || (_openPanel is { } panel && ShouldCloseOnOutsideClick(panel)))
        {
            // The user just chose where focus goes.
            Close(returnFocus: false);
        }

        // Otherwise the panel stays on screen without focus, e.g. while files are dragged in from
        // Explorer.
    }

    // An alert never takes focus, so a click on one has nothing to remember.
    private void OnClickedWhileUnfocused()
    {
        if (State.TakesFocus())
        {
            RememberFocusedWindow();
        }
    }

    // Call this before the pill takes focus; afterwards the pill itself is in front (CLAUDE.md 11.1).
    // If it already has focus, the window remembered earlier is still the right one.
    private void RememberFocusedWindow()
    {
        if (!_view.HasFocus)
        {
            _focusToReturn = _view.GetForegroundWindow();
        }
    }

    private bool ShouldCloseOnOutsideClick(IPanel panel)
    {
        try
        {
            return panel.ClosesOnOutsideClick;
        }
        catch (Exception ex)
        {
            // Closing is the safe choice: a broken panel shouldn't stay on screen.
            LogPanelFailure(panel, nameof(IPanel.ClosesOnOutsideClick), ex);
            return true;
        }
    }

    // Closes the open panel or the Menu, whichever it is.
    private void Close(bool returnFocus)
    {
        if (_openPanel is null && State != PillState.Menu)
        {
            return;
        }

        LeaveOpenPanel();
        EndPanel(returnFocus);
    }

    // Tells the open panel, if there is one, that it's over, and lets the command bar go. The pill's state
    // is up to the caller.
    private void LeaveOpenPanel()
    {
        _commandBar = null;
        if (_openPanel is { } panel)
        {
            _openPanel = null;
            NotifyClosed(panel);
        }
    }

    // What the pill falls back to when nothing else needs it.
    private void ShowProgressOrHide()
    {
        if (_progress is { } progress)
        {
            State = PillState.Progress;
            _view.ShowProgress(progress);
        }
        else
        {
            State = PillState.Hidden;
            _view.Hide();
        }
    }

    // Leaves the Menu, or the panel state once no panel is open, and gives focus back if the pill still
    // has it. If the user moved to another app meanwhile, focus stays there.
    private void EndPanel(bool returnFocus)
    {
        var hadFocus = _view.HasFocus;
        ShowProgressOrHide();
        if (hadFocus && returnFocus)
        {
            _view.ReturnFocus(_focusToReturn);
        }

        _focusToReturn = 0;
        PanelClosed?.Invoke(this, EventArgs.Empty);
    }

    private void NotifyClosed(IPanel panel)
    {
        try
        {
            panel.OnClosed();
        }
        catch (Exception ex)
        {
            LogPanelFailure(panel, nameof(IPanel.OnClosed), ex);
        }
    }

    private void LogPanelFailure(IPanel panel, string step, Exception ex)
    {
        // Exception messages can contain file paths, which only go in Debug logs (CLAUDE.md 10.3).
        Logger.Error("Panel {PanelId} threw {Error} in {Step}", panel.Id, ex.GetType().Name, step);
        Logger.Debug(ex, "Panel {PanelId} failed in {Step}", panel.Id, step);
    }
}
