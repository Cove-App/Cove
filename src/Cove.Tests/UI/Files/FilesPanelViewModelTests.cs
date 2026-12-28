using System.Globalization;
using Cove.Core.Contracts;
using Cove.Files.Convert;
using Cove.UI.Files;

namespace Cove.Tests.UI.Files;

public sealed class FilesPanelViewModelTests
{
    private const string Heic = @"C:\Photos\IMG_2041.heic";
    private const string Jpg = @"C:\Photos\IMG_2042.jpg";
    private const string Clip = @"C:\Videos\clip.mp4";
    private const string Song = @"C:\Music\song.wav";
    private const string Essay = @"C:\School\Essay.docx";

    private const long Megabyte = 1024 * 1024;

    private readonly Dictionary<string, long?> _sizes = new()
    {
        [Heic] = 3 * Megabyte,
        [Jpg] = 2 * Megabyte,
        [Clip] = 60 * Megabyte,
        [Song] = 30 * Megabyte,
        [Essay] = 48 * 1024,
    };

    private readonly List<IReadOnlyList<Job>> _runs = new();
    private readonly FilesPanelViewModel _panel;

    public FilesPanelViewModelTests()
    {
        // Sizes follow the PC's regional settings; the tests expect a decimal point.
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        _panel = new FilesPanelViewModel(_runs.Add, path => _sizes.GetValueOrDefault(path));
    }

    // ── Steps ───────────────────────────────────────────

    [Fact]
    public void WithNoFiles_AnActionLeadsToTheDropZone()
    {
        Assert.Equal((FilesStep.Actions, "Files"), (_panel.Step, _panel.Title));

        _panel.ChooseActionCommand.Execute(JobKind.Compress);

        Assert.Equal((FilesStep.DropZone, "Compress"), (_panel.Step, _panel.Title));
    }

    [Fact]
    public async Task WithFilesLoaded_AnActionSkipsTheDropZone()
    {
        await AddAsync(Heic, Jpg);
        Assert.Equal(FilesStep.Actions, _panel.Step);

        _panel.ChooseActionCommand.Execute(JobKind.Convert);

        Assert.Equal((FilesStep.Files, "Convert 2 files"), (_panel.Step, _panel.Title));
    }

    [Fact]
    public async Task DroppingFiles_ShowsThem_AndRemovingTheLastGoesBackToTheDropZone()
    {
        _panel.ChooseActionCommand.Execute(JobKind.CopyText);

        await AddAsync(Heic);
        Assert.Equal((FilesStep.Files, "Copy text from 1 file"), (_panel.Step, _panel.Title));

        _panel.RemoveFileCommand.Execute(_panel.Files[0]);
        Assert.Equal((FilesStep.DropZone, "Copy text"), (_panel.Step, _panel.Title));
    }

    [Fact]
    public async Task Back_ReturnsToTheActions_AndKeepsTheFiles()
    {
        await AddAsync(Heic);
        Assert.False(_panel.BackCommand.CanExecute(null)); // so Esc closes the panel
        _panel.ChooseActionCommand.Execute(JobKind.Convert);

        _panel.BackCommand.Execute(null);

        Assert.Equal(FilesStep.Actions, _panel.Step);
        Assert.Single(_panel.Files);
    }

    [Fact]
    public async Task ActionsThatSuitNoneOfTheFiles_AreOff()
    {
        Assert.All(Enum.GetValues<JobKind>(), action => Assert.True(_panel.ChooseActionCommand.CanExecute(action)));

        await AddAsync(Song, Essay);

        Assert.True(_panel.ChooseActionCommand.CanExecute(JobKind.Convert)); // the song
        Assert.True(_panel.ChooseActionCommand.CanExecute(JobKind.Upload));
        Assert.False(_panel.ChooseActionCommand.CanExecute(JobKind.Compress));
        Assert.False(_panel.ChooseActionCommand.CanExecute(JobKind.CopyText));
    }

    // ── Files ───────────────────────────────────────────

    [Fact]
    public async Task TheSameFile_IsAddedOnce()
    {
        await AddAsync(Heic, Heic.ToUpperInvariant());
        await AddAsync(Heic, Jpg);

        Assert.Equal(new[] { "IMG_2041.heic", "IMG_2042.jpg" }, _panel.Files.Select(file => file.Name));
    }

    [Fact]
    public async Task DroppedFolders_AreLeftOut()
    {
        var file = typeof(FilesPanelViewModelTests).Assembly.Location;

        await _panel.AddDroppedFilesCommand.ExecuteAsync(new[] { AppContext.BaseDirectory, file });

        Assert.Equal(file, Assert.Single(_panel.Files).FullPath);
    }

    [Fact]
    public async Task ADrop_IsTurnedIntoFiles_ByTheExpanderTheAppGives()
    {
        IReadOnlyList<string>? dropped = null;
        var panel = new FilesPanelViewModel(_runs.Add, path => _sizes.GetValueOrDefault(path), paths =>
        {
            dropped = paths;
            return [Heic, Jpg];
        });

        await panel.AddDroppedFilesCommand.ExecuteAsync(new[] { @"C:\Photos" });

        Assert.Equal(new[] { @"C:\Photos" }, dropped);
        Assert.Equal(new[] { "IMG_2041.heic", "IMG_2042.jpg" }, panel.Files.Select(file => file.Name));
    }

    [Fact]
    public async Task ScreenReaders_GetTheNameAndTheDetails()
    {
        await AddAsync(Heic, @"Z:\gone.heic");

        Assert.Equal(new[] { "IMG_2041.heic, 3.0 MB", "gone.heic" }, _panel.Files.Select(file => file.Description));
    }

    [Fact]
    public async Task AFileWhoseSizeCannotBeRead_StillWorks()
    {
        await AddAsync(@"Z:\gone.heic");
        _panel.ChooseActionCommand.Execute(JobKind.Compress);

        Assert.Equal(string.Empty, _panel.Files[0].Details);
        Assert.True(_panel.RunCommand.CanExecute(null));
    }

    // ── Copied files ────────────────────────────────────

    [Fact]
    public async Task CopiedFiles_AreOffered_WhileTheDropZoneShows()
    {
        var clipboard = new FakeClipboard { Files = [Heic, Jpg] };
        var panel = new FilesPanelViewModel(_runs.Add, _ => null, paths => paths, watchCopiedFiles: clipboard.Watch);
        Assert.False(clipboard.IsWatched);

        panel.ChooseActionCommand.Execute(JobKind.Convert);
        Assert.Equal((true, "Paste 2 copied files"), (panel.CanPaste, panel.PasteLabel));

        clipboard.Copy(Clip);
        Assert.Equal((true, "Paste 1 copied file"), (panel.CanPaste, panel.PasteLabel));

        clipboard.Copy();
        Assert.False(panel.CanPaste);
        Assert.False(panel.PasteCommand.CanExecute(null)); // so Ctrl+V does nothing

        clipboard.Copy(Heic);
        await panel.PasteCommand.ExecuteAsync(null);
        Assert.Equal((FilesStep.Files, Heic), (panel.Step, Assert.Single(panel.Files).FullPath));
        Assert.False(clipboard.IsWatched);
    }

    [Fact]
    public void ClosingThePanel_StopsWatchingForCopiedFiles()
    {
        var clipboard = new FakeClipboard();
        var panel = new FilesPanelViewModel(_runs.Add, watchCopiedFiles: clipboard.Watch);
        panel.ChooseActionCommand.Execute(JobKind.Convert);
        Assert.True(clipboard.IsWatched);

        panel.Dispose();

        Assert.False(clipboard.IsWatched);
    }

    [Fact]
    public async Task PastedFolders_FollowTheSameRulesAsDroppedOnes()
    {
        var clipboard = new FakeClipboard { Files = [@"C:\Photos"] };
        var panel = new FilesPanelViewModel(
            _runs.Add, _ => null, paths => paths.SequenceEqual([@"C:\Photos"]) ? [Heic, Jpg] : [], watchCopiedFiles: clipboard.Watch);
        panel.ChooseActionCommand.Execute(JobKind.Convert);

        await panel.PasteCommand.ExecuteAsync(null);

        Assert.Equal(new[] { Heic, Jpg }, panel.Files.Select(file => file.FullPath));
    }

    // ── What the file engine can do so far ──────────────

    [Fact]
    public async Task ActionsTheEngineCannotDoYet_AreOff()
    {
        var panel = PanelThatOnlyConvertsPhotos();
        Assert.Equal(new[] { JobKind.Convert }, ActionsOffered(panel));

        await panel.AddFilesCommand.ExecuteAsync(new[] { Heic, Clip });
        Assert.Equal(new[] { JobKind.Convert }, ActionsOffered(panel));
    }

    [Fact]
    public async Task FilesTheEngineCannotDoYet_SayCannotConvert_AndAreLeftOut()
    {
        var panel = PanelThatOnlyConvertsPhotos();
        await panel.AddFilesCommand.ExecuteAsync(new[] { Heic, Clip });
        panel.ChooseActionCommand.Execute(JobKind.Convert);

        Assert.Equal("Can't convert", panel.Files[1].Details);
        Assert.Equal(FileKind.Photo, Assert.Single(panel.Convert.Groups).Kind);

        panel.RunCommand.Execute(null);
        Assert.Equal(new[] { Heic }, Assert.Single(Assert.Single(_runs)).InputFiles);
    }

    // A row of grey tiles wouldn't say why.
    [Fact]
    public async Task WhenNothingWorksForAnyFile_TheActionsStayOn_AndSayWhatIsWrong()
    {
        var panel = PanelThatOnlyConvertsPhotos();
        await panel.AddFilesCommand.ExecuteAsync(new[] { Clip, Essay });
        Assert.Equal(new[] { JobKind.Convert }, ActionsOffered(panel));

        panel.ChooseActionCommand.Execute(JobKind.Convert);

        Assert.Equal("Cove can't convert these files", panel.Problem);
        Assert.False(panel.RunCommand.CanExecute(null));
    }

    // ── Convert ─────────────────────────────────────────

    [Fact]
    public async Task OneKindOfFile_GetsOneRowOfFormats()
    {
        await AddAsync(Heic);
        _panel.ChooseActionCommand.Execute(JobKind.Convert);

        Assert.Equal(new[] { "To: [JPG] PNG WebP PDF" }, Formats());
    }

    [Fact]
    public async Task MixedFiles_GetARowPerKind()
    {
        await AddAsync(Song, Clip, Heic, Essay);
        _panel.ChooseActionCommand.Execute(JobKind.Convert);

        Assert.Equal(
            new[] { "Photos to: [JPG] PNG WebP PDF", "Videos to: [WebM] GIF MP3", "Audio to: [MP3] M4A FLAC" }, Formats());
    }

    [Fact]
    public async Task AFormatAllFilesAlreadyHave_IsNotOffered()
    {
        await AddAsync(Jpg);
        _panel.ChooseActionCommand.Execute(JobKind.Convert);
        Assert.Equal(new[] { "To: [PNG] WebP PDF" }, Formats());

        await AddAsync(Heic);
        Assert.Equal(new[] { "To: [JPG] PNG WebP PDF" }, Formats());
    }

    [Fact]
    public async Task FilesAlreadyInTheFormat_AreSkipped()
    {
        await AddAsync(Heic, Jpg);
        _panel.ChooseActionCommand.Execute(JobKind.Convert);

        Assert.Equal(new[] { "3.0 MB", "Already JPG" }, Details());
        Assert.Equal(new[] { $"Convert format=jpg {Heic}" }, Run());
    }

    [Fact]
    public async Task ThePickedFormat_IsKept_WhenFilesComeAndGo()
    {
        await AddAsync(Heic);
        _panel.ChooseActionCommand.Execute(JobKind.Convert);
        Pick("PNG");

        await AddAsync(Clip);
        _panel.RemoveFileCommand.Execute(_panel.Files[1]);

        Assert.Equal(new[] { "To: JPG [PNG] WebP PDF" }, Formats());
    }

    [Fact]
    public async Task AddingAFileThatChangesNothing_KeepsTheSameButtons_SoTheyKeepFocus()
    {
        await AddAsync(Heic);
        _panel.ChooseActionCommand.Execute(JobKind.Convert);
        var before = _panel.Convert.Groups;

        await AddAsync(@"C:\Photos\IMG_2050.heic");

        Assert.Same(before, _panel.Convert.Groups);
    }

    [Fact]
    public async Task ConvertingMixedFiles_MakesAJobPerKind_AndLeavesOutTheRest()
    {
        await AddAsync(Heic, Clip, Essay);
        _panel.ChooseActionCommand.Execute(JobKind.Convert);
        Pick("GIF");

        Assert.Equal("Can't convert", Details()[2]);
        Assert.Equal(new[] { $"Convert format=jpg {Heic}", $"Convert format=gif {Clip}" }, Run());
    }

    // The panel can't choose which part yet, so it says which part it takes.
    [Fact]
    public async Task AVideoThatBecomesAGif_SaysOnlyItsStartIsUsed()
    {
        await AddAsync(Heic, Clip);
        _panel.ChooseActionCommand.Execute(JobKind.Convert);
        Assert.Equal(new[] { "3.0 MB", "60.0 MB" }, Details());

        Pick("GIF");
        Assert.Equal(new[] { "3.0 MB", "60.0 MB · first 10 s" }, Details());

        Pick("MP3");
        Assert.Equal(new[] { "3.0 MB", "60.0 MB" }, Details());
    }

    // Modules can't reference each other, so the panel repeats these; the tests see both.
    [Fact]
    public void WhatThePanelSaysAboutVideoAndAudio_IsWhatTheEngineDoes()
    {
        Assert.Equal(MediaArguments.DefaultGifSeconds, FilesPanelViewModel.GifSeconds);

        string[] extensions = ["mp4", "mov", "mkv", "avi", "webm", "mp3", "wav", "m4a", "flac", "ogg"];
        foreach (var extension in extensions)
        {
            var formats = FileActions.FormatsFor(FileActions.KindOf($"clip.{extension}"));
            Assert.NotEmpty(formats);
            Assert.All(formats, choice => Assert.True(MediaArguments.Supports($"clip.{extension}", choice.Format), $"{extension} to {choice.Format}"));
        }
    }

    [Fact]
    public async Task WithNothingToConvert_ItSaysSo_AndCannotRun()
    {
        _panel.ChooseActionCommand.Execute(JobKind.Convert);
        await AddAsync(Essay);

        Assert.Equal("Cove can't convert these files", _panel.Problem);
        Assert.Empty(_panel.Convert.Groups);
        Assert.False(_panel.RunCommand.CanExecute(null));

        await AddAsync(Heic);
        Assert.Null(_panel.Problem);
        Assert.True(_panel.RunCommand.CanExecute(null));
    }

    // A list that's taken off the screen sets its selection to null.
    [Fact]
    public async Task ClearingASelection_KeepsTheLastChoice()
    {
        await AddAsync(Heic);

        _panel.Convert.Groups[0].Selected = null!;
        _panel.Compress.Selected = null!;

        Assert.Equal("JPG", _panel.Convert.Groups[0].Selected.Label);
        Assert.Equal("500 KB", _panel.Compress.Selected.Label);
    }

    // ── Compress ────────────────────────────────────────

    [Fact]
    public async Task Compress_ShowsAnEstimate_AndSkipsFilesAlreadySmallEnough()
    {
        await AddAsync(Clip, Heic, Song);
        _panel.ChooseActionCommand.Execute(JobKind.Compress);

        Assert.Equal(new[] { "60.0 MB → about 9.5 MB", "Already under 10 MB", "Can't compress" }, Details());
        Assert.Equal(new[] { $"Compress targetMb=10 {Clip}" }, Run());
    }

    [Fact]
    public async Task PhotosAlone_GetASmallerPreset()
    {
        await AddAsync(Heic);
        _panel.ChooseActionCommand.Execute(JobKind.Compress);
        Assert.Equal(new[] { "500 KB", "25 MB", "Custom" }, _panel.Compress.Sizes.Select(size => size.Label));
        Assert.Equal(new[] { "3.0 MB → about 475 KB" }, Details());

        await AddAsync(Clip);
        Assert.Equal(new[] { "10 MB", "25 MB", "Custom" }, _panel.Compress.Sizes.Select(size => size.Label));
        Assert.Equal("10 MB", _panel.Compress.Selected.Label);
    }

    [Fact]
    public async Task APickedSize_IsKept_IfItIsStillOffered()
    {
        await AddAsync(Heic);
        _panel.Compress.Selected = _panel.Compress.Sizes[1];
        var announced = new List<string?>();
        _panel.Compress.PropertyChanged += (_, e) => announced.Add(e.PropertyName);

        await AddAsync(Clip);

        Assert.Equal("25 MB", _panel.Compress.Selected.Label);

        // After the new sizes, because a list on screen drops its selection when its items change.
        Assert.True(announced.IndexOf(nameof(CompressChoices.Selected)) > announced.IndexOf(nameof(CompressChoices.Sizes)));
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("lots", false)]
    [InlineData("0", false)]
    [InlineData("-5", false)]
    [InlineData("99999", false)]
    [InlineData("2.5", true)]
    [InlineData(" 8 ", true)]
    public async Task ACustomSize_HasToBeAUsableNumber(string typed, bool canRun)
    {
        await AddAsync(Clip);
        _panel.ChooseActionCommand.Execute(JobKind.Compress);
        _panel.Compress.Selected = SizeChoice.Custom;

        _panel.Compress.CustomText = typed;

        Assert.Equal(canRun, _panel.RunCommand.CanExecute(null));
    }

    [Fact]
    public async Task ACustomSize_FollowsTheUsersDecimalSign_ButTheJobDoesNot()
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        await AddAsync(Clip, Heic);
        _panel.ChooseActionCommand.Execute(JobKind.Compress);
        _panel.Compress.Selected = SizeChoice.Custom;

        _panel.Compress.CustomText = "3,5";

        Assert.Equal("Already under 3,5 MB", Details()[1]);
        Assert.Equal(new[] { $"Compress targetMb=3.5 {Clip}" }, Run());
    }

    // ── Upload and Copy text ────────────────────────────

    [Fact]
    public async Task Upload_TakesEveryFile_InOneJob()
    {
        await AddAsync(Heic, Essay);
        _panel.ChooseActionCommand.Execute(JobKind.Upload);

        Assert.Equal(new[] { "3.0 MB", "48 KB" }, Details());
        Assert.Equal(new[] { $"Upload  {Heic} {Essay}" }, Run());
    }

    [Fact]
    public async Task CopyText_LeavesOutWhatItCannotRead()
    {
        await AddAsync(Heic, Clip);
        _panel.ChooseActionCommand.Execute(JobKind.CopyText);

        Assert.Equal(new[] { "3.0 MB", "Can't read text" }, Details());
        Assert.Equal(new[] { $"CopyText  {Heic}" }, Run());
    }

    private static JobKind[] ActionsOffered(FilesPanelViewModel panel) =>
        Enum.GetValues<JobKind>().Where(action => panel.ChooseActionCommand.CanExecute(action)).ToArray();

    private FilesPanelViewModel PanelThatOnlyConvertsPhotos() =>
        new(_runs.Add, _ => null, canDo: (action, kind) => action == JobKind.Convert && kind == FileKind.Photo);

    private Task AddAsync(params string[] paths) => _panel.AddFilesCommand.ExecuteAsync(paths);

    private void Pick(string format)
    {
        var group = _panel.Convert.Groups.Single(row => row.Choices.Any(choice => choice.Label == format));
        group.Selected = group.Choices.Single(choice => choice.Label == format);
    }

    private string[] Details() => _panel.Files.Select(file => file.Details).ToArray();

    // "To: [JPG] PNG WebP PDF", with the picked one in brackets.
    private string[] Formats() => _panel.Convert.Groups
        .Select(row => $"{row.Label}: " + string.Join(" ", row.Choices.Select(c => c == row.Selected ? $"[{c}]" : $"{c}")))
        .ToArray();

    // Presses the main button and describes the jobs: "Convert format=jpg C:\Photos\IMG_2041.heic".
    private string[] Run()
    {
        Assert.True(_panel.RunCommand.CanExecute(null));
        _panel.RunCommand.Execute(null);
        return Assert.Single(_runs)
            .Select(job => $"{job.Kind} {string.Join(",", job.Options.Select(o => $"{o.Key}={o.Value}"))} {string.Join(" ", job.InputFiles)}")
            .ToArray();
    }

    /// <summary>Stands in for the Windows clipboard.</summary>
    private sealed class FakeClipboard
    {
        private Action<IReadOnlyList<string>>? _report;

        public IReadOnlyList<string> Files { get; set; } = [];

        public bool IsWatched => _report is not null;

        public IDisposable Watch(Action<IReadOnlyList<string>> report)
        {
            _report = report;
            report(Files);
            return new Watcher(this);
        }

        public void Copy(params string[] files)
        {
            Files = files;
            _report?.Invoke(files);
        }

        private sealed class Watcher(FakeClipboard clipboard) : IDisposable
        {
            public void Dispose() => clipboard._report = null;
        }
    }
}
