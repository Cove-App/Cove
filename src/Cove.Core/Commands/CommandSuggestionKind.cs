namespace Cove.Core.Commands;

/// <summary>Why a <see cref="CommandSuggestion"/> is offered.</summary>
public enum CommandSuggestionKind
{
    /// <summary>The command itself, or exactly what's typed when that already runs.</summary>
    Command,

    /// <summary>Something the user ran before.</summary>
    Recent,

    /// <summary>The command with one of the arguments it knows, such as "compress discord".</summary>
    Argument,
}
