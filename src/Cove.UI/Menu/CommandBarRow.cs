using Cove.Core.Commands;
using Cove.UI.Kit;

namespace Cove.UI.Menu;

/// <summary>One row under the command bar's field: a command to run.</summary>
/// <remarks>Not a record: two rows with the same text are still two rows, which selecting them relies on.</remarks>
public sealed class CommandBarRow
{
    /// <summary>A command the user ran before, for the "Recent" list.</summary>
    public CommandBarRow(string recent)
    {
        ArgumentNullException.ThrowIfNull(recent);
        Text = Completion = Rest = recent;
        Glyph = Glyphs.History;
    }

    /// <summary>A way to finish what's being typed.</summary>
    public CommandBarRow(CommandSuggestion suggestion)
    {
        ArgumentNullException.ThrowIfNull(suggestion);
        Text = suggestion.Text;
        Typed = Text[..suggestion.TypedLength];
        Rest = Text[suggestion.TypedLength..];
        Glyph = CommandGlyphs.For(suggestion.Command.Name);
        Description = suggestion.Kind switch
        {
            CommandSuggestionKind.Command => suggestion.Command.Description,
            CommandSuggestionKind.Recent => "Used recently",
            _ => string.Empty,
        };

        // The name alone still needs its argument: show what goes there, and leave room to type it.
        var needsArgument = suggestion.Kind == CommandSuggestionKind.Command
            && suggestion.Command.ArgumentHint.Length > 0
            && !Text.Contains(' ');
        Hint = needsArgument ? $" {suggestion.Command.ArgumentHint}" : string.Empty;
        Completion = needsArgument ? $"{Text} " : Text;
    }

    /// <summary>What it runs: "compress discord".</summary>
    public string Text { get; }

    /// <summary>What Tab puts in the field: the text, and a space if the argument is still to come.</summary>
    public string Completion { get; }

    /// <summary>The start of the text that's already typed, shown in bold.</summary>
    public string Typed { get; } = string.Empty;

    /// <summary>The rest of the text.</summary>
    public string Rest { get; }

    /// <summary>What to type after it, such as " &lt;format&gt;", or empty.</summary>
    public string Hint { get; } = string.Empty;

    /// <summary>The line below the text, or empty.</summary>
    public string Description { get; } = string.Empty;

    public string Glyph { get; }

    /// <summary>What screen readers say for the row.</summary>
    public override string ToString() => Description.Length == 0 ? Text : $"{Text}, {Description}";
}
