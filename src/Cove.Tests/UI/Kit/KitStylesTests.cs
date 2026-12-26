using System.Windows;

namespace Cove.Tests.UI.Kit;

/// <summary>
/// Loads the real App.xaml and builds every style in the kit. A style with a missing resource still
/// compiles; it only fails when something first uses it, which would crash a panel as it opens.
/// </summary>
public sealed class KitStylesTests
{
    private const string KitFolder = "/Cove.UI;component/Kit/";

    [Fact]
    public void EveryKitResource_Loads()
    {
        var loaded = 0;
        var failures = new List<string>();

        RunOnStaThread(() =>
        {
            // Only one Application can exist per process, so this is the only test that makes one.
            // Its message loop never runs, so Cove itself doesn't start.
            var app = new Cove.App.App();
            app.InitializeComponent();

            var kit = app.Resources.MergedDictionaries.Single(
                dictionary => dictionary.Source?.OriginalString.Contains(KitFolder, StringComparison.Ordinal) == true);
            foreach (var file in kit.MergedDictionaries)
            {
                foreach (var key in file.Keys)
                {
                    try
                    {
                        _ = file[key];
                        loaded++;
                    }
                    catch (Exception ex)
                    {
                        failures.Add($"{key}: {ex.InnerException?.Message ?? ex.Message}");
                    }
                }
            }
        });

        Assert.Empty(failures);
        Assert.NotEqual(0, loaded);
    }

    // WPF elements can only be created on an STA thread, and xUnit runs tests on MTA threads.
    private static void RunOnStaThread(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        Assert.Null(failure);
    }
}
