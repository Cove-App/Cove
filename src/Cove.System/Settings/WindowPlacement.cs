using System.Windows;

namespace Cove.SystemModules.Settings;

/// <summary>Decides where to put a window from where it was last.</summary>
public static class WindowPlacement
{
    /// <summary>
    /// The saved place, moved and shrunk as needed to fit on <paramref name="screen"/> (all monitors
    /// together), for example after a monitor was unplugged. Null if nothing usable was saved.
    /// </summary>
    public static Rect? Restore(WindowPlacementSettings saved, Rect screen)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved is not { Left: { } left, Top: { } top, Width: > 0 and { } width, Height: > 0 and { } height })
        {
            return null;
        }

        width = Math.Min(width, screen.Width);
        height = Math.Min(height, screen.Height);
        return new Rect(
            Math.Clamp(left, screen.Left, screen.Right - width),
            Math.Clamp(top, screen.Top, screen.Bottom - height),
            width,
            height);
    }
}
