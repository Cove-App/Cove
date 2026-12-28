using System.Windows.Automation.Peers;
using Cove.Tests.TestSupport;
using Cove.UI.Kit;

namespace Cove.Tests.UI.Kit;

/// <summary>What <see cref="ListRow"/> and <see cref="FileRow"/> tell a screen reader.</summary>
public sealed class RowTests
{
    [Fact]
    public void FileRow_NamesItsRemoveButtonAfterTheFile()
    {
        StaThread.Run(() =>
        {
            var row = new FileRow { FileName = "IMG_2041.heic", Details = "3.2 MB" };

            Assert.Equal("Remove IMG_2041.heic", row.RemoveLabel);
            Assert.Equal("IMG_2041.heic, 3.2 MB", row.Summary);
            Assert.Equal(Glyphs.Picture, row.Glyph);
        });
    }

    [Fact]
    public void FileRow_WithoutDetails_IsJustTheName()
    {
        StaThread.Run(() => Assert.Equal("clip.mp4", new FileRow { FileName = "clip.mp4" }.Summary));
    }

    [Theory]
    [InlineData("", "Focus session")]
    [InlineData("5 min break after", "Focus session, 5 min break after")]
    public void ListRow_IsNamedAfterItsText(string subtitle, string expected)
    {
        StaThread.Run(() =>
        {
            var row = new ListRow { Title = "Focus session", Subtitle = subtitle };

            Assert.Equal(expected, UIElementAutomationPeer.CreatePeerForElement(row).GetName());
        });
    }
}
