using Cove.Core.Contracts;

namespace Cove.UI.Kit.Gallery;

/// <summary>
/// The hidden "kit" panel: every control in the UI kit, and two sample panels built from them, for
/// teammates to copy from (KitPanelView.xaml). Debug builds open it with Ctrl+Alt+Shift+P; it's never
/// in the Menu.
/// </summary>
public sealed class KitPanel : IPanel
{
    /// <summary>The panel's id, for <see cref="IPanelHost.OpenPanel"/>.</summary>
    public const string PanelId = "kit";

    public string Id => PanelId;

    public string Title => "UI kit";

    public char MenuLetter => 'K';

    // Stays open while you look at the design or your editor next to it.
    public bool ClosesOnOutsideClick => false;

    public object CreateView() => new KitPanelView { DataContext = new KitPanelViewModel() };

    public void OnOpened(object? parameter)
    {
    }

    public void OnClosed()
    {
    }
}
