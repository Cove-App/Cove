namespace Cove.UI.Pill;

/// <summary>
/// What the pill is showing. Sizes are in CLAUDE.md 9.5; Peek is added by its own card (C-13).
/// </summary>
public enum PillState
{
    /// <summary>Nothing on screen.</summary>
    Hidden,

    /// <summary>A one-line event, shown without taking focus.</summary>
    Alert,

    /// <summary>How far running work is, shown without taking focus until the work ends.</summary>
    Progress,

    /// <summary>The Cove key Menu: a tile and a letter for each panel, with keyboard focus until it closes.</summary>
    Menu,

    /// <summary>A module's panel, with keyboard focus until it closes.</summary>
    Panel,
}
