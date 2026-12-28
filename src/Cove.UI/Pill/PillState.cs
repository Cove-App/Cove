namespace Cove.UI.Pill;

/// <summary>
/// What the pill is showing. Sizes are in CLAUDE.md 9.5.
/// </summary>
public enum PillState
{
    /// <summary>Nothing on screen.</summary>
    Hidden,

    /// <summary>A one-line event, shown without taking focus.</summary>
    Alert,

    /// <summary>How far running work is, shown without taking focus until the work ends.</summary>
    Progress,

    /// <summary>
    /// The Cove key Menu, with keyboard focus until it closes: a tile and a letter for each panel, or the
    /// command bar that "/" turns it into.
    /// </summary>
    Menu,

    /// <summary>A module's panel, with keyboard focus until it closes.</summary>
    Panel,
}
