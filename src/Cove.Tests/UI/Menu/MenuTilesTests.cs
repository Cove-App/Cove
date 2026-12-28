using Cove.Core.Contracts;
using Cove.UI.Kit;
using Cove.UI.Menu;

namespace Cove.Tests.UI.Menu;

public sealed class MenuTilesTests
{
    [Fact]
    public void WithNoPanels_TheDesignsSevenShow_AllGreyedOutButSettingsAndType()
    {
        var tiles = MenuTiles.For([], _ => true);

        Assert.Equal(
            new[] { "Files D", "Media M", "Timer T", "Shelf S", "Mic A", "Settings ,", "Type /" },
            tiles.Select(tile => $"{tile.Label} {tile.KeyTip}"));
        Assert.Equal(new[] { MenuTiles.SettingsId, MenuTiles.CommandBarId }, tiles.Select(tile => tile.PanelId).OfType<string>());
    }

    [Fact]
    public void APanel_LightsUpTheTileWithItsLetter_WhichKeepsItsShortName()
    {
        // S-05's panel: no change to the Menu needed.
        var tiles = MenuTiles.For([new Panel("media", "Now Playing", 'm'), new Panel("files", "Files", 'D')], _ => true);

        Assert.Equal(7, tiles.Count);
        Assert.Equal(new[] { "files", "media", "settings", "commands" }, tiles.Select(tile => tile.PanelId).OfType<string>());
        Assert.Equal(("Media", "M"), (tiles[1].Label, tiles[1].KeyTip));
    }

    [Fact]
    public void PanelsWithOtherLetters_GetATileAfterTheSeven_WithTheirOwnTitle()
    {
        var tiles = MenuTiles.For([new Panel("kit", "UI kit", 'k'), new Panel("files", "Files", 'D'), new Panel("jobs", "Jobs", 'J')], _ => true);

        Assert.Equal(9, tiles.Count);
        Assert.Equal(new MenuTile("UI kit", Glyphs.OtherPanel, "K", "kit"), tiles[7]);
        Assert.Equal(new MenuTile("Jobs", Glyphs.OtherPanel, "J", "jobs"), tiles[8]);
    }

    [Fact]
    public void ASwitchedOffPanel_HasNoTile_WhileOnesNotBuiltYetStayGrey()
    {
        IPanel[] panels = [new Panel("files", "Files", 'D'), new Panel("media", "Now Playing", 'M'), new Panel("jobs", "Jobs", 'J')];

        var tiles = MenuTiles.For(panels, panel => panel.Id == "media");

        Assert.Equal(
            new[] { "Media media", "Timer ", "Shelf ", "Mic ", "Settings settings", "Type commands" },
            tiles.Select(tile => $"{tile.Label} {tile.PanelId}"));
    }

    private sealed record Panel(string Id, string Title, char MenuLetter) : IPanel
    {
        public object CreateView() => new();

        public void OnOpened(object? parameter)
        {
        }

        public void OnClosed()
        {
        }
    }
}
