using System.IO;
using Cove.Files.Sources;

namespace Cove.Tests.Files.Sources;

public sealed class DroppedFilesTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "cove-drop-" + Guid.NewGuid().ToString("N"));

    public DroppedFilesTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        // Hidden and System don't stop a delete; read-only would, and no test makes read-only files.
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void Expand_AddsEveryFileInADroppedFolder()
    {
        var photos = Folder("Photos");
        for (var i = 1; i <= 10; i++)
        {
            File(photos, $"IMG_{i:00}.jpg");
        }

        var files = DroppedFiles.Expand([photos], includeSubfolders: false);

        Assert.Equal(10, files.Count);
    }

    [Fact]
    public void Expand_SortsAFoldersFilesByName()
    {
        var folder = Folder("Mixed");
        var c = File(folder, "c.png");
        var a = File(folder, "A.jpg");
        var b = File(folder, "b.heic");

        Assert.Equal([a, b, c], DroppedFiles.Expand([folder], includeSubfolders: false));
    }

    [Fact]
    public void Expand_LeavesOutSubfolders_WhenTheSettingIsOff()
    {
        var folder = Folder("Trip");
        var top = File(folder, "top.jpg");
        File(Folder(@"Trip\Day 1"), "inner.jpg");

        Assert.Equal([top], DroppedFiles.Expand([folder], includeSubfolders: false));
    }

    [Fact]
    public void Expand_IncludesSubfolders_InNameOrder_WhenTheSettingIsOn()
    {
        var folder = Folder("Trip");
        var top = File(folder, "top.jpg");
        var day2 = File(Folder(@"Trip\Day 2"), "b.jpg");
        var day1 = File(Folder(@"Trip\Day 1"), "a.jpg");
        var deep = File(Folder(@"Trip\Day 1\Evening"), "c.jpg");

        Assert.Equal([top, day1, deep, day2], DroppedFiles.Expand([folder], includeSubfolders: true));
    }

    [Fact]
    public void Expand_SkipsShortcutsAndHiddenOrSystemFiles()
    {
        var folder = Folder("Desk");
        var photo = File(folder, "photo.jpg");
        File(folder, "Notes.lnk");
        File(folder, "Website.URL");
        System.IO.File.SetAttributes(File(folder, "secret.txt"), FileAttributes.Hidden);
        System.IO.File.SetAttributes(File(folder, "desktop.ini"), FileAttributes.Hidden | FileAttributes.System);
        System.IO.File.SetAttributes(File(folder, "system.dat"), FileAttributes.System);

        Assert.Equal([photo], DroppedFiles.Expand([folder], includeSubfolders: false));
    }

    [Fact]
    public void Expand_SkipsADroppedShortcut()
    {
        var shortcut = File(_root, "Report.lnk");

        Assert.Empty(DroppedFiles.Expand([shortcut], includeSubfolders: false));
    }

    [Fact]
    public void Expand_SkipsHiddenSubfolders()
    {
        var folder = Folder("Project");
        var hidden = Folder(@"Project\.cache");
        new DirectoryInfo(hidden).Attributes |= FileAttributes.Hidden;
        File(hidden, "junk.bin");
        var kept = File(Folder(@"Project\Assets"), "logo.png");

        Assert.Equal([kept], DroppedFiles.Expand([folder], includeSubfolders: true));
    }

    [Fact]
    public void Expand_KeepsDropOrder_ForAMixOfFilesAndFolders_AndListsEachFileOnce()
    {
        var loose = File(_root, "loose.mp4");
        var folder = Folder("Album");
        var inside = File(folder, "song.mp3");

        var files = DroppedFiles.Expand([loose, folder, inside, loose.ToUpperInvariant()], includeSubfolders: false);

        Assert.Equal([loose, inside], files);
    }

    [Fact]
    public void Expand_IgnoresPathsThatNoLongerExist()
    {
        var kept = File(_root, "kept.jpg");

        var files = DroppedFiles.Expand([Path.Combine(_root, "gone.jpg"), Path.Combine(_root, "Gone folder"), "", kept], includeSubfolders: false);

        Assert.Equal([kept], files);
    }

    [Fact]
    public void Expand_StopsAtTheLimit()
    {
        var folder = Folder("Huge");
        for (var i = 0; i < DroppedFiles.MaxFiles + 5; i++)
        {
            File(folder, $"f{i:0000}.txt");
        }

        Assert.Equal(DroppedFiles.MaxFiles, DroppedFiles.Expand([folder], includeSubfolders: false).Count);
    }

    private string Folder(string relative)
    {
        var path = Path.Combine(_root, relative);
        Directory.CreateDirectory(path);
        return path;
    }

    private static string File(string folder, string name)
    {
        var path = Path.Combine(folder, name);
        System.IO.File.WriteAllBytes(path, []);
        return path;
    }
}
