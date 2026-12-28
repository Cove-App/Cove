using Cove.Core.Contracts;
using Serilog;

namespace Cove.Core.Commands;

/// <summary>
/// Finds and runs commands from text, such as "timer 10" (card C-14). The command bar and voice both go
/// through here, so a command that can be typed can also be said.
/// </summary>
/// <remarks>
/// <para>
/// The first word picks the command by its name or an alias, and the rest is passed on as its arguments.
/// Capitals don't matter. A "to" before the arguments is left out: "convert to pdf" is "convert pdf".
/// </para>
/// <para>
/// A command whose module is off is treated as if it didn't exist. Two commands can't share a word: names
/// go before aliases, then whichever was registered first keeps it, and the clash is logged.
/// </para>
/// <para>Use on the UI thread: commands may open panels. The text itself is never logged, since it can be speech.</para>
/// </remarks>
public sealed class CommandRouter
{
    /// <summary>The most commands <see cref="ClosestTo"/> offers (SPEC.md §12).</summary>
    public const int MaxClosest = 3;

    // Shorter words, such as "a" and "the", are in many descriptions and don't point to a command.
    private const int ShortestTellingWord = 4;

    // Naming a command says more about what was meant than a word that's also in its description.
    private const int PointsForName = 3;
    private const int PointsForDescriptionWord = 1;

    private readonly List<ICoveCommand> _commands = new();
    private readonly Dictionary<string, ICoveCommand> _byWord = new(StringComparer.OrdinalIgnoreCase);
    private readonly Func<ICoveCommand, bool> _isOn;
    private readonly ILogger? _logger;

    /// <param name="commands">Every command, also those of modules that are off.</param>
    /// <param name="isOn">Whether a command's module is on; asked each time. Left out, all commands are.</param>
    /// <param name="logger">Where failures are logged. Leave it out to use Cove's log; tests pass their own.</param>
    public CommandRouter(IEnumerable<ICoveCommand> commands, Func<ICoveCommand, bool>? isOn = null, ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(commands);
        _isOn = isOn ?? (_ => true);
        _logger = logger;

        foreach (var command in commands)
        {
            if (TryClaim(command.Name, command))
            {
                _commands.Add(command);
            }
        }

        // After every name, so an alias never takes a word that is another command's name.
        foreach (var command in _commands)
        {
            foreach (var alias in command.Aliases)
            {
                TryClaim(alias, command);
            }
        }
    }

    /// <summary>The commands that can run now, in the order they were registered.</summary>
    public IReadOnlyList<ICoveCommand> Commands => _commands.Where(_isOn).ToList();

    // Looked up each time rather than stored, so a router created before logging starts still logs.
    private ILogger Logger => _logger ?? Log.Logger;

    /// <summary>The command that <paramref name="text"/> would run, or null if there's none.</summary>
    public ICoveCommand? Find(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return FindByWord(CommandLine.Parse(text).Name);
    }

    /// <summary>Runs <paramref name="text"/>, such as "timer 10". A command that breaks is logged and reported as failed.</summary>
    /// <returns>What the command said, or why nothing ran, in words for the user.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public async Task<CommandResult> RunAsync(string text, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(text);
        var line = CommandLine.Parse(text);
        if (FindByWord(line.Name) is not { } command)
        {
            return CommandResult.Fail(DescribeUnknown(line));
        }

        try
        {
            var result = await command.RunAsync(line.Arguments, cancellationToken);
            Logger.Information("Command {Command} ran; succeeded: {Succeeded}", command.Name, result.Succeeded);
            return result;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Exception messages can contain file paths, which only go in Debug logs (CLAUDE.md 10.3).
            Logger.Error("Command {Command} failed ({Error})", command.Name, ex.GetType().Name);
            Logger.Debug(ex, "Command {Command} failed", command.Name);
            return CommandResult.Fail($"Something went wrong with \"{command.Name}\"");
        }
    }

    /// <summary>Ways to finish <paramref name="text"/>, best first. Empty if nothing starts with it.</summary>
    /// <param name="text">What's typed so far.</param>
    /// <param name="recent">What the user ran before, newest first (<see cref="CommandHistory.Recent"/>).</param>
    /// <remarks>
    /// If the text already runs as it is, that comes first, so running the first suggestion never does
    /// something other than what was typed.
    /// </remarks>
    public IReadOnlyList<CommandSuggestion> Suggest(string text, IReadOnlyList<string>? recent = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        var line = CommandLine.Parse(text);
        if (line.Name.Length == 0)
        {
            return [];
        }

        var typed = line.ToString();
        var typedCommand = FindByWord(line.Name);
        var suggestions = new List<CommandSuggestion>();

        if (typedCommand is not null)
        {
            Add(typed, typedCommand, CommandSuggestionKind.Command);
        }

        // A space ends the name: "play " is no longer the start of "playlist".
        if (typed == line.Name && !char.IsWhiteSpace(text[^1]))
        {
            foreach (var command in Commands.Where(command => command != typedCommand))
            {
                if (WordsOf(command).FirstOrDefault(word => StartsWith(word, typed)) is { } word)
                {
                    Add(word, command, CommandSuggestionKind.Command);
                }
            }
        }

        foreach (var earlier in recent ?? [])
        {
            if (StartsWith(earlier, typed) && Find(earlier) is { } command)
            {
                Add(earlier, command, CommandSuggestionKind.Recent);
            }
        }

        foreach (var argument in typedCommand?.SpokenArguments ?? [])
        {
            if (StartsWith(argument, line.Arguments))
            {
                Add(line.BeforeArguments + argument, typedCommand!, CommandSuggestionKind.Argument); // null has no arguments
            }
        }

        return suggestions;

        void Add(string suggestion, ICoveCommand command, CommandSuggestionKind kind)
        {
            if (!suggestions.Any(other => other.Text.Equals(suggestion, StringComparison.OrdinalIgnoreCase)))
            {
                suggestions.Add(new CommandSuggestion(suggestion, typed.Length, command, kind));
            }
        }
    }

    /// <summary>
    /// What the user may have meant by <paramref name="text"/> that matches no command, best first and at most
    /// <see cref="MaxClosest"/>: "timer 10" for "tmier 10", "compress" for "make it smaller". Empty if nothing is close.
    /// </summary>
    public IReadOnlyList<string> ClosestTo(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return ClosestTo(CommandLine.Parse(text));
    }

    private static bool StartsWith(string text, string start) => text.StartsWith(start, StringComparison.OrdinalIgnoreCase);

    private List<string> ClosestTo(CommandLine line)
    {
        // A typo in the first word: the rest was probably right, so it's kept.
        var misspelled = Commands
            .Select(command => (Command: command, Word: WordsOf(command).MinBy(word => Spelling.Mistakes(line.Name, word))!)) // the name is always there
            .Where(found => Spelling.IsClose(line.Name, found.Word))
            .OrderBy(found => Spelling.Mistakes(line.Name, found.Word))
            .Select(found => (found.Command, Text: (line with { Name = found.Word }).ToString()))
            .ToList();

        // A sentence rather than a command: look for words that point to one.
        var words = $"{line.Name} {line.Arguments}".Split(' ', StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var mentioned = Commands
            .Except(misspelled.Select(found => found.Command))
            .Select(command => (Command: command, Text: command.Name, Points: words.Sum(word => PointsFor(word, command))))
            .Where(found => found.Points > 0)
            .OrderByDescending(found => found.Points)
            .Select(found => (found.Command, found.Text));

        return misspelled.Concat(mentioned).Take(MaxClosest).Select(found => found.Text).ToList();
    }

    // How strongly one word of a sentence points to a command. "Converting" counts as "convert".
    private int PointsFor(string word, ICoveCommand command)
    {
        if (WordsOf(command).Any(name => StartsWith(word, name)))
        {
            return PointsForName;
        }

        var isInDescription = word.Length >= ShortestTellingWord
            && command.Description.Split([' ', '.', ',', '"'], StringSplitOptions.RemoveEmptyEntries).Contains(word, StringComparer.OrdinalIgnoreCase);
        return isInDescription ? PointsForDescriptionWord : 0;
    }

    private string DescribeUnknown(CommandLine line)
    {
        if (line.Name.Length == 0)
        {
            return "Type a command first";
        }

        var closest = ClosestTo(line).FirstOrDefault();
        return $"No command called \"{line.Name}\"" + (closest is null ? string.Empty : $". Did you mean \"{closest}\"?");
    }

    private ICoveCommand? FindByWord(string word) =>
        _byWord.TryGetValue(word, out var command) && _isOn(command) ? command : null;

    // The command's name, then the aliases it got to keep.
    private IEnumerable<string> WordsOf(ICoveCommand command) =>
        command.Aliases.Where(alias => _byWord.GetValueOrDefault(alias) == command).Prepend(command.Name);

    // Reserves a word for a command. A word with a space could never be found, as only the first word is looked up.
    private bool TryClaim(string word, ICoveCommand command)
    {
        if (string.IsNullOrEmpty(word) || word.Any(char.IsWhiteSpace))
        {
            Logger.Error("Command {Command} can't be run as {Word}, because that isn't one word", command.Name, word);
            return false;
        }

        if (!_byWord.TryAdd(word, command))
        {
            Logger.Error("{Word} already runs {Existing}, so it can't also run {Command}", word, _byWord[word].Name, command.Name);
            return false;
        }

        return true;
    }
}
