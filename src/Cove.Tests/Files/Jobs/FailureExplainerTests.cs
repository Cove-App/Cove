using System.IO;
using System.Net.Http;
using Cove.Core.Contracts;
using Cove.Files.Jobs;
using ImageMagick;

namespace Cove.Tests.Files.Jobs;

public sealed class FailureExplainerTests
{
    private const string Essay = @"C:\School\Essay.docx";
    private const string Photo = @"C:\Photos\IMG_2041.heic";
    private const string Other = @"C:\Photos\IMG_2042.jpg";

    // ERROR_SHARING_VIOLATION and ERROR_DISK_FULL, as Windows puts them in IOException.HResult.
    private static readonly IOException Locked = new("The file is in use.", unchecked((int)0x80070020));
    private static readonly IOException Full = new("There is not enough space on the disk.", unchecked((int)0x80070070));

    private readonly FakeLocks _locks = new();
    private readonly HashSet<string> _missing = new(StringComparer.OrdinalIgnoreCase);

    // The card's done-when, in words: a file open in Word says which app has it.
    [Fact]
    public void AFileOpenInAnotherApp_NamesTheApp()
    {
        _locks.Locked.Add(Essay);
        _locks.App = "Microsoft Word";

        Assert.Equal("Essay.docx is open in Microsoft Word", Explain(Convert(Essay), Locked));
    }

    [Fact]
    public void AFileOpenInAnotherApp_SaysAnotherApp_WhenWindowsCantTellWhich()
    {
        _locks.Locked.Add(Essay);

        Assert.Equal("Essay.docx is open in another app", Explain(Convert(Essay), Locked));
    }

    [Fact]
    public void AnUnclearError_IsStillExplained_WhenTheInputTurnsOutToBeOpenElsewhere()
    {
        // e.g. ffmpeg only says "exited with code 1".
        _locks.Locked.Add(Photo);
        _locks.App = "Photos";

        Assert.Equal("IMG_2041.heic is open in Photos", Explain(Convert(Photo), new InvalidOperationException("exit code 1")));
    }

    [Fact]
    public void AmongSeveralFiles_TheOneThatIsOpenElsewhere_IsNamed()
    {
        _locks.Locked.Add(Other);
        _locks.App = "Paint";

        Assert.Equal("IMG_2042.jpg is open in Paint", Explain(Convert(Photo, Other), Locked));
    }

    [Fact]
    public void AnUnsupportedFile_SaysCoveCantConvertIt()
    {
        Assert.Equal("Cove can't convert IMG_2041.heic", Explain(Convert(Photo), new NotSupportedException()));
        Assert.Equal("Cove can't convert IMG_2041.heic", Explain(Convert(Photo), new MagickMissingDelegateErrorException("no decode delegate")));
    }

    [Fact]
    public void ADamagedFile_SaysItLooksDamaged()
    {
        Assert.Equal("IMG_2041.heic looks damaged", Explain(Convert(Photo), new MagickCorruptImageErrorException("corrupt")));
    }

    [Fact]
    public void SeveralDamagedFiles_SayTheyLookDamaged()
    {
        var error = new AggregateException(new MagickCorruptImageErrorException("a"), new InvalidDataException("b"));

        Assert.Equal("2 files look damaged", Explain(Convert(Photo, Other), error));
    }

    [Fact]
    public void AFullDisk_SaysThereIsNotEnoughSpace()
    {
        Assert.Equal("Not enough disk space to convert IMG_2041.heic", Explain(Convert(Photo), Full));
    }

    [Fact]
    public void NoInternet_IsFound_EvenWhenWrappedInsideAnotherError()
    {
        var job = new Job(JobKind.Upload, [Photo], new Dictionary<string, string>());
        var error = new InvalidOperationException("Upload failed", new HttpRequestException("No such host is known."));

        Assert.Equal("No internet connection", Explain(job, error));
    }

    [Fact]
    public void AMovedFile_SaysItWasMovedOrDeleted()
    {
        _missing.Add(Other);

        Assert.Equal("IMG_2042.jpg was moved or deleted", Explain(Convert(Photo, Other), new FileNotFoundException()));
    }

    [Fact]
    public void ANotFoundError_AboutCovesOwnFiles_IsNotBlamedOnTheUser()
    {
        // e.g. SafeOutputFile's "the job didn't write its output file": every input is still there.
        Assert.Equal("Couldn't convert IMG_2041.heic", Explain(Convert(Photo), new FileNotFoundException()));
    }

    [Fact]
    public void AFolderCoveMayNotWriteTo_SaysWindowsDidNotLetIt()
    {
        Assert.Equal("Windows didn't let Cove convert IMG_2041.heic", Explain(Convert(Photo), new UnauthorizedAccessException()));
    }

    [Theory]
    [InlineData(JobKind.Convert, "Couldn't convert IMG_2041.heic")]
    [InlineData(JobKind.Compress, "Couldn't compress IMG_2041.heic")]
    [InlineData(JobKind.CopyText, "Couldn't read IMG_2041.heic")]
    public void AnythingElse_SaysWhatCouldNotBeDone(JobKind kind, string expected)
    {
        var job = new Job(kind, [Photo], new Dictionary<string, string>());

        Assert.Equal(expected, Explain(job, new InvalidOperationException()));
    }

    [Fact]
    public void SeveralFiles_FailingForDifferentReasons_GetAGeneralMessage()
    {
        var error = new AggregateException(new NotSupportedException(), Full);

        Assert.Equal("Couldn't convert 2 files", Explain(Convert(Photo, Other), error));
    }

    private static Job Convert(params string[] files) =>
        new(JobKind.Convert, files, new Dictionary<string, string>());

    private string Explain(Job job, Exception error) =>
        new FailureExplainer(_locks, path => !_missing.Contains(path)).Explain(job, error);

    private sealed class FakeLocks : IFileLocks
    {
        public HashSet<string> Locked { get; } = new(StringComparer.OrdinalIgnoreCase);

        public string? App { get; set; }

        public bool IsLocked(string path) => Locked.Contains(path);

        public string? FindLockingApp(string path) => Locked.Contains(path) ? App : null;
    }
}
