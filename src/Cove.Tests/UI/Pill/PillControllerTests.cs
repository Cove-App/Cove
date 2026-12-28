using System.Collections.Concurrent;
using Cove.Core.Commands;
using Cove.Core.Contracts;
using Cove.Tests.Files.Jobs;
using Cove.UI.Menu;
using Cove.UI.Pill;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Cove.Tests.UI.Pill;

public sealed class PillControllerTests : IDisposable
{
    // Stand-in window handles: the app the user was typing in, the pill once it has focus, and
    // other apps the user moves to while a panel is open.
    private const nint WordWindow = 1001;
    private const nint PillHandle = 2002;
    private const nint ExplorerWindow = 3003;
    private const nint ChromeWindow = 4004;

    private readonly FakePillView _view = new();
    private readonly CapturingSink _logSink = new();
    private readonly Logger _logger;
    private Action _onCommand = () => { };

    public PillControllerTests()
    {
        _logger = new LoggerConfiguration().MinimumLevel.Debug().WriteTo.Sink(_logSink).CreateLogger();
    }

    public void Dispose() => _logger.Dispose();

    [Fact]
    public void Starts_Hidden()
    {
        var pill = NewController(new FakePanel("files"));

        Assert.Equal(PillState.Hidden, pill.State);
        Assert.Empty(_view.Calls);
    }

    [Fact]
    public void OpenPanel_RemembersFocusFirst_ThenShowsTheView_AndPassesTheParameter()
    {
        var files = new FakePanel("files");
        var pill = NewController(files);
        var parameter = new[] { @"C:\photo.heic" };

        pill.OpenPanel("files", parameter);

        Assert.Equal(PillState.Panel, pill.State);
        Assert.Equal(new[] { "foreground", "panel files title" }, _view.Calls);
        Assert.Same(files.View, _view.ShownView);
        Assert.Same(parameter, files.OpenedWith);
    }

    [Fact]
    public void ClosePanel_HidesAndGivesFocusBackToTheWindowThatHadIt()
    {
        var files = new FakePanel("files");
        var pill = NewController(files);
        pill.OpenPanel("files");
        _view.Calls.Clear();

        pill.ClosePanel();

        Assert.Equal(PillState.Hidden, pill.State);
        Assert.Equal(new[] { "hide", $"focus {WordWindow}" }, _view.Calls);
        Assert.Equal(new[] { "create", "opened", "closed" }, files.Calls);
    }

    [Fact]
    public void Escape_ClosesThePanel_AndGivesFocusBack()
    {
        var pill = NewController(new FakePanel("files"));
        pill.OpenPanel("files");
        _view.Calls.Clear();

        _view.PressEscape();

        Assert.Equal(PillState.Hidden, pill.State);
        Assert.Equal(new[] { "hide", $"focus {WordWindow}" }, _view.Calls);
    }

    [Fact]
    public void CloseButton_ClosesThePanel_AndGivesFocusBack()
    {
        var files = new FakePanel("files");
        var pill = NewController(files);
        pill.OpenPanel("files");
        _view.Calls.Clear();

        _view.ClickClose();

        Assert.Equal(PillState.Hidden, pill.State);
        Assert.Equal(new[] { "hide", $"focus {WordWindow}" }, _view.Calls);
        Assert.Contains("closed", files.Calls);
    }

    [Fact]
    public void ClickOutside_ClosesThePanel_WithoutMovingFocus()
    {
        var files = new FakePanel("files");
        var pill = NewController(files);
        pill.OpenPanel("files");
        _view.Calls.Clear();

        _view.ClickOutside();

        Assert.Equal(PillState.Hidden, pill.State);
        Assert.Equal(new[] { "hide" }, _view.Calls);
        Assert.Contains("closed", files.Calls);
    }

    [Fact]
    public void PanelThatWaitsForInput_StaysOpenOnAClickOutside()
    {
        var dropZone = new FakePanel("files") { ClosesOnOutsideClick = false };
        var pill = NewController(dropZone);
        pill.OpenPanel("files");
        _view.Calls.Clear();

        _view.ClickOutside(ExplorerWindow);

        Assert.Equal(PillState.Panel, pill.State);
        Assert.DoesNotContain("hide", _view.Calls);
        Assert.DoesNotContain("closed", dropZone.Calls);
    }

    [Fact]
    public void PanelThatWaitsForInput_ClosedFromAnotherApp_LeavesFocusThere()
    {
        // E.g. its shortcut pressed again while typing in Explorer.
        var pill = NewController(new FakePanel("files") { ClosesOnOutsideClick = false });
        pill.OpenPanel("files");
        _view.ClickOutside(ExplorerWindow);
        _view.Calls.Clear();

        pill.ClosePanel();

        Assert.Equal(PillState.Hidden, pill.State);
        Assert.Equal(new[] { "hide" }, _view.Calls);
    }

    [Fact]
    public void PanelThatWaitsForInput_ClickedAgain_GivesFocusToTheLastAppUsed()
    {
        // The pill only hears about the first switch, so it has to look again when it's clicked.
        var pill = NewController(new FakePanel("files") { ClosesOnOutsideClick = false });
        pill.OpenPanel("files");
        _view.ClickOutside(ExplorerWindow);
        _view.SwitchBetweenOtherApps(ChromeWindow);

        _view.ClickPill();
        _view.ClickClose();

        Assert.Equal(PillState.Hidden, pill.State);
        Assert.Equal($"focus {ChromeWindow}", _view.Calls[^1]);
    }

    [Fact]
    public void OpeningASecondPanel_FromAnotherApp_GivesFocusBackToThatApp()
    {
        var pill = NewController(
            new FakePanel("files", 'D') { ClosesOnOutsideClick = false }, new FakePanel("timer", 'T'));
        pill.OpenPanel("files");
        _view.ClickOutside(ExplorerWindow);

        pill.OpenPanel("timer");
        pill.ClosePanel();

        Assert.Equal($"focus {ExplorerWindow}", _view.Calls[^1]);
    }

    [Fact]
    public void PanelThatThrowsInClosesOnOutsideClick_IsClosed()
    {
        var pill = NewController(new FakePanel("files") { FailIn = nameof(IPanel.ClosesOnOutsideClick) });
        pill.OpenPanel("files");

        _view.ClickOutside();

        Assert.Equal(PillState.Hidden, pill.State);
        Assert.Contains(_logSink.Events, e => e.Level == LogEventLevel.Error);
    }

    [Fact]
    public void ClickOutside_AfterThePanelClosed_IsIgnored()
    {
        // Giving focus back makes the pill lose focus, which the window reports as a click outside.
        var pill = NewController(new FakePanel("files"));
        pill.OpenPanel("files");
        pill.ClosePanel();
        _view.Calls.Clear();

        _view.ClickOutside();

        Assert.Empty(_view.Calls);
    }

    [Fact]
    public void OpeningASecondPanel_SwapsThem_AndFocusStillGoesBackToTheOriginalApp()
    {
        var files = new FakePanel("files", 'D');
        var timer = new FakePanel("timer", 'T');
        var pill = NewController(files, timer);
        pill.OpenPanel("files");

        pill.OpenPanel("timer");
        pill.ClosePanel();

        Assert.Equal(new[] { "create", "opened", "closed" }, files.Calls);
        Assert.Equal(new[] { "create", "opened", "closed" }, timer.Calls);
        Assert.Single(_view.Calls, call => call == "foreground");
        Assert.Equal($"focus {WordWindow}", _view.Calls[^1]);
    }

    [Fact]
    public void SwappingPanels_DoesNotRaisePanelClosed_ButClosingDoes()
    {
        var pill = NewController(new FakePanel("files", 'D'), new FakePanel("timer", 'T'));
        var closedCount = 0;
        pill.PanelClosed += (_, _) => closedCount++;

        pill.OpenPanel("files");
        pill.OpenPanel("timer");
        Assert.Equal(0, closedCount);

        _view.ClickOutside();
        Assert.Equal(1, closedCount);
    }

    [Fact]
    public void ClosePanel_WithNothingOpen_DoesNothing()
    {
        var pill = NewController(new FakePanel("files"));
        var closedCount = 0;
        pill.PanelClosed += (_, _) => closedCount++;

        pill.ClosePanel();

        Assert.Empty(_view.Calls);
        Assert.Equal(0, closedCount);
    }

    [Fact]
    public void OpenPanel_WithUnknownId_DoesNothing_AndLogsAWarning()
    {
        var pill = NewController(new FakePanel("files"));

        pill.OpenPanel("shelf");

        Assert.Equal(PillState.Hidden, pill.State);
        Assert.Empty(_view.Calls);
        Assert.Contains(_logSink.Events, e => e.Level == LogEventLevel.Warning);
    }

    [Fact]
    public void DuplicateId_KeepsTheFirstPanel()
    {
        var first = new FakePanel("files", 'D');
        var second = new FakePanel("files", 'F');
        var pill = NewController(first, second);

        pill.OpenPanel("files");

        Assert.Same(first.View, _view.ShownView);
        Assert.Empty(second.Calls);
        Assert.Contains(_logSink.Events, e => e.Level == LogEventLevel.Error);
    }

    [Fact]
    public void DuplicateMenuLetter_SkipsTheSecondPanel_IgnoringCase()
    {
        var pill = NewController(new FakePanel("files", 'D'), new FakePanel("downloads", 'd'));

        pill.OpenPanel("downloads");

        Assert.Equal(PillState.Hidden, pill.State);
        Assert.Contains(_logSink.Events, e => e.Level == LogEventLevel.Error);
    }

    [Fact]
    public void PanelThatThrowsInCreateView_IsNotOpened_AndCoveCarriesOn()
    {
        var pill = NewController(new FakePanel("files") { FailIn = nameof(IPanel.CreateView) });

        pill.OpenPanel("files");

        Assert.Equal(PillState.Hidden, pill.State);
        Assert.DoesNotContain(_view.Calls, call => call.StartsWith("panel", StringComparison.Ordinal));
        Assert.Contains(_logSink.Events, e => e.Level == LogEventLevel.Error);
    }

    [Fact]
    public void ViewTheWindowCannotShow_IsNotOpened()
    {
        _view.AcceptsViews = false;
        var files = new FakePanel("files");
        var pill = NewController(files);

        pill.OpenPanel("files");

        Assert.Equal(PillState.Hidden, pill.State);
        Assert.DoesNotContain("opened", files.Calls);
        Assert.DoesNotContain(_view.Calls, call => call.StartsWith("focus", StringComparison.Ordinal));
        Assert.Contains(_logSink.Events, e => e.Level == LogEventLevel.Error);
    }

    [Fact]
    public void PanelThatThrowsInOnOpened_IsClosed_AndFocusGoesBack()
    {
        var pill = NewController(new FakePanel("files") { FailIn = nameof(IPanel.OnOpened) });

        pill.OpenPanel("files");

        Assert.Equal(PillState.Hidden, pill.State);
        Assert.Equal($"focus {WordWindow}", _view.Calls[^1]);
        Assert.Contains(_logSink.Events, e => e.Level == LogEventLevel.Error);
    }

    [Fact]
    public void PanelThatThrowsInOnClosed_StillCloses()
    {
        var pill = NewController(new FakePanel("files") { FailIn = nameof(IPanel.OnClosed) });
        pill.OpenPanel("files");

        pill.ClosePanel();

        Assert.Equal(PillState.Hidden, pill.State);
        Assert.Equal($"focus {WordWindow}", _view.Calls[^1]);
        Assert.Contains(_logSink.Events, e => e.Level == LogEventLevel.Error);
    }

    [Fact]
    public void FailedSwap_HidesThePill_AndGivesFocusBack()
    {
        var pill = NewController(
            new FakePanel("files", 'D'),
            new FakePanel("timer", 'T') { FailIn = nameof(IPanel.CreateView) });
        pill.OpenPanel("files");

        pill.OpenPanel("timer");

        Assert.Equal(PillState.Hidden, pill.State);
        Assert.Equal(new[] { "hide", $"focus {WordWindow}" }, _view.Calls.TakeLast(2));
    }

    [Fact]
    public void OpenMenu_RemembersFocusFirst_ThenShowsATileForEachPanel()
    {
        var pill = NewController(new FakePanel("files", 'D'), new FakePanel("kit", 'K'));

        pill.OpenMenu();

        Assert.Equal(PillState.Menu, pill.State);
        Assert.Equal(new[] { "foreground", "menu files settings commands kit" }, _view.Calls);
    }

    [Fact]
    public void ChoosingATile_OpensItsPanel_WithWhatWasReadBeforeTheMenuOpened()
    {
        var files = new FakePanel("files", 'D');
        var media = new FakePanel("media", 'M');
        var pill = NewController(files, media);
        var selected = new[] { @"C:\photo.heic" };

        pill.OpenMenu(new Dictionary<string, object?> { ["files"] = selected });
        _view.ChooseTile("files");

        Assert.Equal(PillState.Panel, pill.State);
        Assert.Same(selected, files.OpenedWith);

        pill.OpenMenu(new Dictionary<string, object?> { ["files"] = selected });
        _view.ChooseTile("media");

        Assert.Equal(new[] { "create", "opened" }, media.Calls);
        Assert.Null(media.OpenedWith);
    }

    [Fact]
    public void ClosingAPanelOpenedFromTheMenu_GivesFocusBackToTheOriginalApp()
    {
        var pill = NewController(new FakePanel("files", 'D'));
        var closed = 0;
        pill.PanelClosed += (_, _) => closed++;
        pill.OpenMenu();
        _view.ChooseTile("files");
        Assert.Equal(0, closed); // held alerts wait for the panel too
        _view.Calls.Clear();

        _view.PressEscape();

        Assert.Equal(PillState.Hidden, pill.State);
        Assert.Equal(new[] { "hide", $"focus {WordWindow}" }, _view.Calls);
        Assert.Equal(1, closed);
    }

    [Theory]
    [InlineData(true)] // Esc
    [InlineData(false)] // Ctrl+Alt+Space again
    public void ClosingTheMenu_GivesFocusBack_AndLetsHeldAlertsShow(bool withEscape)
    {
        var pill = NewController(new FakePanel("files", 'D'));
        var closed = 0;
        pill.PanelClosed += (_, _) => closed++;
        pill.OpenMenu();
        _view.Calls.Clear();

        if (withEscape)
        {
            _view.PressEscape();
        }
        else
        {
            pill.CloseMenu();
        }

        Assert.Equal(PillState.Hidden, pill.State);
        Assert.Equal(new[] { "hide", $"focus {WordWindow}" }, _view.Calls);
        Assert.Equal(1, closed);
    }

    [Fact]
    public void ClickOutside_ClosesTheMenu_WithoutMovingFocus()
    {
        var pill = NewController(new FakePanel("files", 'D'));
        pill.OpenMenu();
        _view.Calls.Clear();

        _view.ClickOutside();

        Assert.Equal(PillState.Hidden, pill.State);
        Assert.Equal(new[] { "hide" }, _view.Calls);
    }

    [Fact]
    public void OpenMenu_OverAPanel_ClosesThePanel_AndFocusStillGoesBackToTheOriginalApp()
    {
        var files = new FakePanel("files", 'D');
        var pill = NewController(files);
        pill.OpenPanel("files");

        pill.OpenMenu();

        Assert.Equal(PillState.Menu, pill.State);
        Assert.Equal(new[] { "create", "opened", "closed" }, files.Calls);
        _view.Calls.Clear();

        pill.CloseMenu();

        Assert.Equal(new[] { "hide", $"focus {WordWindow}" }, _view.Calls);
    }

    [Fact]
    public void ClosePanel_FromAModule_LeavesTheMenuOpen()
    {
        var pill = NewController(new FakePanel("files", 'D'));
        pill.OpenMenu();

        pill.ClosePanel();

        Assert.Equal(PillState.Menu, pill.State);
    }

    [Fact]
    public void ChooseFromMenu_AndCloseMenu_DoNothingWhenTheMenuIsNotOpen()
    {
        var files = new FakePanel("files", 'D');
        var pill = NewController(files);

        pill.ChooseFromMenu("files");
        pill.CloseMenu();

        Assert.Equal(PillState.Hidden, pill.State);
        Assert.Empty(files.Calls);
        Assert.Empty(_view.Calls);

        pill.OpenPanel("files");
        pill.CloseMenu();

        Assert.Equal(PillState.Panel, pill.State);
    }

    [Fact]
    public void ATileWhosePanelFails_ClosesTheMenu_AndFocusGoesBack()
    {
        var pill = NewController(new FakePanel("files", 'D') { FailIn = nameof(IPanel.CreateView) });
        pill.OpenMenu();
        _view.Calls.Clear();

        _view.ChooseTile("files");

        Assert.Equal(PillState.Hidden, pill.State);
        Assert.Equal(new[] { "hide", $"focus {WordWindow}" }, _view.Calls);
    }

    [Fact]
    public void APanelWhoseModuleIsOff_DoesNotOpen_AndHasNoTile_UntilItIsBackOn()
    {
        var on = false;
        var files = new FakePanel("files", 'D');
        var pill = new PillController(_view, [files, new FakePanel("kit", 'K')], panel => panel.Id != "files" || on, logger: _logger);

        pill.OpenPanel("files");

        Assert.Equal(PillState.Hidden, pill.State);
        Assert.Empty(_view.Calls); // the app the user is in keeps focus
        Assert.Empty(files.Calls);

        pill.OpenMenu();
        Assert.Equal("menu settings commands kit", _view.Calls[^1]);
        pill.ChooseFromMenu("files"); // its shortcut, pressed in the Menu
        Assert.Equal(PillState.Menu, pill.State);
        pill.CloseMenu();

        on = true;
        pill.OpenMenu();

        Assert.Equal("menu files settings commands kit", _view.Calls[^1]);
    }

    [Fact]
    public void ShowAlert_WhileTheMenuIsOpen_IsTurnedDown()
    {
        var pill = NewController(new FakePanel("files", 'D'));
        pill.OpenMenu();

        Assert.False(pill.ShowAlert(Alert("Song")));

        Assert.Equal(PillState.Menu, pill.State);
    }

    [Fact]
    public void TheMenuOpenedDuringProgress_ShowsInItsPlace_ThenProgressComesBack()
    {
        var pill = NewController(new FakePanel("files", 'D'));
        pill.ShowProgress(new PillProgress(() => { }) { Label = "Converting" });
        pill.OpenMenu();
        _view.Calls.Clear();

        _view.PressEscape();

        Assert.Equal(PillState.Progress, pill.State);
        Assert.Equal(new[] { "progress Converting", $"focus {WordWindow}" }, _view.Calls);
    }

    [Fact]
    public void ShowAlert_ThenHideAlert()
    {
        var pill = NewController();

        Assert.True(pill.ShowAlert(Alert("IMG_2041.heic downloaded")));
        Assert.Equal(PillState.Alert, pill.State);

        pill.HideAlert();
        Assert.Equal(PillState.Hidden, pill.State);
        Assert.Equal(new[] { "alert IMG_2041.heic downloaded", "hide" }, _view.Calls);
    }

    [Fact]
    public void ShowAlert_WhileAPanelIsOpen_IsTurnedDown()
    {
        var pill = NewController(new FakePanel("files"));
        pill.OpenPanel("files");

        Assert.False(pill.ShowAlert(Alert("Saved Essay.pdf")));
        Assert.Equal(PillState.Panel, pill.State);
        Assert.DoesNotContain(_view.Calls, call => call.StartsWith("alert", StringComparison.Ordinal));
    }

    [Fact]
    public void OpeningAPanelOverAnAlert_ReplacesIt_AndRemembersTheAppUnderneath()
    {
        var pill = NewController(new FakePanel("files"));
        pill.ShowAlert(Alert("IMG_2041.heic downloaded"));

        pill.OpenPanel("files");
        pill.ClosePanel();

        Assert.Equal(PillState.Hidden, pill.State);
        Assert.Equal($"focus {WordWindow}", _view.Calls[^1]);
    }

    [Fact]
    public void ClickOnAnAlert_DoesNotLookForAWindowToReturnTo()
    {
        var pill = NewController();
        pill.ShowAlert(Alert("IMG_2041.heic downloaded"));
        _view.Calls.Clear();

        _view.ClickPill();

        Assert.Empty(_view.Calls);
    }

    [Fact]
    public void ClickOutside_WhileAnAlertShows_IsIgnored()
    {
        var pill = NewController();
        pill.ShowAlert(Alert("Low Tide · Marlow Bay"));

        _view.ClickOutside();

        Assert.Equal(PillState.Alert, pill.State);
    }

    [Fact]
    public void AlertButtonClick_IsPassedOnToTheAlertQueue()
    {
        var pill = NewController();
        var convert = new CoveAction("Convert", () => Task.CompletedTask);
        CoveAction? clicked = null;
        pill.ActionClicked += (_, action) => clicked = action;
        pill.ShowAlert(Alert("IMG_2041.heic downloaded") with { Actions = [convert] });

        _view.ClickAlertButton(convert);

        Assert.Same(convert, clicked);
    }

    [Fact]
    public void AlertButtonClick_AfterAPanelReplacedTheAlert_IsIgnored()
    {
        var pill = NewController(new FakePanel("files"));
        var convert = new CoveAction("Convert", () => Task.CompletedTask);
        var clicks = 0;
        pill.ActionClicked += (_, _) => clicks++;
        pill.ShowAlert(Alert("IMG_2041.heic downloaded") with { Actions = [convert] });
        pill.OpenPanel("files");

        _view.ClickAlertButton(convert);

        Assert.Equal(0, clicks);
    }

    [Fact]
    public void MouseOnAnAlert_IsPassedOn()
    {
        var pill = NewController();
        var hovers = new List<bool>();
        pill.AlertHoverChanged += (_, hovered) => hovers.Add(hovered);
        pill.ShowAlert(Alert("IMG_2041.heic downloaded"));

        _view.MoveMouse(onAlert: true);
        _view.MoveMouse(onAlert: false);

        Assert.Equal(new[] { true, false }, hovers);
    }

    [Fact]
    public void MouseMoving_AfterAPanelReplacedTheAlert_IsNotPassedOn()
    {
        var pill = NewController(new FakePanel("files"));
        var hovers = 0;
        pill.AlertHoverChanged += (_, _) => hovers++;
        pill.ShowAlert(Alert("IMG_2041.heic downloaded"));
        pill.OpenPanel("files");

        _view.MoveMouse(onAlert: true);

        Assert.Equal(0, hovers);
    }

    [Fact]
    public void ShowProgress_ThenHideProgress_WithoutTakingFocus()
    {
        var pill = NewController();

        pill.ShowProgress(Progress("Converting 3 files"));
        Assert.Equal(PillState.Progress, pill.State);
        Assert.False(_view.HasFocus);

        pill.HideProgress();
        Assert.Equal(PillState.Hidden, pill.State);
        Assert.Equal(new[] { "progress Converting 3 files", "hide" }, _view.Calls);
    }

    [Fact]
    public void ProgressStartedInAPanel_TakesItsPlace_AndFocusGoesBack()
    {
        // Pressing Convert: the panel shrinks into the progress pill, without hiding in between.
        var pill = NewController(new FakePanel("files"));
        var closedCount = 0;
        pill.PanelClosed += (_, _) => closedCount++;
        pill.OpenPanel("files");
        _view.Calls.Clear();

        pill.ShowProgress(Progress("Converting 3 files"));
        Assert.Empty(_view.Calls);

        pill.ClosePanel();
        Assert.Equal(PillState.Progress, pill.State);
        Assert.Equal(new[] { "progress Converting 3 files", $"focus {WordWindow}" }, _view.Calls);
        Assert.Equal(1, closedCount);
    }

    [Fact]
    public void AnAlertDuringProgress_ShowsInItsPlace_ThenProgressComesBack()
    {
        var pill = NewController();
        pill.ShowProgress(Progress("Converting 3 files"));
        _view.Calls.Clear();

        Assert.True(pill.ShowAlert(Alert("IMG_2041.heic downloaded")));
        Assert.Equal(PillState.Alert, pill.State);

        pill.HideAlert();
        Assert.Equal(PillState.Progress, pill.State);
        Assert.Equal(new[] { "alert IMG_2041.heic downloaded", "progress Converting 3 files" }, _view.Calls);
    }

    [Fact]
    public void WorkThatEndsBehindAnAlert_LeavesTheAlertUp()
    {
        // "Saved photo.jpg" arrives just before the progress ends.
        var pill = NewController();
        pill.ShowProgress(Progress("Converting photo.heic"));
        pill.ShowAlert(Alert("Saved photo.jpg"));
        _view.Calls.Clear();

        pill.HideProgress();
        Assert.Equal(PillState.Alert, pill.State);
        Assert.Empty(_view.Calls);

        pill.HideAlert();
        Assert.Equal(PillState.Hidden, pill.State);
    }

    [Fact]
    public void ProgressStartedDuringAnAlert_WaitsForItToEnd()
    {
        var pill = NewController();
        pill.ShowAlert(Alert("IMG_2041.heic downloaded"));

        pill.ShowProgress(Progress("Converting 3 files"));
        Assert.Equal(PillState.Alert, pill.State);

        pill.HideAlert();
        Assert.Equal(PillState.Progress, pill.State);
    }

    [Fact]
    public void APanelOpenedDuringProgress_ShowsInItsPlace_ThenProgressComesBack()
    {
        var pill = NewController(new FakePanel("files"));
        pill.ShowProgress(Progress("Converting 3 files"));

        pill.OpenPanel("files");
        Assert.Equal(PillState.Panel, pill.State);

        pill.ClosePanel();
        Assert.Equal(PillState.Progress, pill.State);
        Assert.Equal($"focus {WordWindow}", _view.Calls[^1]);
    }

    [Fact]
    public void WorkThatEndsBehindAPanel_DoesNotComeBack()
    {
        var pill = NewController(new FakePanel("files"));
        pill.ShowProgress(Progress("Converting 3 files"));
        pill.OpenPanel("files");

        pill.HideProgress();
        Assert.Equal(PillState.Panel, pill.State);

        pill.ClosePanel();
        Assert.Equal(PillState.Hidden, pill.State);
    }

    private static PillProgress Progress(string label) => new(() => { }) { Label = label };

    private static CoveEvent Alert(string message) =>
        new(CoveEventTypes.FileArrived, "test", AlertPriority.DownloadFinished, message);

    [Fact]
    public void ChoosingSettingsInTheMenu_ClosesIt_AndAsksForTheWindow()
    {
        var pill = NewController(new FakePanel("files"));
        var requests = 0;
        pill.SettingsRequested += (_, _) => requests++;
        pill.OpenMenu();

        pill.ChooseFromMenu(Cove.UI.Menu.MenuTiles.SettingsId);

        Assert.Equal(1, requests);
        Assert.Equal(PillState.Hidden, pill.State);
    }

    [Fact]
    public void Slash_TurnsTheMenuIntoTheCommandBar_AndEscGoesBackOneLevelAtATime()
    {
        var pill = NewControllerWithCommandBar(new FakePanel("files", 'D'));
        pill.OpenMenu(new Dictionary<string, object?> { ["files"] = "a.png" });

        _view.ChooseTile(MenuTiles.CommandBarId);
        Assert.Equal(PillState.Menu, pill.State);
        Assert.Equal("command bar", _view.Calls[^1]);
        Assert.False(pill.ShowAlert(Alert("Saved")));

        _view.PressEscape();
        Assert.Equal(PillState.Menu, pill.State);
        Assert.Equal("menu files settings commands", _view.Calls[^1]);

        _view.PressEscape();
        Assert.Equal(PillState.Hidden, pill.State);
        Assert.Equal($"focus {WordWindow}", _view.Calls[^1]);
    }

    [Fact]
    public async Task ACommandThatWorks_ClosesTheBar_AndGivesFocusBack()
    {
        var pill = NewControllerWithCommandBar();
        var closed = 0;
        pill.PanelClosed += (_, _) => closed++;
        OpenCommandBar(pill);

        _view.CommandBar!.Text = "go";
        await _view.CommandBar.RunCommand.ExecuteAsync(null);

        Assert.Equal(PillState.Hidden, pill.State);
        Assert.Equal($"focus {WordWindow}", _view.Calls[^1]);
        Assert.Equal(1, closed);
    }

    [Fact]
    public async Task ACommandThatOpensAPanel_LeavesItOpen_AndFocusStillGoesBackToTheFirstApp()
    {
        var files = new FakePanel("files", 'D');
        var pill = NewControllerWithCommandBar(files);
        _onCommand = () => pill.OpenPanel("files", "from the command");
        OpenCommandBar(pill);

        _view.CommandBar!.Text = "go";
        await _view.CommandBar.RunCommand.ExecuteAsync(null);

        Assert.Equal(PillState.Panel, pill.State);
        Assert.Equal("from the command", files.OpenedWith);
        _view.PressEscape();
        Assert.Equal(PillState.Hidden, pill.State);
        Assert.Equal($"focus {WordWindow}", _view.Calls[^1]);
    }

    [Fact]
    public async Task ACommandThatFinishesLate_LeavesWhatIsOpenNow()
    {
        var pill = NewControllerWithCommandBar();
        _onCommand = _view.PressEscape; // back to the tiles while it runs
        OpenCommandBar(pill);

        _view.CommandBar!.Text = "go";
        await _view.CommandBar.RunCommand.ExecuteAsync(null);

        Assert.Equal(PillState.Menu, pill.State);
    }

    [Fact]
    public void TheCommandBar_ClosesLikeTheMenu()
    {
        var files = new FakePanel("files", 'D');
        var pill = NewControllerWithCommandBar(files);

        OpenCommandBar(pill);
        pill.CloseMenu(); // the Menu's shortcut
        Assert.Equal(PillState.Hidden, pill.State);

        OpenCommandBar(pill);
        _view.ClickOutside();
        Assert.Equal(PillState.Hidden, pill.State);
        _view.SwitchBetweenOtherApps(WordWindow);

        // A panel's shortcut works too, and Esc in that panel closes it rather than going back to the bar.
        OpenCommandBar(pill);
        pill.ChooseFromMenu("files");
        Assert.Equal("a.png", files.OpenedWith);
        _view.PressEscape();
        Assert.Equal(PillState.Hidden, pill.State);
    }

    private static void OpenCommandBar(PillController pill)
    {
        pill.OpenMenu(new Dictionary<string, object?> { ["files"] = "a.png" });
        pill.ChooseFromMenu(MenuTiles.CommandBarId);
    }

    // With one command, "go", which does whatever the test puts in _onCommand.
    private PillController NewControllerWithCommandBar(params IPanel[] panels)
    {
        var router = new CommandRouter([new GoCommand(() => _onCommand())]);
        var history = new CommandHistory(new NoSettings());
        return new(_view, panels, createCommandBar: () => new CommandBarViewModel(router, history, new RecordingEventBus()), logger: _logger);
    }

    private PillController NewController(params IPanel[] panels) => new(_view, panels, logger: _logger);

    /// <summary>
    /// Records what the controller asks of the window. Showing a panel moves focus to the pill,
    /// as the real window does, so tests can tell the original app from the pill.
    /// </summary>
    private sealed class FakePillView : IPillView
    {
        public CommandBarViewModel? CommandBar { get; private set; }

        private nint _foreground = WordWindow;

        public event EventHandler? EscapePressed;

        public event EventHandler? CloseRequested;

        public event EventHandler? ClickedOutside;

        public event EventHandler? ClickedWhileUnfocused;

        public event EventHandler<string>? MenuPanelChosen;

        public event EventHandler<CoveAction>? AlertActionClicked;

        public event EventHandler<bool>? AlertHoverChanged;

        public List<string> Calls { get; } = new();

        public bool AcceptsViews { get; set; } = true;

        public object? ShownView { get; private set; }

        public bool HasFocus => _foreground == PillHandle;

        public nint GetForegroundWindow()
        {
            Calls.Add("foreground");
            return _foreground;
        }

        public void ShowAlert(CoveEvent alert) => Calls.Add($"alert {alert.Message}");

        public void ShowProgress(PillProgress progress) => Calls.Add($"progress {progress.Label}");

        public void ShowMenu(IReadOnlyList<MenuTile> tiles)
        {
            Calls.Add($"menu {string.Join(' ', tiles.Select(tile => tile.PanelId).OfType<string>())}");
            _foreground = PillHandle;
        }

        public void ShowCommandBar(CommandBarViewModel commandBar)
        {
            Calls.Add("command bar");
            CommandBar = commandBar;
            _foreground = PillHandle;
        }

        public bool ShowPanel(string title, object view)
        {
            if (!AcceptsViews)
            {
                return false;
            }

            Calls.Add($"panel {title}");
            ShownView = view;
            _foreground = PillHandle;
            return true;
        }

        public void Hide() => Calls.Add("hide");

        public void ReturnFocus(nint window)
        {
            Calls.Add($"focus {window}");
            _foreground = window;
        }

        public void ClickClose() => CloseRequested?.Invoke(this, EventArgs.Empty);

        public void PressEscape() => EscapePressed?.Invoke(this, EventArgs.Empty);

        public void ChooseTile(string panelId) => MenuPanelChosen?.Invoke(this, panelId);

        public void ClickAlertButton(CoveAction action) => AlertActionClicked?.Invoke(this, action);

        public void MoveMouse(bool onAlert) => AlertHoverChanged?.Invoke(this, onAlert);

        // Like Windows, the clicked window has focus by the time the pill hears about it.
        public void ClickOutside(nint window = ExplorerWindow)
        {
            _foreground = window;
            ClickedOutside?.Invoke(this, EventArgs.Empty);
        }

        // The pill isn't involved, so it hears nothing.
        public void SwitchBetweenOtherApps(nint window) => _foreground = window;

        // Like Windows, the pill hears about the click before it takes focus.
        public void ClickPill()
        {
            ClickedWhileUnfocused?.Invoke(this, EventArgs.Empty);
            _foreground = PillHandle;
        }
    }

    private sealed class GoCommand(Action run) : ICoveCommand
    {
        public string Name => "go";

        public IReadOnlyList<string> Aliases => [];

        public string Description => string.Empty;

        public string ArgumentHint => string.Empty;

        public IReadOnlyList<string> SpokenArguments => [];

        public Task<CommandResult> RunAsync(string arguments, CancellationToken cancellationToken)
        {
            run();
            return Task.FromResult(CommandResult.Ok());
        }
    }

    private sealed class NoSettings : ISettingsStore
    {
        public T Get<T>(string moduleId) where T : class, new() => new();

        public void Save<T>(string moduleId, T value) where T : class, new()
        {
        }

        public void Reset(string moduleId)
        {
        }
    }

    /// <summary>A panel that records its calls and can throw in one step, like a buggy module.</summary>
    private sealed class FakePanel(string id, char menuLetter = 'X') : IPanel
    {
        private readonly bool _closesOnOutsideClick = true;

        public string Id { get; } = id;

        public bool ClosesOnOutsideClick
        {
            get
            {
                ThrowIfFailing(nameof(ClosesOnOutsideClick));
                return _closesOnOutsideClick;
            }

            init => _closesOnOutsideClick = value;
        }

        public string Title => $"{Id} title";

        public char MenuLetter { get; } = menuLetter;

        public object View { get; } = new();

        public object? OpenedWith { get; private set; }

        public List<string> Calls { get; } = new();

        public string? FailIn { get; init; }

        public object CreateView()
        {
            Calls.Add("create");
            ThrowIfFailing(nameof(CreateView));
            return View;
        }

        public void OnOpened(object? parameter)
        {
            Calls.Add("opened");
            OpenedWith = parameter;
            ThrowIfFailing(nameof(OnOpened));
        }

        public void OnClosed()
        {
            Calls.Add("closed");
            ThrowIfFailing(nameof(OnClosed));
        }

        private void ThrowIfFailing(string step)
        {
            if (FailIn == step)
            {
                throw new InvalidOperationException($"{step} failed");
            }
        }
    }

    /// <summary>Keeps every log event in memory so tests can check what was logged.</summary>
    private sealed class CapturingSink : ILogEventSink
    {
        public ConcurrentQueue<LogEvent> Events { get; } = new();

        public void Emit(LogEvent logEvent) => Events.Enqueue(logEvent);
    }
}
