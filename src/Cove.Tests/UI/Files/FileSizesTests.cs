using System.Globalization;
using System.IO;
using Cove.UI.Files;

namespace Cove.Tests.UI.Files;

public sealed class FileSizesTests
{
    // Sizes follow the PC's regional settings; the tests expect a decimal point.
    public FileSizesTests() => CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

    [Theory]
    [InlineData(0, "0 bytes")]
    [InlineData(1023, "1023 bytes")]
    [InlineData(49_152, "48 KB")]
    [InlineData(1_048_570, "1.0 MB")] // not "1024 KB"
    [InlineData(3_355_443, "3.2 MB")]
    [InlineData(1_610_612_736, "1.5 GB")]
    public void Format_ReadsLikeFileExplorer(double bytes, string expected)
    {
        Assert.Equal(expected, FileSizes.Format(bytes));
    }

    [Fact]
    public void Format_UsesTheUsersDecimalSign()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");

        Assert.Equal("3,2 MB", FileSizes.Format(3_355_443));
    }

    [Fact]
    public void Read_ReturnsTheSize()
    {
        var path = typeof(FileSizesTests).Assembly.Location;

        Assert.Equal(new FileInfo(path).Length, FileSizes.Read(path));
    }

    [Fact]
    public void Read_IsNull_ForAFileThatIsNotThere()
    {
        Assert.Null(FileSizes.Read(Path.Combine(AppContext.BaseDirectory, "no-such-file.heic")));
    }
}
