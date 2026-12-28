using Cove.UI.Kit;

namespace Cove.UI.Menu;

/// <summary>
/// The icon beside each command in the command bar. Listed here because a command has no icon of its
/// own (<see cref="Core.Contracts.ICoveCommand"/>); one that isn't listed gets the general command icon.
/// </summary>
public static class CommandGlyphs
{
    /// <summary>The icon for the command with this name.</summary>
    public static string For(string commandName) => commandName switch
    {
        "cancel" => Glyphs.Close,
        "compress" => Glyphs.Compress,
        "convert" => Glyphs.Convert,
        "text" => Glyphs.CopyText,
        "upload" => Glyphs.Upload,
        "shelf" => Glyphs.Shelf,
        "play" => Glyphs.Play,
        "pause" => Glyphs.Pause,
        "next" => Glyphs.Next,
        "previous" => Glyphs.Previous,
        "vol" => Glyphs.Volume,
        "mute" => Glyphs.Mute,
        "unmute" => Glyphs.Microphone,
        "timer" or "pomodoro" => Glyphs.Stopwatch,
        _ => Glyphs.CommandPrompt,
    };
}
