using Cove.Core.Commands;
using Cove.Core.Contracts;
using Cove.Tests.Files.Jobs;
using Cove.UI.Kit;
using Cove.UI.Menu;

namespace Cove.Tests.UI.Menu;

public sealed class CommandBarViewModelTests
{
    private readonly RecordingEventBus _bus = new();
    private readonly CommandHistory _history = new(new FakeSettingsStore());
    private readonly FakeCommand _compress = new("compress") { ArgumentHint = "<size>", SpokenArguments = ["discord", "email"], Description = "Make files smaller." };
    private readonly FakeCommand _timer = new("timer") { ArgumentHint = "<minutes>", Description = "Start a timer." };
    private readonly FakeCommand _next = new("next") { Description = "Skip to the next song." };
    private bool _closed;

    // ---- What shows ----

    [Fact]
    public void Empty_ShowsTheLastThreeCommands_WithNoneSelected()
    {
        Remember("next", "timer 5", "compress discord", "timer 25");

        var bar = NewBar();

        Assert.Equal(CommandBarBody.Recent, bar.Body);
        Assert.Equal(new[] { "timer 25", "compress discord", "timer 5" }, bar.Rows.Select(row => row.Text));
        Assert.All(bar.Rows, row => Assert.Equal(Glyphs.History, row.Glyph));
        Assert.Null(bar.SelectedRow);
    }

    [Fact]
    public void Empty_WithNothingRunBefore_ShowsOnlyTheField()
    {
        Assert.Equal(CommandBarBody.None, NewBar().Body);
    }

    [Fact]
    public void Empty_LeavesOutCommandsThatCannotRunNow()
    {
        Remember("vol 40", "timer 25");

        Assert.Equal(new[] { "timer 25" }, NewBar().Rows.Select(row => row.Text));
    }

    [Fact]
    public void Typing_ShowsSuggestions_WithTheFirstSelected_AndTheTypedPartApart()
    {
        Remember("compress 10mb");
        var bar = NewBar();

        bar.Text = "compr";

        Assert.Equal(CommandBarBody.Suggestions, bar.Body);
        Assert.Equal(
            new[] { "[compr]ess <size> | Make files smaller.", "[compr]ess 10mb | Used recently" },
            bar.Rows.Select(row => $"[{row.Typed}]{row.Rest}{row.Hint} | {row.Description}"));
        Assert.Same(bar.Rows[0], bar.SelectedRow);
        Assert.Equal(Glyphs.Compress, bar.Rows[0].Glyph);
        Assert.Equal("compress, Make files smaller., 1 of 2", bar.Announcement);
    }

    [Fact]
    public void Typing_ShowsAtMostFiveSuggestions()
    {
        Remember("timer 1", "timer 2", "timer 3", "timer 4", "timer 5", "timer 6");
        var bar = NewBar();

        bar.Text = "timer";

        Assert.Equal(new[] { "timer", "timer 6", "timer 5", "timer 4", "timer 3" }, bar.Rows.Select(row => row.Text));
    }

    [Fact]
    public void NoMatch_OffersWhatIsClose()
    {
        var bar = NewBar();

        bar.Text = "tmier 10";

        Assert.Equal(CommandBarBody.NotFound, bar.Body);
        Assert.Equal(new[] { "timer 10" }, bar.Closest);
        Assert.Equal("No command found. Did you mean timer 10?", bar.Announcement);

        bar.Text = "xylophone";
        Assert.Empty(bar.Closest);
        Assert.Equal("No command found", bar.Announcement);

        bar.Text = "";
        Assert.Equal(CommandBarBody.None, bar.Body);
    }

    // ---- Tab ----

    [Fact]
    public void Tab_CompletesTheSelectedRow_WithRoomForTheArgument()
    {
        var bar = NewBar();
        var replaced = 0;
        bar.TextReplaced += (_, _) => replaced++;
        bar.Text = "compr";

        Assert.True(bar.Complete());
        Assert.Equal("compress ", bar.Text);

        // The first row adds nothing now, so Tab goes on to the next.
        Assert.True(bar.Complete());
        Assert.Equal("compress discord", bar.Text);

        // Finished: Tab stays in the field.
        Assert.True(bar.Complete());
        Assert.Equal("compress discord", bar.Text);
        Assert.Equal(2, replaced);

        bar.Text = "ne";
        Assert.True(bar.Complete());
        Assert.Equal("next", bar.Text); // takes no argument
    }

    [Fact]
    public void Tab_WithNothingToComplete_IsLeftToMoveFocus()
    {
        var bar = NewBar();
        Assert.False(bar.Complete());

        bar.Text = "tmier 10";
        Assert.False(bar.Complete());
    }

    // ---- Up and Down ----

    [Fact]
    public void UpInAnEmptyField_GoesBackThroughEarlierCommands_AndDownComesForward()
    {
        Remember("next", "timer 5", "compress discord", "timer 25");
        var bar = NewBar();

        Assert.Equal(new[] { "timer 25", "compress discord", "timer 5", "next", "next" }, Press(bar.MoveUp, 5));
        Assert.Equal(new[] { "timer 5", "compress discord", "timer 25", "", "" }, Press(bar.MoveDown, 5));

        // Typing ends it: the arrows are for the rows again.
        bar.MoveDown();
        Press(bar.MoveUp, 2);
        bar.Text = "compress";
        bar.MoveDown();
        Assert.Equal("compress", bar.Text);
        Assert.Equal("compress discord", bar.SelectedRow?.Text);

        IEnumerable<string> Press(Action key, int times) => Enumerable.Range(0, times).Select(_ =>
        {
            key();
            return bar.Text;
        }).ToList();
    }

    [Fact]
    public void Down_PicksARow_AndUpGoesBackToTheField()
    {
        Remember("timer 5", "timer 25");
        var bar = NewBar();

        bar.MoveDown();
        bar.MoveDown();
        bar.MoveDown();
        Assert.Equal("timer 5", bar.SelectedRow?.Text); // the last one

        bar.MoveUp();
        Assert.Equal("timer 25", bar.SelectedRow?.Text);
        bar.MoveUp();
        Assert.Null(bar.SelectedRow);
        Assert.Equal("", bar.Text);
    }

    [Fact]
    public void UpFromTheFirstSuggestion_StaysThere()
    {
        Remember("timer 5");
        var bar = NewBar();
        bar.Text = "compress";

        bar.MoveDown();
        Assert.Equal("compress discord, 2 of 3", bar.Announcement);
        bar.MoveUp();
        bar.MoveUp();

        Assert.Same(bar.Rows[0], bar.SelectedRow);
        Assert.Equal("compress", bar.Text);
    }

    // ---- Running ----

    [Fact]
    public async Task Enter_RunsTheSelectedRow_ClosesTheBar_AndSaysWhatTheCommandSaid()
    {
        _timer.Result = CommandResult.Ok("Timer set for 10 min");
        var bar = NewBar();
        bar.Text = "timer 10";

        await bar.RunCommand.ExecuteAsync(null);

        Assert.Equal(new[] { "10" }, _timer.Runs);
        Assert.True(_closed);
        Assert.Equal(new[] { "timer 10" }, _history.Recent);
        var said = Assert.Single(_bus.Events);
        Assert.Equal((CommandBarViewModel.CommandRanEvent, "Timer set for 10 min"), (said.Type, said.Message));
    }

    [Fact]
    public async Task Enter_RunsAnUnfinishedCommand_FromItsSuggestion()
    {
        var bar = NewBar();
        bar.Text = "ne";

        await bar.RunCommand.ExecuteAsync(null);

        Assert.Single(_next.Runs);
        Assert.Equal(new[] { "next" }, _history.Recent);
        Assert.Empty(_bus.Events); // it had nothing to say
    }

    [Fact]
    public async Task ACommandThatFails_KeepsTheBarOpen_WithTheReason_UntilTheTextChanges()
    {
        _timer.Result = CommandResult.Fail("Type a number of minutes");
        var bar = NewBar();
        bar.Text = "tim";

        await bar.RunCommand.ExecuteAsync(null);

        Assert.False(_closed);
        Assert.Equal((CommandBarBody.Problem, "Type a number of minutes"), (bar.Body, bar.Problem));
        Assert.Equal("Type a number of minutes", bar.Announcement);
        Assert.Equal("timer", bar.Text); // what ran, ready to fix
        Assert.Empty(_history.Recent);
        Assert.Empty(_bus.Events);

        // Enter tries the same again; typing clears the reason.
        await bar.RunCommand.ExecuteAsync(null);
        Assert.Equal(2, _timer.Runs.Count);
        bar.Text = "timer 1";
        Assert.Equal(CommandBarBody.Suggestions, bar.Body);
    }

    [Fact]
    public async Task ARowOrButton_RunsItsOwnText()
    {
        var bar = NewBar();
        bar.Text = "tmier 10";

        await bar.RunTextCommand.ExecuteAsync(bar.Closest[0]);

        Assert.Equal(new[] { "10" }, _timer.Runs);
        Assert.True(_closed);
    }

    [Theory]
    [InlineData("")]
    [InlineData("xylophone")]
    public async Task Enter_WithNoCommand_DoesNothing(string text)
    {
        var bar = NewBar();
        bar.Text = text;
        var body = bar.Body;

        await bar.RunCommand.ExecuteAsync(null);

        Assert.False(_closed);
        Assert.Equal(body, bar.Body);
        Assert.Empty(_history.Recent);
    }

    [Fact]
    public async Task Enter_WhileACommandIsStillRunning_DoesNotRunItAgain()
    {
        var player = new TaskCompletionSource<CommandResult>();
        _next.Pending = player.Task;
        var bar = NewBar();
        bar.Text = "next";

        var first = bar.RunCommand.ExecuteAsync(null);
        await bar.RunTextCommand.ExecuteAsync("next");
        player.SetResult(CommandResult.Ok());
        await first;

        Assert.Single(_next.Runs);
        Assert.True(_closed);
    }

    // Oldest first.
    private void Remember(params string[] texts)
    {
        foreach (var text in texts)
        {
            _history.Add(text);
        }
    }

    private CommandBarViewModel NewBar()
    {
        var bar = new CommandBarViewModel(new CommandRouter([_compress, _timer, _next]), _history, _bus);
        bar.Succeeded += (_, _) => _closed = true;
        return bar;
    }

    /// <summary>Records what it's run with.</summary>
    private sealed class FakeCommand(string name) : ICoveCommand
    {
        public List<string> Runs { get; } = new();

        public CommandResult Result { get; set; } = CommandResult.Ok();

        public Task<CommandResult>? Pending { get; set; }

        public string Name => name;

        public IReadOnlyList<string> Aliases => [];

        public string Description { get; init; } = string.Empty;

        public string ArgumentHint { get; init; } = string.Empty;

        public IReadOnlyList<string> SpokenArguments { get; init; } = [];

        public Task<CommandResult> RunAsync(string arguments, CancellationToken cancellationToken)
        {
            Runs.Add(arguments);
            return Pending ?? Task.FromResult(Result);
        }
    }

    private sealed class FakeSettingsStore : ISettingsStore
    {
        private readonly Dictionary<string, object> _sections = new();

        public T Get<T>(string moduleId) where T : class, new() =>
            _sections.TryGetValue(moduleId, out var value) ? (T)value : new T();

        public void Save<T>(string moduleId, T value) where T : class, new() => _sections[moduleId] = value;

        public void Reset(string moduleId) => _sections.Remove(moduleId);
    }
}
