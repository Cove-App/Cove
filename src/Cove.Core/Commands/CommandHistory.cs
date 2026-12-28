using Cove.Core.Contracts;

namespace Cove.Core.Commands;

/// <summary>
/// The commands the user ran lately, for the command bar's "Recent" list and its Up key. Kept in Cove's
/// settings file, so they're still there after a restart (Lead, 2026-12-28).
/// </summary>
/// <remarks>Only add what was typed: speech is never stored (CLAUDE.md 14.2).</remarks>
public sealed class CommandHistory(ISettingsStore settings)
{
    /// <summary>How many commands are kept (card C-14).</summary>
    public const int Capacity = 20;

    /// <summary>The commands, newest first, each one once.</summary>
    public IReadOnlyList<string> Recent =>
        // The settings file can be edited by hand, so the list may be missing, too long or have gaps.
        (settings.Get<CommandHistorySettings>(CommandHistorySettings.SectionId).Recent ?? [])
            .Where(text => !string.IsNullOrWhiteSpace(text))
            .Take(Capacity)
            .ToList();

    /// <summary>Puts a command first. One that was already there moves up instead of showing twice.</summary>
    public void Add(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        var tidied = CommandLine.Parse(text).ToString();
        var others = Recent.Where(other => !other.Equals(tidied, StringComparison.OrdinalIgnoreCase));
        settings.Save(
            CommandHistorySettings.SectionId,
            new CommandHistorySettings { Recent = others.Prepend(tidied).Take(Capacity).ToList() });
    }
}
