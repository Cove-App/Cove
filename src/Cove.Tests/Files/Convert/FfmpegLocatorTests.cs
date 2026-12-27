using System.IO;
using Cove.Files.Convert;

namespace Cove.Tests.Files.Convert;

public sealed class FfmpegLocatorTests
{
    [Fact]
    public void AnInstalledCove_FindsTheCopyNextToIt()
    {
        var disk = Disk(@"C:\Program Files\Cove\tools\ffmpeg");

        Assert.Equal(@"C:\Program Files\Cove\tools\ffmpeg", FfmpegLocator.Find(@"C:\Program Files\Cove\", disk.Contains));
    }

    [Fact]
    public void ADevelopmentBuild_FindsTheReposCopy_AboveItsBuildFolder()
    {
        var disk = Disk(@"C:\Code\Cove\tools\ffmpeg");

        Assert.Equal(@"C:\Code\Cove\tools\ffmpeg", FfmpegLocator.Find(@"C:\Code\Cove\src\Cove.App\bin\Debug\net10.0", disk.Contains));
    }

    [Fact]
    public void AFolderWithOnlyFfmpeg_IsNotEnough()
    {
        var disk = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { @"C:\Code\Cove\tools\ffmpeg\ffmpeg.exe" };

        Assert.Null(FfmpegLocator.Find(@"C:\Code\Cove\src", disk.Contains));
    }

    [Fact]
    public void NoCopyAnywhere_GivesNull() => Assert.Null(FfmpegLocator.Find(@"C:\Code\Cove\src", _ => false));

    private static HashSet<string> Disk(string folder) => new(StringComparer.OrdinalIgnoreCase)
    {
        Path.Combine(folder, FfmpegLocator.FfmpegFile),
        Path.Combine(folder, FfmpegLocator.FfprobeFile),
    };
}
