namespace Cove.Files.Sources;

/// <summary>
/// Reads what the user has selected in an Explorer window or on the desktop, for
/// <see cref="CurrentFileSource"/>. <see cref="ShellExplorerSelection"/> asks the real Windows Shell;
/// tests use a fake.
/// </summary>
public interface IExplorerSelection
{
    /// <summary>
    /// The paths of the items selected in <paramref name="window"/>, in Explorer's order, or an empty
    /// list if the window isn't an Explorer window or the desktop.
    /// </summary>
    /// <remarks>
    /// Paths are as the Shell reports them: they can be folders, or not files at all (such as
    /// "This PC"). <see cref="CurrentFileSource"/> filters them.
    /// </remarks>
    /// <param name="window">The handle of the window that was in front when the shortcut was pressed.</param>
    /// <exception cref="System.Runtime.InteropServices.COMException">The Shell failed, for example because Explorer is restarting.</exception>
    IReadOnlyList<string> GetSelectedPaths(nint window);
}
