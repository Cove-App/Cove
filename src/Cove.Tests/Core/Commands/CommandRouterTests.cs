using System.Collections.Concurrent;
using Cove.Core.Commands;
using Cove.Core.Contracts;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Cove.Tests.Core.Commands;

public sealed class CommandRouterTests : IDisposable
{
    private readonly CapturingSink _logSink = new();
    private readonly Logger _logger;

    private readonly FakeCommand _compress = new("compress", "shrink") { Hint = "<size>", Spoken = ["discord", "email"], About = "Make files smaller to share." };
    private readonly FakeCommand _convert = new("convert") { Hint = "<format>", Spoken = ["jpg", "pdf", "png"], About = "Change files to another format." };
    private readonly FakeCommand _timer = new("timer", "countdown") { Hint = "<minutes>", About = "Start a timer." };
    private readonly FakeCommand _mute = new("mute") { About = "Mute the microphone." };

    public CommandRouterTests()
    {
        _logger = new LoggerConfiguration().MinimumLevel.Debug().WriteTo.Sink(_logSink).CreateLogger();
    }

    public void Dispose() => _logger.Dispose();

    // ---- Running ----

    [Theory]
    [InlineData("timer 10", "10")]
    [InlineData("  TIMER   1h30  ", "1h30")]
    [InlineData("countdown 5", "5")]
    [InlineData("timer", "")]
    [InlineData("timer to 10", "10")]
    [InlineData("timer to", "")]
    [InlineData("timer Tea to go", "Tea to go")] // only a "to" straight after the name is left out
    public async Task Run_FindsTheCommandByNameOrAlias_AndPassesOnTheRest(string text, string arguments)
    {
        var result = await NewRouter().RunAsync(text);

        Assert.True(result.Succeeded);
        Assert.Equal(new[] { arguments }, _timer.Runs);
        Assert.Empty(_compress.Runs);
    }

    [Fact]
    public async Task Run_GivesBackWhatTheCommandSaid()
    {
        _timer.Result = CommandResult.Fail("Type a number of minutes, like \"timer 10\"");

        Assert.Same(_timer.Result, await NewRouter().RunAsync("timer soon"));
    }

    [Theory]
    [InlineData("tmier 10", "No command called \"tmier\". Did you mean \"timer 10\"?")]
    [InlineData("xylophone", "No command called \"xylophone\"")]
    [InlineData("   ", "Type a command first")]
    public async Task Run_WithoutAMatchingCommand_SaysSo_WithTheClosestOne(string text, string message)
    {
        var result = await NewRouter().RunAsync(text);

        Assert.False(result.Succeeded);
        Assert.Equal(message, result.Message);
    }

    [Fact]
    public async Task ACommandThatBreaks_IsReportedAndLogged_WithoutWhatWasTyped()
    {
        _timer.Throws = new InvalidOperationException(@"C:\Users\Me\secret.txt");

        var result = await NewRouter().RunAsync("timer private words");

        Assert.Equal(CommandResult.Fail("Something went wrong with \"timer\""), result);
        Assert.Contains(_logSink.Events, e => e.Level == LogEventLevel.Error);
        Assert.DoesNotContain(_logSink.Events, e => e.RenderMessage().Contains("private"));
        Assert.DoesNotContain(_logSink.Events, e => e.Level > LogEventLevel.Debug && (e.Exception is not null || e.RenderMessage().Contains("secret")));
    }

    [Fact]
    public async Task Cancelling_IsNotReportedAsAFailure()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        _timer.Throws = new OperationCanceledException(cancellation.Token);

        await Assert.ThrowsAsync<OperationCanceledException>(() => NewRouter().RunAsync("timer 10", cancellation.Token));
        Assert.DoesNotContain(_logSink.Events, e => e.Level == LogEventLevel.Error);
    }

    // ---- Which commands there are ----

    [Fact]
    public async Task ACommandWhoseModuleIsOff_IsNowhere_UntilItsBackOn()
    {
        var on = false;
        var router = new CommandRouter([_compress, _timer], command => command != _timer || on, _logger);

        Assert.Null(router.Find("timer 10"));
        Assert.False((await router.RunAsync("timer 10")).Succeeded);
        Assert.Equal(new[] { _compress }, router.Commands);
        Assert.Empty(router.Suggest("tim", ["timer 25"]));
        Assert.Empty(router.ClosestTo("tmier"));

        on = true;

        Assert.Same(_timer, router.Find("timer 10"));
        Assert.Equal(new[] { "timer", "timer 25" }, Texts(router.Suggest("tim", ["timer 25"])));
    }

    [Fact]
    public void TwoCommandsWithOneWord_NamesWin_ThenTheFirst_AndItIsLogged()
    {
        var stopwatch = new FakeCommand("stopwatch", "timer", "watch");
        var secondTimer = new FakeCommand("timer");
        var look = new FakeCommand("look", "watch");

        var router = new CommandRouter([stopwatch, _timer, secondTimer, look], logger: _logger);

        Assert.Same(_timer, router.Find("timer")); // its name, though another had it as an alias first
        Assert.Same(stopwatch, router.Find("watch"));
        Assert.Equal(new[] { stopwatch, _timer, look }, router.Commands);
        Assert.Equal(3, _logSink.Events.Count(e => e.Level == LogEventLevel.Error));
        Assert.Equal(new[] { "watch" }, Texts(router.Suggest("wat"))); // not once more for "look"
    }

    [Theory]
    [InlineData("stop timer")]
    [InlineData("")]
    public void ANameThatIsNotOneWord_IsLeftOutAndLogged(string name)
    {
        var router = new CommandRouter([new FakeCommand(name), _timer], logger: _logger);

        Assert.Equal(new[] { _timer }, router.Commands);
        Assert.Contains(_logSink.Events, e => e.Level == LogEventLevel.Error);
    }

    // ---- Suggestions ----

    [Fact]
    public void Suggest_OffersCommands_ThenWhatWasRunBefore()
    {
        var suggestions = NewRouter().Suggest("Co", ["convert to pdf", "timer 10", "compress 10mb"]);

        Assert.Equal(new[] { "compress", "convert", "countdown", "convert to pdf", "compress 10mb" }, Texts(suggestions));
        Assert.Equal(
            new[] { CommandSuggestionKind.Command, CommandSuggestionKind.Command, CommandSuggestionKind.Command, CommandSuggestionKind.Recent, CommandSuggestionKind.Recent },
            suggestions.Select(suggestion => suggestion.Kind));
        Assert.Same(_timer, suggestions[2].Command);
        Assert.All(suggestions, suggestion => Assert.Equal(2, suggestion.TypedLength));
    }

    [Fact]
    public void Suggest_PutsWhatAlreadyRunsFirst()
    {
        var suggestions = NewRouter().Suggest("timer 1", ["timer 10", "TIMER 1", "timer 25"]);

        Assert.Equal(new[] { "timer 1", "timer 10" }, Texts(suggestions));
        Assert.Equal(CommandSuggestionKind.Command, suggestions[0].Kind);
    }

    [Theory]
    [InlineData("compress", "compress|compress discord|compress email")]
    [InlineData("compress ", "compress|compress discord|compress email")]
    [InlineData("shrink  d", "shrink d|shrink discord")]
    [InlineData("convert p", "convert p|convert pdf|convert png")]
    [InlineData("convert to p", "convert to p|convert to pdf|convert to png")]
    [InlineData("convert to", "convert to|convert to jpg|convert to pdf|convert to png")]
    [InlineData("compress discord", "compress discord")]
    public void Suggest_CompletesTheArgumentsACommandKnows(string typed, string expected)
    {
        Assert.Equal(expected.Split('|'), Texts(NewRouter().Suggest(typed)));
    }

    [Fact]
    public void Suggest_ASpaceEndsTheName()
    {
        var router = new CommandRouter([new FakeCommand("play"), new FakeCommand("playlist")]);

        Assert.Equal(new[] { "play", "playlist" }, Texts(router.Suggest("play")));
        Assert.Equal(new[] { "play" }, Texts(router.Suggest("play ")));
        Assert.Empty(router.Suggest("pla "));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("make it smaller")]
    public void Suggest_WithNothingToComplete_IsEmpty(string typed)
    {
        Assert.Empty(NewRouter().Suggest(typed, ["timer 10"]));
    }

    // ---- "Did you mean" ----

    [Theory]
    [InlineData("tmier 10", "timer 10")]           // swapped letters, and the rest is kept
    [InlineData("comprss discord", "compress discord")]
    [InlineData("shrnk to 10 mb", "shrink to 10 mb")]
    [InlineData("please mute", "mute")]            // a command further on
    [InlineData("converting photos", "convert")]
    [InlineData("make it smaller for whatsapp", "compress")] // only in its description; "make" isn't "mute"
    [InlineData("files", "compress|convert")]      // equally close: in the order they were registered
    [InlineData("xylophone", "")]
    [InlineData("", "")]
    public void ClosestTo_FindsTyposAndRelatedWords(string text, string expected)
    {
        Assert.Equal(expected.Split('|', StringSplitOptions.RemoveEmptyEntries), NewRouter().ClosestTo(text));
    }

    [Fact]
    public void ClosestTo_OffersAtMostThree_BestFirst()
    {
        var router = new CommandRouter([new FakeCommand("bat"), new FakeCommand("cat"), new FakeCommand("hats"), new FakeCommand("oat"), new FakeCommand("hat")]);

        Assert.Equal(new[] { "bat", "cat", "oat" }, router.ClosestTo("zat"));
        Assert.Equal(new[] { "hats", "hat" }, router.ClosestTo("hast").Take(2));
    }

    private static IEnumerable<string> Texts(IEnumerable<CommandSuggestion> suggestions) => suggestions.Select(suggestion => suggestion.Text);

    private CommandRouter NewRouter() => new([_compress, _convert, _timer, _mute], logger: _logger);

    /// <summary>Records what it's run with.</summary>
    private sealed class FakeCommand(string name, params string[] aliases) : ICoveCommand
    {
        public List<string> Runs { get; } = new();

        public CommandResult Result { get; set; } = CommandResult.Ok();

        public Exception? Throws { get; set; }

        public string Hint { get; init; } = string.Empty;

        public string[] Spoken { get; init; } = [];

        public string About { get; init; } = string.Empty;

        public string Name => name;

        public IReadOnlyList<string> Aliases => aliases;

        public string Description => About;

        public string ArgumentHint => Hint;

        public IReadOnlyList<string> SpokenArguments => Spoken;

        public Task<CommandResult> RunAsync(string arguments, CancellationToken cancellationToken)
        {
            Runs.Add(arguments);
            return Throws is null ? Task.FromResult(Result) : throw Throws;
        }
    }

    private sealed class CapturingSink : ILogEventSink
    {
        public ConcurrentQueue<LogEvent> Events { get; } = new();

        public void Emit(LogEvent logEvent) => Events.Enqueue(logEvent);
    }
}
