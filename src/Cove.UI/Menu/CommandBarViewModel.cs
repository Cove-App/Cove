using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Cove.Core.Commands;
using Cove.Core.Contracts;

namespace Cove.UI.Menu;

/// <summary>
/// The command bar's logic (card C-14, SPEC.md §12): type a command, pick a suggestion or an earlier
/// command, and run it. A new one is made each time the bar opens.
/// </summary>
/// <remarks>
/// When a command works, the bar closes (<see cref="Succeeded"/>) and what the command says shows as an
/// alert. When it doesn't, the bar stays open with the reason, so the user can fix what they typed.
/// </remarks>
public sealed partial class CommandBarViewModel : ObservableObject
{
    /// <summary>The event type of the alert with what a command said: "Timer set for 10 min".</summary>
    public const string CommandRanEvent = "core.command-ran";

    // The router belongs to Core, so the events come from there.
    private const string EventSource = "core";

    // The design shows 3 recent commands. It doesn't say how many suggestions; more than this is hard to
    // take in at a glance, and typing one more letter is quicker than looking for a row further down.
    private const int MaxRecentRows = 3;
    private const int MaxSuggestionRows = 5;

    private const int NotRecalling = -1;

    private readonly CommandRouter _router;
    private readonly CommandHistory _history;
    private readonly IEventBus _bus;
    private readonly IReadOnlyList<string> _recent;

    // Which of the recent commands Up has brought back into the field.
    private int _recalled = NotRecalling;
    private bool _isRunning;

    [ObservableProperty]
    private string _text = string.Empty;

    [ObservableProperty]
    private CommandBarBody _body;

    [ObservableProperty]
    private IReadOnlyList<CommandBarRow> _rows = [];

    /// <summary>The row Enter runs, or null if there's none.</summary>
    [ObservableProperty]
    private CommandBarRow? _selectedRow;

    /// <summary>Commands close to what's typed, while <see cref="CommandBarBody.NotFound"/>.</summary>
    [ObservableProperty]
    private IReadOnlyList<string> _closest = [];

    /// <summary>Why the command didn't work, while <see cref="CommandBarBody.Problem"/>.</summary>
    [ObservableProperty]
    private string _problem = string.Empty;

    /// <summary>What screen readers should say now: focus stays in the field, so they don't notice the rest by themselves.</summary>
    [ObservableProperty]
    private string _announcement = string.Empty;

    /// <param name="router">Finds and runs the commands.</param>
    /// <param name="history">The earlier commands; the ones that work are added to it.</param>
    /// <param name="bus">Where what a command says is published, as an alert.</param>
    public CommandBarViewModel(CommandRouter router, CommandHistory history, IEventBus bus)
    {
        ArgumentNullException.ThrowIfNull(router);
        ArgumentNullException.ThrowIfNull(history);
        ArgumentNullException.ThrowIfNull(bus);
        _router = router;
        _history = history;
        _bus = bus;

        // One whose module has been switched off since can't run now.
        _recent = history.Recent.Where(text => router.Find(text) is not null).ToList();
        Refresh();
    }

    /// <summary>Raised when a command has worked, so the bar can close.</summary>
    public event EventHandler? Succeeded;

    /// <summary>Raised after the text was replaced by something the user didn't type, so the caret can move to its end.</summary>
    public event EventHandler? TextReplaced;

    /// <summary>
    /// Tab: finishes what's typed with the selected row, or with the next one if that has nothing to add.
    /// </summary>
    /// <returns>False if there are no rows, so Tab can move to the buttons instead.</returns>
    public bool Complete()
    {
        if (SelectedRow is not { } selected)
        {
            return false;
        }

        if (Rows.SkipWhile(row => row != selected).FirstOrDefault(row => row.Completion != Text) is { } next)
        {
            Replace(next.Completion);
        }

        return true;
    }

    /// <summary>Up: the row above, or in an empty field the command before, going back one more each time.</summary>
    public void MoveUp()
    {
        var isEmpty = string.IsNullOrWhiteSpace(Text);
        var selected = SelectedIndex();
        if (_recalled != NotRecalling || (isEmpty && selected < 0))
        {
            Recall(_recalled + 1);
        }
        else if (selected > 0)
        {
            Select(Rows[selected - 1]);
        }
        else if (isEmpty)
        {
            // From the first recent command back to the field.
            SelectedRow = null;
        }
    }

    /// <summary>Down: the row below, or the next newer command after going back with Up.</summary>
    public void MoveDown()
    {
        var next = SelectedIndex() + 1;
        if (_recalled != NotRecalling)
        {
            Recall(_recalled - 1);
        }
        else if (next < Rows.Count)
        {
            Select(Rows[next]);
        }
    }

    partial void OnTextChanged(string value)
    {
        _recalled = NotRecalling;
        Refresh();
    }

    // Enter.
    [RelayCommand]
    private Task RunAsync() => RunTextAsync(SelectedRow?.Text ?? Text);

    // A click on a row or on a "did you mean" button.
    [RelayCommand]
    private async Task RunTextAsync(string text)
    {
        // With no such command, the bar already says so.
        if (_isRunning || _router.Find(text) is null)
        {
            return;
        }

        _isRunning = true;
        CommandResult result;
        try
        {
            result = await _router.RunAsync(text);
        }
        finally
        {
            _isRunning = false;
        }

        if (!result.Succeeded)
        {
            Replace(text);
            Problem = result.Message ?? "That didn't work";
            Show(CommandBarBody.Problem, [], announcement: Problem);
            return;
        }

        _history.Add(text);
        Succeeded?.Invoke(this, EventArgs.Empty);
        if (!string.IsNullOrEmpty(result.Message))
        {
            // As important as a finished job: it's the answer to something the user just did.
            _bus.Publish(new CoveEvent(CommandRanEvent, EventSource, AlertPriority.JobCompleted, result.Message));
        }
    }

    private void Refresh()
    {
        if (string.IsNullOrWhiteSpace(Text))
        {
            var recent = _recent.Take(MaxRecentRows).Select(text => new CommandBarRow(text)).ToList();
            Show(recent.Count > 0 ? CommandBarBody.Recent : CommandBarBody.None, recent, announcement: string.Empty);
            return;
        }

        var suggestions = _router.Suggest(Text, _recent).Take(MaxSuggestionRows).Select(suggestion => new CommandBarRow(suggestion)).ToList();
        if (suggestions.Count > 0)
        {
            Show(CommandBarBody.Suggestions, suggestions, announcement: string.Empty);
            Select(suggestions[0]);
            return;
        }

        Closest = _router.ClosestTo(Text);
        Show(
            CommandBarBody.NotFound,
            [],
            announcement: "No command found" + (Closest.Count == 0 ? string.Empty : $". Did you mean {string.Join(", ", Closest)}?"));
    }

    private void Show(CommandBarBody body, IReadOnlyList<CommandBarRow> rows, string announcement)
    {
        SelectedRow = null;
        Rows = rows;
        Body = body;
        Announcement = announcement;
    }

    private void Select(CommandBarRow row)
    {
        SelectedRow = row;
        Announcement = $"{row}, {SelectedIndex() + 1} of {Rows.Count}";
    }

    private int SelectedIndex()
    {
        for (var i = 0; i < Rows.Count; i++)
        {
            if (Rows[i] == SelectedRow)
            {
                return i;
            }
        }

        return -1;
    }

    // Puts an earlier command in the field, or empties it after the newest one.
    private void Recall(int index)
    {
        if (index < _recent.Count)
        {
            Replace(index == NotRecalling ? string.Empty : _recent[index]);
            _recalled = index;
        }
    }

    private void Replace(string text)
    {
        Text = text;
        TextReplaced?.Invoke(this, EventArgs.Empty);
    }
}
