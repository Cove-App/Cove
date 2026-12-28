using System.Windows;
using Cove.SystemModules.Settings;

namespace Cove.Tests.SystemModules.Settings;

public sealed class WindowPlacementTests
{
    private static readonly Rect Screen = new(0, 0, 1920, 1080);

    [Fact]
    public void NothingSaved_GivesNoPlace()
    {
        Assert.Null(WindowPlacement.Restore(new WindowPlacementSettings(), Screen));
    }

    [Fact]
    public void APlaceOnScreen_IsKept()
    {
        Assert.Equal(new Rect(100, 50, 800, 560), Restore(100, 50, 800, 560));
    }

    [Fact]
    public void APlaceOnAMonitorThatIsGone_IsMovedBackOn()
    {
        Assert.Equal(new Rect(1120, 0, 800, 560), Restore(2500, -300, 800, 560));
    }

    [Fact]
    public void AWindowBiggerThanTheScreen_IsShrunk()
    {
        Assert.Equal(new Rect(0, 0, 1920, 1080), Restore(10, 10, 3000, 2000));
    }

    private static Rect? Restore(double left, double top, double width, double height) => WindowPlacement.Restore(
        new WindowPlacementSettings { Left = left, Top = top, Width = width, Height = height }, Screen);
}
