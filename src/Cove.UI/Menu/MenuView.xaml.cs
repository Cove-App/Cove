using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Cove.UI.Kit;

namespace Cove.UI.Menu;

/// <summary>The Menu's view: one <see cref="KeyTipTile"/> for each <see cref="MenuTile"/>.</summary>
public sealed partial class MenuView : UserControl
{
    // Ctrl+Alt+Space opens the Menu. If Space is let go last, Windows repeats it as an ordinary Space,
    // which would press the tile that has focus. So Space does nothing until it has been let go.
    private bool _ignoreSpace;

    /// <param name="tiles">The tiles, in order. One without a panel is greyed out.</param>
    /// <param name="spaceIsDown">Whether Space is held down as the Menu opens.</param>
    public MenuView(IReadOnlyList<MenuTile> tiles, bool spaceIsDown)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        _ignoreSpace = spaceIsDown;
        InitializeComponent();

        var style = (Style)FindResource("MenuTileStyle");
        foreach (var tile in tiles)
        {
            var button = new KeyTipTile
            {
                Label = tile.Label,
                Glyph = tile.Glyph,
                KeyTip = tile.KeyTip,
                IsEnabled = tile.PanelId is not null,
                Style = style,
            };
            if (tile.PanelId is { } panelId)
            {
                button.Click += (_, _) => PanelChosen?.Invoke(this, panelId);
            }

            Strip.Items.Add(button);
        }
    }

    /// <summary>The user pressed a tile, by key or by click. Carries the panel's id.</summary>
    public event EventHandler<string>? PanelChosen;

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (_ignoreSpace && IsSpace(e))
        {
            e.Handled = true;
        }
    }

    protected override void OnPreviewKeyUp(KeyEventArgs e)
    {
        base.OnPreviewKeyUp(e);
        if (IsSpace(e))
        {
            _ignoreSpace = false;
        }
    }

    // While Alt is down, WPF reports the key as SystemKey instead.
    private static bool IsSpace(KeyEventArgs e) => (e.Key == Key.System ? e.SystemKey : e.Key) == Key.Space;
}
