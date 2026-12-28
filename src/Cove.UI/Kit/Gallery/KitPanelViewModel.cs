using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cove.UI.Kit.Gallery;

/// <summary>
/// The kit panel's state: which page shows, and the sample files. A panel with steps, such as Files,
/// can work the same way: one property for the step, and a Back command that changes it.
/// </summary>
public sealed partial class KitPanelViewModel : ObservableObject
{
    [ObservableProperty]
    private KitPage _page = KitPage.Controls;

    // The Now Playing sample's tab: 0 is Now Playing, 1 is the Mixer.
    [ObservableProperty]
    private int _mediaTab;

    public KitPanelViewModel()
    {
        Files.CollectionChanged += (_, _) => OnPropertyChanged(nameof(ConvertTitle));
    }

    /// <summary>The sample Convert panel's files.</summary>
    public ObservableCollection<KitSampleFile> Files { get; } =
    [
        new("IMG_2041.heic", "3.2 MB"),
        new("Lecture 9 - Cell respiration and fermentation.mp4", "61.4 MB → about 9.6 MB"),
        new("Essay.docx", "48 KB"),
    ];

    /// <summary>The sample Convert panel's title: "Convert 3 files".</summary>
    public string ConvertTitle => Files.Count == 1 ? "Convert 1 file" : $"Convert {Files.Count} files";

    [RelayCommand]
    private void ShowPage(KitPage page) => Page = page;

    [RelayCommand]
    private void Back() => Page = KitPage.Controls;

    // Shows what was dropped on the sample drop zone in the Convert sample. Only names are used.
    [RelayCommand]
    private void AddFiles(IReadOnlyList<string> paths)
    {
        foreach (var path in paths)
        {
            Files.Add(new KitSampleFile(Path.GetFileName(path), "Dropped"));
        }

        Page = KitPage.Convert;
    }

    // Takes the file off the list only; there's no real file.
    [RelayCommand]
    private void RemoveFile(KitSampleFile file) => Files.Remove(file);
}
