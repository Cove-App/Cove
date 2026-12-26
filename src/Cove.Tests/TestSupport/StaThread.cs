namespace Cove.Tests.TestSupport;

/// <summary>
/// Runs a test's WPF code. WPF elements can only be created on an STA thread, and xUnit runs tests
/// on MTA threads.
/// </summary>
internal static class StaThread
{
    /// <summary>Runs <paramref name="action"/> to the end; the test fails if it throws.</summary>
    public static void Run(Action action)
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
