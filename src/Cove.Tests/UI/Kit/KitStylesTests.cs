using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Cove.Core.Contracts;
using Cove.Tests.TestSupport;
using Cove.UI.Files;
using Cove.UI.Kit;
using Cove.UI.Kit.Gallery;
using Cove.UI.Menu;
using Cove.UI.Pill;

namespace Cove.Tests.UI.Kit;

/// <summary>
/// Loads the real App.xaml, then every style in the kit, every page of the kit panel, every step of the
/// Files panel, the Menu and the progress pill. A style with a missing resource still compiles; it only fails when
/// something first uses it, which would crash a panel as it opens.
/// </summary>
public sealed class KitStylesTests
{
    private const string KitFolder = "/Cove.UI;component/Kit/";

    // The most a panel can get (CoveTheme's PanelMaxWidth and PanelMaxHeight).
    private static readonly Size PanelSpace = new(400, 420);

    // Only one Application can exist per process, so these tests share one run.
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

    [Fact]
    public void EveryStepOfTheFilesPanel_Shows()
    {
        Assert.Equal(
            new[]
            {
                "strip, closes on a click outside: no panel, 0 rows of choices",
                "panel, stays on a click outside: Convert, 0 rows of choices",
                "panel, stays on a click outside: Convert 2 files, 2 rows of choices",
                "panel, stays on a click outside: Compress 2 files, 1 rows of choices",
                "panel, stays on a click outside: Upload 2 files, 0 rows of choices",
                "panel, stays on a click outside: Copy text from 2 files, 0 rows of choices",
            },
            Loaded.Value.FilesSteps);
    }

    [Fact]
    public void TheProgressPill_IsTheDesignsSize()
    {
        Assert.Equal(new Size(280, 44), Loaded.Value.ProgressPill);
    }

    [Fact]
    public void TheMenusSevenTiles_AreTheDesignsSize()
    {
        Assert.Equal(new Size(360, 64), Loaded.Value.Menu);
    }

    // Space opened the Menu and is still held, so it repeats: it presses nothing until it's let go.
    [Fact]
    public void SpaceHeldAsTheMenuOpens_PressesNothing_UntilItIsLetGo()
    {
        Assert.Equal(new[] { "held: 0", "pressed again: 1", "not held: 1" }, Loaded.Value.MenuSpace);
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
            ShowFilesSteps(results);
            results.ProgressPill = MeasureProgressPill();
            results.Menu = MeasureMenu();
            PressSpaceInTheMenu(results);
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
            LayOut(view);
            results.Pages.Add($"{page}: {TitleOf(view)}");
        }
    }

    private static void ShowFilesSteps(Results results)
    {
        // File sizes come back on this thread's message loop, which never runs, so they stay unread.
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        // Copied files are made up, so the test never looks at the real clipboard.
        var panel = new FilesPanel(_ => { }, (_, _) => true, watchCopiedFiles: report =>
        {
            report([@"C:\Photos\IMG_2050.heic", @"C:\Photos\IMG_2051.heic"]);
            return new MemoryStream(); // something to dispose
        });
        var view = (FrameworkElement)panel.CreateView();
        var viewModel = (FilesPanelViewModel)view.DataContext;
        Show();

        viewModel.ChooseActionCommand.Execute(JobKind.Convert);
        Show();

        panel.OnOpened(new[] { @"C:\Photos\IMG_2041.heic", @"C:\Videos\clip.mp4" });
        foreach (var action in Enum.GetValues<JobKind>())
        {
            viewModel.ChooseActionCommand.Execute(action);
            Show();
        }

        void Show()
        {
            LayOut(view);
            var shape = PanelShape.GetIsStrip(view) ? "strip" : "panel";
            var choices = Descendants(view).OfType<ListBox>().Count(list => list.Style == view.FindResource("ChoiceListStyle") && IsShown(list));
            var outside = panel.ClosesOnOutsideClick ? "closes" : "stays";
            results.FilesSteps.Add($"{shape}, {outside} on a click outside: {TitleOf(view)}, {choices} rows of choices");
        }
    }

    private static Size MeasureProgressPill()
    {
        var view = new ProgressPillView
        {
            // Longer than the pill, so this fails if a long file name stretches it.
            DataContext = new PillProgress(() => { }) { Label = "Compressing a very long file name that can't fit.mp4", Percent = 48 },
        };
        var pill = new CapsuleBorder { Style = (Style)Application.Current.FindResource("PillProgressSurfaceStyle"), Child = view };
        LayOut(pill);
        return pill.DesiredSize;
    }

    private static Size MeasureMenu()
    {
        var pill = new CapsuleBorder
        {
            Style = (Style)Application.Current.FindResource("PillMenuSurfaceStyle"),
            Child = new MenuView(MenuTiles.For([], _ => true), spaceIsDown: false),
        };
        LayOut(pill);
        return pill.DesiredSize;
    }

    private static void PressSpaceInTheMenu(Results results)
    {
        // A key event has to name the window it came from; this one is never shown.
        using var window = new HwndSource(new HwndSourceParameters("KitStylesTests"));

        var (menu, pressed) = Open(spaceIsDown: true);
        HoldSpace(menu);
        ReleaseSpace(menu);
        results.MenuSpace.Add($"held: {pressed()}");
        HoldSpace(menu);
        ReleaseSpace(menu);
        results.MenuSpace.Add($"pressed again: {pressed()}");

        (menu, pressed) = Open(spaceIsDown: false);
        HoldSpace(menu);
        ReleaseSpace(menu);
        results.MenuSpace.Add($"not held: {pressed()}");

        (KeyTipTile Files, Func<int> Pressed) Open(bool spaceIsDown)
        {
            var count = 0;
            var view = new MenuView(MenuTiles.For([new FilesPanel(_ => { }, (_, _) => true)], _ => true), spaceIsDown);
            view.PanelChosen += (_, _) => count++;
            LayOut(view);
            return (Descendants(view).OfType<KeyTipTile>().First(), () => count);
        }

        void HoldSpace(UIElement tile) => Raise(tile, Keyboard.PreviewKeyDownEvent, Keyboard.KeyDownEvent);

        void ReleaseSpace(UIElement tile) => Raise(tile, Keyboard.PreviewKeyUpEvent, Keyboard.KeyUpEvent);

        // As WPF does with a real key: the preview goes first, and stops the other if it's handled.
        void Raise(UIElement tile, RoutedEvent preview, RoutedEvent main)
        {
            var press = new KeyEventArgs(Keyboard.PrimaryDevice, window, timestamp: 0, Key.Space) { RoutedEvent = preview };
            tile.RaiseEvent(press);
            if (!press.Handled)
            {
                press.RoutedEvent = main;
                tile.RaiseEvent(press);
            }
        }
    }

    private static void LayOut(FrameworkElement view)
    {
        view.Measure(PanelSpace);
        view.Arrange(new Rect(PanelSpace));
        view.UpdateLayout();
    }

    private static string TitleOf(DependencyObject view) =>
        Descendants(view).OfType<PanelFrame>().FirstOrDefault()?.Title ?? "no panel";

    // IsVisible is only true inside a window, so look for a collapsed parent instead.
    private static bool IsShown(DependencyObject? element)
    {
        for (; element is not null; element = VisualTreeHelper.GetParent(element))
        {
            if (element is UIElement { Visibility: not Visibility.Visible })
            {
                return false;
            }
        }

        return true;
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var descendant in Descendants(child))
            {
                yield return descendant;
            }
        }
    }

    private sealed class Results
    {
        public int Resources { get; set; }

        public List<string> Failures { get; } = new();

        public List<string> Pages { get; } = new();

        public List<string> FilesSteps { get; } = new();

        public Size ProgressPill { get; set; }

        public Size Menu { get; set; }

        public List<string> MenuSpace { get; } = new();
    }
}
