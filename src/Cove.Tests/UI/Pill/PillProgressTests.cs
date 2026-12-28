using Cove.UI.Pill;

namespace Cove.Tests.UI.Pill;

public sealed class PillProgressTests
{
    [Theory]
    [InlineData(0, null, "0%")]
    [InlineData(48.9, 20.0, "48% · 20 s")]
    [InlineData(99.9, 0.0, "99% · 1 s")]
    [InlineData(100, null, "100%")]
    [InlineData(12, 59.0, "12% · 59 s")]
    [InlineData(12, 59.5, "12% · 1 min")]
    [InlineData(12, 61.0, "12% · 2 min")]
    [InlineData(1, 3600.0, "1% · 1 h 0 min")]
    [InlineData(1, 3900.0, "1% · 1 h 5 min")]
    public void Detail_ShowsThePercent_AndTheTimeLeftWhenKnown(double percent, double? secondsLeft, string expected)
    {
        var progress = new PillProgress(() => { })
        {
            Percent = percent,
            TimeLeft = secondsLeft is { } seconds ? TimeSpan.FromSeconds(seconds) : null,
        };

        Assert.Equal(expected, progress.Detail);
    }

    [Fact]
    public void Detail_IsAnnounced_WhenThePercentOrTheTimeLeftChanges()
    {
        var progress = new PillProgress(() => { });
        var changes = 0;
        progress.PropertyChanged += (_, e) => changes += e.PropertyName == nameof(PillProgress.Detail) ? 1 : 0;

        progress.Percent = 10;
        progress.TimeLeft = TimeSpan.FromSeconds(5);

        Assert.Equal(2, changes);
    }

    [Fact]
    public void Cancel_WorksOnce_ThenGreysOut()
    {
        var cancels = 0;
        var progress = new PillProgress(() => cancels++);
        Assert.True(progress.CancelCommand.CanExecute(null));

        progress.CancelCommand.Execute(null);

        Assert.Equal(1, cancels);
        Assert.False(progress.CancelCommand.CanExecute(null));
    }
}
