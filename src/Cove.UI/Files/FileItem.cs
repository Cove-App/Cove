using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Cove.UI.Files;

/// <summary>One file in the Files panel.</summary>
public sealed partial class FileItem : ObservableObject
{
    // What's shown at the right of the row: a size, an estimate, or why the file will be skipped.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Description))]
    private string _details = string.Empty;

    // The chosen action leaves this file out; Details says why.
    [ObservableProperty]
    private bool _isSkipped;

    public FileItem(string fullPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(fullPath);
        FullPath = fullPath;
        Name = Path.GetFileName(fullPath);
        Kind = FileActions.KindOf(fullPath);
        Format = FileActions.FormatOf(fullPath);
    }

    public string FullPath { get; }

    /// <summary>The name with its extension: "IMG_2041.heic".</summary>
    public string Name { get; }

    /// <summary>What screen readers say for the file: "IMG_2041.heic, 3.2 MB".</summary>
    public string Description => Details.Length == 0 ? Name : $"{Name}, {Details}";

    public FileKind Kind { get; }

    /// <summary>Its format as jobs name it: "jpg" for both .jpg and .jpeg.</summary>
    public string Format { get; }

    /// <summary>Its size in bytes; null until it's been read, or if it can't be.</summary>
    public long? Size { get; internal set; }
}
