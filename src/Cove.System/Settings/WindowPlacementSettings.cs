namespace Cove.SystemModules.Settings;

/// <summary>Where the Settings window was last, in logical pixels. Empty until it has been closed once.</summary>
public sealed class WindowPlacementSettings
{
    /// <summary>The settings section these are saved under.</summary>
    public const string SectionId = "settings-window";

    public double? Left { get; set; }

    public double? Top { get; set; }

    public double? Width { get; set; }

    public double? Height { get; set; }

    public bool Maximized { get; set; }
}
