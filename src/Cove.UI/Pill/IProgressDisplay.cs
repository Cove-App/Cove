namespace Cove.UI.Pill;

/// <summary>
/// What running work needs from the pill. <see cref="PillController"/> implements it; tests use a fake.
/// </summary>
public interface IProgressDisplay
{
    /// <summary>
    /// Shows <paramref name="progress"/> without taking focus, until <see cref="HideProgress"/>. While an
    /// alert or a panel is showing, it appears once that's gone.
    /// </summary>
    void ShowProgress(PillProgress progress);

    /// <summary>The work ended. An alert saying how it went can already be showing in its place.</summary>
    void HideProgress();
}
