using System.Windows.Automation;
using Cove.UI.Kit;

namespace Cove.Tests.UI.Kit;

public sealed class IconButtonTests
{
    [Fact]
    public void Label_BecomesTheScreenReaderNameAndTheTooltip()
    {
        var result = Read(button => button.Label = "Pause");

        Assert.Equal(("Pause", "Pause"), result);
    }

    [Fact]
    public void ChangingTheLabel_ChangesBoth()
    {
        var result = Read(button =>
        {
            button.Label = "Pause";
            button.Label = "Play";
        });

        Assert.Equal(("Play", "Play"), result);
    }

    [Fact]
    public void ClearingTheLabel_LeavesNoEmptyTooltip()
    {
        var result = Read(button =>
        {
            button.Label = "Pause";
            button.Label = string.Empty;
        });

        Assert.Equal((string.Empty, null), result);
    }

    // WPF elements can only be created on an STA thread, and xUnit runs tests on MTA threads.
    private static (string Name, object? Tooltip) Read(Action<IconButton> arrange)
    {
        var result = (Name: string.Empty, Tooltip: (object?)null);
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var button = new IconButton { Glyph = Glyphs.Pause };
                arrange(button);
                result = (AutomationProperties.GetName(button), button.ToolTip);
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(failure);
        return result;
    }
}
