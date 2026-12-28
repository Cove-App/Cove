using Windows.Win32;

namespace Cove.UI.Pill;

/// <summary>
/// Lets a second copy of Cove pass on its right to take keyboard focus. Windows gives that right to the
/// app the user just started, not to the copy that's already running, whose Menu would open without focus.
/// </summary>
public static class FocusPermission
{
    // ASFW_ANY: any app. It lasts until the user's next key press or click.
    private const uint AnyApp = uint.MaxValue;

    /// <summary>
    /// Lets the next app that asks take focus. Fails quietly if this app may not take focus itself (see
    /// AllowSetForegroundWindow in Microsoft's docs).
    /// </summary>
    /// <returns>False if Windows refused.</returns>
    public static bool PassOn() => PInvoke.AllowSetForegroundWindow(AnyApp);
}
