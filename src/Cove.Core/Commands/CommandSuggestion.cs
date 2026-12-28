using Cove.Core.Contracts;

namespace Cove.Core.Commands;

/// <summary>One way to finish what's being typed in the command bar.</summary>
/// <param name="Text">What would run: "compress discord". It always starts with what was typed.</param>
/// <param name="TypedLength">How much of <paramref name="Text"/> was typed, shown in bold.</param>
/// <param name="Command">The command it runs, for its description and hint.</param>
/// <param name="Kind">Why it's offered.</param>
public sealed record CommandSuggestion(string Text, int TypedLength, ICoveCommand Command, CommandSuggestionKind Kind);
