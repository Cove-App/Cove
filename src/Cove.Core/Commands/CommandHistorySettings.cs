namespace Cove.Core.Commands;

/// <summary>The commands the user ran lately, saved under <see cref="SectionId"/> by <see cref="CommandHistory"/>.</summary>
public sealed class CommandHistorySettings
{
    /// <summary>The settings section they're saved under.</summary>
    public const string SectionId = "commands";

    /// <summary>The commands as they were typed, newest first.</summary>
    public List<string> Recent { get; set; } = new();
}
