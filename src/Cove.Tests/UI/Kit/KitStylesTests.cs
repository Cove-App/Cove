using System.Windows;
using System.Windows.Media;
using Cove.Tests.TestSupport;
using Cove.UI.Kit;
using Cove.UI.Kit.Gallery;

namespace Cove.Tests.UI.Kit;

/// <summary>
/// Loads the real App.xaml, then every style in the kit and every page of the kit panel. A style with
/// a missing resource still compiles; it only fails when something first uses it, which would crash a
/// panel as it opens.
/// </summary>
public sealed class KitStylesTests
{
    private const string KitFolder = "/Cove.UI;component/Kit/";

    // The most a panel can get (CoveTheme's PanelMaxWidth and PanelMaxHeight).
    private static readonly Size PanelSpace = new(400, 420);

    // Only one Application can exist per process, so both tests share one run.
    private static readonly Lazy<Results> Loaded = new(LoadEverything);

    [Fact]
    public void EveryKitResource_Loads()
    {
        Assert.Empty(Loaded.Value.Failures);
        Assert.NotEqual(0, Loaded.Value.Resources);
    }

    [Fact]
    public void EveryPageOfTheKitPanel_Shows()
    {
        Assert.Equal(new[] { "Controls: UI kit", "NowPlaying: ", "Convert: Convert 3 files" }, Loaded.Value.Pages);
    }

    private static Results LoadEverything()
    {
        var results = new Results();
        StaThread.Run(() =>
        {
            // Its message loop never runs, so Cove itself doesn't start.
            var app = new Cove.App.App();
            app.InitializeComponent();

            LoadResources(app, results);
            ShowPages(results);
        });
        return results;
    }

    private static void LoadResources(Application app, Results results)
    {
        var kit = app.Resources.MergedDictionaries.Single(
            dictionary => dictionary.Source?.OriginalString.Contains(KitFolder, StringComparison.Ordinal) == true);
        foreach (var file in kit.MergedDictionaries)
        {
            foreach (var key in file.Keys)
            {
                try
                {
                    _ = file[key];
                    results.Resources++;
                }
                catch (Exception ex)
                {
                    results.Failures.Add($"{key}: {ex.InnerException?.Message ?? ex.Message}");
                }
            }
        }
    }

    // Laying a page out applies every template in it, without a window.
    private static void ShowPages(Results results)
    {
        var view = (FrameworkElement)new KitPanel().CreateView();
        var viewModel = (KitPanelViewModel)view.DataContext;
        foreach (var page in Enum.GetValues<KitPage>())
        {
            viewModel.ShowPageCommand.Execute(page);
            view.Measure(PanelSpace);
            view.Arrange(new Rect(PanelSpace));
            view.UpdateLayout();
            results.Pages.Add($"{page}: {FindFrame(view)?.Title ?? "no panel"}");
        }
    }

    private static PanelFrame? FindFrame(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if ((child as PanelFrame ?? FindFrame(child)) is { } frame)
            {
                return frame;
            }
        }

        return null;
    }

    private sealed class Results
    {
        public int Resources { get; set; }

        public List<string> Failures { get; } = new();

        public List<string> Pages { get; } = new();
    }
}
