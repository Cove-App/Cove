using Cove.Core.Contracts;
using Cove.UI.Menu;

namespace Cove.UI.Pill;

/// <summary>
/// What <see cref="PillController"/> needs from the pill's window. <see cref="PillWindow"/> implements
/// it; tests use a fake, so the rules for states and focus can be checked without a real window.
/// </summary>
public interface IPillView
{
    /// <summary>
    /// Esc was pressed in the Menu or the command bar, or in a panel that didn't use it, so it was on its first step
    /// (CLAUDE.md 9.5: Esc goes to the panel first).
    /// </summary>
    event EventHandler? EscapePressed;

    /// <summary>The panel asked to close, from its close button (<see cref="Kit.PanelCommands.Close"/>).</summary>
    event EventHandler? CloseRequested;

    /// <summary>
    /// The pill lost focus to another window (a click elsewhere, Alt+Tab) while in a state that
    /// takes focus. Windows may still be switching, so don't ask which window has focus yet.
    /// </summary>
    event EventHandler? ClickedOutside;

    /// <summary>
    /// The user clicked the pill while another window had focus. That window still has it; in a
    /// state that takes focus, the pill gets it next.
    /// </summary>
    event EventHandler? ClickedWhileUnfocused;

    /// <summary>The user chose a tile in the Menu, by key or by click. Carries the panel's id.</summary>
    event EventHandler<string>? MenuPanelChosen;

    /// <summary>The user clicked the button on the alert that's showing.</summary>
    event EventHandler<CoveAction>? AlertActionClicked;

    /// <summary>
    /// The mouse moved onto the alert that's showing (true) or left it (false). A mouse that was already
    /// there when the alert appeared counts only once it moves.
    /// </summary>
    event EventHandler<bool>? AlertHoverChanged;

    /// <summary>Whether the pill has keyboard focus right now.</summary>
    bool HasFocus { get; }

    /// <summary>The window that has keyboard focus right now, or 0 if none.</summary>
    nint GetForegroundWindow();

    /// <summary>
    /// Shows an alert without taking focus: its icon, its one-line message and its first button
    /// (the design allows one, SPEC.md §7).
    /// </summary>
    void ShowAlert(CoveEvent alert);

    /// <summary>
    /// Shows how far running work is, without taking focus. The pill follows
    /// <paramref name="progress"/> as it changes.
    /// </summary>
    void ShowProgress(PillProgress progress);

    /// <summary>Shows the Cove key Menu with these tiles and gives it keyboard focus.</summary>
    void ShowMenu(IReadOnlyList<MenuTile> tiles);

    /// <summary>Shows the command bar in place of the Menu's tiles, with keyboard focus in its field.</summary>
    void ShowCommandBar(CommandBarViewModel commandBar);

    /// <summary>
    /// Shows a panel's view and gives it keyboard focus. <paramref name="title"/> is the name
    /// screen readers announce; each panel draws its own header.
    /// </summary>
    /// <returns>False if <paramref name="view"/> isn't something the window can show.</returns>
    bool ShowPanel(string title, object view);

    /// <summary>Hides the pill.</summary>
    void Hide();

    /// <summary>
    /// Gives keyboard focus back to <paramref name="window"/>. Does nothing if it has closed, or
    /// closed to the tray.
    /// </summary>
    void ReturnFocus(nint window);
}
