using Cove.SystemModules.Media;

namespace Cove.Tests.SystemModules.Media;

public sealed class MediaTimelineTests
{
    private static readonly DateTimeOffset Reported = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void WhilePaused_ThePositionStaysWhereItWas()
    {
        var timeline = Timeline(position: 60, isPlaying: false);

        Assert.Equal(TimeSpan.FromSeconds(60), timeline.PositionAt(Reported.AddSeconds(30)));
    }

    [Fact]
    public void WhilePlaying_TheTimeSinceTheLastReportIsAdded()
    {
        var timeline = Timeline(position: 60, isPlaying: true);

        Assert.Equal(TimeSpan.FromSeconds(90), timeline.PositionAt(Reported.AddSeconds(30)));
    }

    [Fact]
    public void AtDoubleSpeed_ThePositionMovesTwiceAsFast()
    {
        var timeline = Timeline(position: 60, isPlaying: true) with { Rate = 2 };

        Assert.Equal(TimeSpan.FromSeconds(80), timeline.PositionAt(Reported.AddSeconds(10)));
    }

    [Fact]
    public void ThePositionNeverPassesTheEnd()
    {
        var timeline = Timeline(position: 170, isPlaying: true);

        Assert.Equal(TimeSpan.FromSeconds(180), timeline.PositionAt(Reported.AddSeconds(30)));
    }

    [Fact]
    public void WithNoKnownLength_ThePositionKeepsMoving()
    {
        var timeline = Timeline(position: 170, isPlaying: true) with { Duration = TimeSpan.Zero };

        Assert.Equal(TimeSpan.FromSeconds(200), timeline.PositionAt(Reported.AddSeconds(30)));
    }

    [Fact]
    public void AReportTimeThatWasNeverSet_IsIgnored()
    {
        var timeline = Timeline(position: 60, isPlaying: true) with { UpdatedAt = default };

        Assert.Equal(TimeSpan.FromSeconds(60), timeline.PositionAt(Reported));
    }

    [Fact]
    public void AClockBehindTheReport_DoesNotMoveThePositionBack()
    {
        var timeline = Timeline(position: 60, isPlaying: true);

        Assert.Equal(TimeSpan.FromSeconds(60), timeline.PositionAt(Reported.AddSeconds(-5)));
    }

    // A three-minute song.
    private static MediaTimeline Timeline(int position, bool isPlaying) => new(
        TimeSpan.FromSeconds(position), TimeSpan.FromSeconds(180), CanSeek: true, isPlaying, Reported);
}
