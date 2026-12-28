using Cove.Files.Convert;

namespace Cove.Tests.Files.Convert;

public sealed class FfmpegRunnerTests
{
    private static readonly TimeSpan Minute = TimeSpan.FromMinutes(1);

    [Theory]
    [InlineData("out_time_us=0", 0)]
    [InlineData("out_time_us=15000000", 25)]
    [InlineData("out_time_us=30000000", 50)]
    public void APosition_BecomesAPercentage(string line, double expected) =>
        Assert.Equal(expected, FfmpegRunner.PercentFrom(line, Minute)!.Value, precision: 6);

    [Fact]
    public void TheEnd_StaysUnder100_UntilFfmpegHasFinished() =>
        Assert.Equal(99, FfmpegRunner.PercentFrom("out_time_us=61000000", Minute));

    [Theory]
    [InlineData("out_time_us=N/A")]
    [InlineData("out_time=00:00:15.000000")]
    [InlineData("frame=120")]
    [InlineData("progress=continue")]
    [InlineData("")]
    public void OtherLines_AreNotPositions(string line) => Assert.Null(FfmpegRunner.PercentFrom(line, Minute));

    [Fact]
    public void AZeroLengthFile_GivesNoPercentage() =>
        Assert.Null(FfmpegRunner.PercentFrom("out_time_us=1000", TimeSpan.Zero));

    [Fact]
    public void AnFfmpegError_KeepsFileNamesOutOfItsMessage_ButInItsData()
    {
        var error = new FfmpegException(1, @"C:\Videos\secret.mov: Invalid data found");

        Assert.DoesNotContain("secret", error.Message);
        Assert.Equal(@"C:\Videos\secret.mov: Invalid data found", error.Data[FfmpegException.ErrorOutputKey]);
    }
}
