using Cove.Core.Contracts;
using Cove.UI.Kit;

namespace Cove.UI.Menu;

/// <summary>
/// Works out the Menu's tiles from the panels that exist. The design's seven always show, in its order
/// (SPEC.md §6), and one lights up by itself once a panel has its letter. A panel with any other letter
/// gets a tile after them.
/// </summary>
/// <remarks>
/// Icons and short names are listed here because <see cref="IPanel"/> has no icon, and its title can be
/// too long for a tile.
/// </remarks>
public static class MenuTiles
{
    // TODO(S-08): "," opens the Settings window. TODO(C-14): "/" starts the command bar.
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
    public static IReadOnlyList<MenuTile> For(IEnumerable<IPanel> panels)
    {
        ArgumentNullException.ThrowIfNull(panels);

        var others = panels.ToList();
        var tiles = new List<MenuTile>();
        foreach (var (letter, label, glyph) in Design)
        {
            var panel = others.Find(candidate => char.ToUpperInvariant(candidate.MenuLetter) == letter);
            if (panel is not null)
            {
                others.Remove(panel);
            }

            tiles.Add(new MenuTile(label, glyph, letter.ToString(), panel?.Id));
        }

        tiles.AddRange(others.Select(panel => new MenuTile(
            panel.Title, Glyphs.OtherPanel, char.ToUpperInvariant(panel.MenuLetter).ToString(), panel.Id)));
        return tiles;
    }
}
