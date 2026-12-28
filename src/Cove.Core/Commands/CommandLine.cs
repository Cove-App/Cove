namespace Cove.Core.Commands;

/// <summary>A command as it was typed or said, split into its first word and the rest: "timer" and "10".</summary>
/// <param name="Name">The first word, or empty if nothing was typed.</param>
/// <param name="HasTo">Whether a "to" came before the arguments, as in "convert to pdf".</param>
/// <param name="Arguments">Everything after the name and the "to", with single spaces between the words.</param>
internal sealed record CommandLine(string Name, bool HasTo, string Arguments)
{
    // "convert to pdf" reads better than "convert pdf" and means the same, so commands never see the "to".
    private const string To = "to";

    /// <summary>What to put before an argument to complete this line: "convert " or "convert to ".</summary>
    public string BeforeArguments => HasTo ? $"{Name} {To} " : $"{Name} ";

    public static CommandLine Parse(string text)
    {
        var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var hasTo = words.Length > 1 && words[1].Equals(To, StringComparison.OrdinalIgnoreCase);
        return new CommandLine(words.FirstOrDefault(string.Empty), hasTo, string.Join(' ', words.Skip(hasTo ? 2 : 1)));
    }

    /// <summary>The whole line, without extra spaces.</summary>
    public override string ToString() => (BeforeArguments + Arguments).TrimEnd();
}
