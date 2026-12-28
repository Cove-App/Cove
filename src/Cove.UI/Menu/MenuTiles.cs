using Cove.Core.Contracts;
using Cove.UI.Kit;

namespace Cove.UI.Menu;

/// <summary>
/// Works out the Menu's tiles from the panels that exist. The design's seven always show, in its order
/// (SPEC.md §6), and one lights up by itself once a panel has its letter. A panel with any other letter
/// gets a tile after them. A panel that's switched off has no tile at all: grey means "not built yet".
/// </summary>
/// <remarks>
/// Icons and short names are listed here because <see cref="IPanel"/> has no icon, and its title can be
/// too long for a tile.
/// </remarks>
public static class MenuTiles
{
    /// <summary>The panel id the "," tile carries. It opens the Settings window, which isn't a panel.</summary>
    public const string SettingsId = "settings";

    /// <summary>The panel id the "/" tile carries. It turns the Menu into the command bar.</summary>
    public const string CommandBarId = "commands";

    private static readonly (char Letter, string Label, string Glyph)[] Design =
    [
        ('D', "Files", Glyphs.Folder),
        ('M', "Media", Glyphs.MusicNote),
        ('T', "Timer", Glyphs.Stopwatch),
        ('S', "Shelf", Glyphs.Shelf),
        ('A', "Mic", Glyphs.Microphone),
        (',', "Settings", Glyphs.Settings),
        ('/', "Type", Glyphs.CommandPrompt),
    ];

    /// <summary>The tiles for these panels. Each panel needs its own letter; capitals make no difference.</summary>
    /// <param name="panels">Every panel Cove has, also those that are switched off.</param>
    /// <param name="isOn">Whether a panel's module is on.</param>
    public static IReadOnlyList<MenuTile> For(IEnumerable<IPanel> panels, Func<IPanel, bool> isOn)
    {
        ArgumentNullException.ThrowIfNull(panels);
        ArgumentNullException.ThrowIfNull(isOn);

        var others = panels.ToList();
        var tiles = new List<MenuTile>();
        foreach (var (letter, label, glyph) in Design)
        {
            var panel = others.Find(candidate => char.ToUpperInvariant(candidate.MenuLetter) == letter);
            if (panel is not null)
            {
                others.Remove(panel);
            }

            if (panel is null || isOn(panel))
            {
                tiles.Add(new MenuTile(label, glyph, letter.ToString(), panel?.Id ?? BuiltInId(letter)));
            }
        }

        tiles.AddRange(others.Where(isOn).Select(panel => new MenuTile(
            panel.Title, Glyphs.OtherPanel, char.ToUpperInvariant(panel.MenuLetter).ToString(), panel.Id)));
        return tiles;
    }

    // What a tile does without a panel; null while there's nothing behind it yet.
    private static string? BuiltInId(char letter) => letter switch
    {
        ',' => SettingsId,
        '/' => CommandBarId,
        _ => null,
    };
}
