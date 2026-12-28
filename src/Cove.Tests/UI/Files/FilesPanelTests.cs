using System.Windows;
using System.Windows.Threading;
using Cove.Core.Contracts;
using Cove.Tests.TestSupport;
using Cove.UI.Files;

namespace Cove.Tests.UI.Files;

/// <summary>What Files opens with after a trip through the Menu.</summary>
public sealed class FilesPanelTests
{
    private const string Photo = @"C:\Photos\IMG_2041.heic";
    private const string Clip = @"C:\Videos\clip.mp4";
    private const string Selected = @"C:\Desktop\selected.png";

    [Fact]
    public void OpenWithFiles_TheMenuBringsBackTheSameList_WithoutReadingExplorer() => Run(() =>
    {
        var explorer = new Explorer();
        var panel = NewPanel();
        var list = Open(panel, new[] { Photo, @"C:\Photos\removed.png", Clip });
        list.RemoveFileCommand.Execute(list.Files[1]);

        var forMenu = panel.FilesForMenu(explorer);
        panel.OnClosed(); // the Menu takes the panel's place
        list = Open(panel, forMenu);

        Assert.Equal(new[] { Photo, Clip }, list.Files.Select(file => file.FullPath));
        Assert.Equal(0, explorer.Reads);
    });

    [Fact]
    public void NotOpen_TheMenuUsesTheExplorerSelection() => Run(() =>
    {
        var explorer = new Explorer();
        var panel = NewPanel();

        Assert.Equal(new[] { Selected }, panel.FilesForMenu(explorer));

        // Nor does a list from an earlier opening count.
        Open(panel, new[] { Photo });
        panel.OnClosed();

        Assert.Equal(new[] { Selected }, panel.FilesForMenu(explorer));
        Assert.Equal(2, explorer.Reads);
    });

    [Fact]
    public void OpenWithoutFiles_TheMenuUsesTheExplorerSelection() => Run(() =>
    {
        var panel = NewPanel();
        Open(panel, parameter: null);

        Assert.Equal(new[] { Selected }, panel.FilesForMenu(new Explorer()));
    });

    [Fact]
    public void ExplorerLeftOut_TheMenuStillKeepsAnOpenList() => Run(() =>
    {
        var panel = NewPanel();
        Assert.Empty(panel.FilesForMenu(selection: null));

        Open(panel, new[] { Photo });

        Assert.Equal(new[] { Photo }, panel.FilesForMenu(selection: null));
    });

    [Fact]
    public void OpenWithARequest_LoadsTheFiles_WithTheActionPicked() => Run(() =>
    {
        var list = Open(NewPanel(), new FilesPanelRequest(JobKind.Convert, [Photo]));

        Assert.Equal(new[] { Photo }, list.Files.Select(file => file.FullPath));
        Assert.Equal(JobKind.Convert, list.Action);
        Assert.Equal(FilesStep.Files, list.Step);
    });

    // File sizes come back on this thread's message loop, which never runs, so they stay unread.
    private static void Run(Action test) => StaThread.Run(() =>
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        test();
    });

    private static FilesPanel NewPanel() => new(_ => { }, (_, _) => true);

    private static FilesPanelViewModel Open(FilesPanel panel, object? parameter)
    {
        var view = (FrameworkElement)panel.CreateView();
        panel.OnOpened(parameter);
        return (FilesPanelViewModel)view.DataContext;
    }

    private sealed class Explorer : IFileSource
    {
        public int Reads { get; private set; }

        public IReadOnlyList<string> GetCurrentFiles()
        {
            Reads++;
            return [Selected];
        }
    }
}
