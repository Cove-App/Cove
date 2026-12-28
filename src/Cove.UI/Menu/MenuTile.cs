namespace Cove.UI.Menu;

/// <summary>One tile in the Cove key Menu.</summary>
/// <param name="Label">The word under the icon, also what screen readers say.</param>
/// <param name="Glyph">The icon, from <see cref="Kit.Glyphs"/>.</param>
/// <param name="KeyTip">The key that presses it: "D", or "/".</param>
/// <param name="PanelId">The panel it opens, or null while nothing is behind it yet: it's greyed out.</param>
public sealed record MenuTile(string Label, string Glyph, string KeyTip, string? PanelId);
