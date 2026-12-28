namespace Cove.SystemModules.Media;

/// <summary>
/// Looks up an app's name and icon from the id media sessions give. An interface so the panel can be
/// tested without real apps installed.
/// </summary>
public interface IAppDetailsReader
{
    /// <summary>The app's name and icon. Never fails: an unknown app gets a name made from its id.</summary>
    Task<AppDetails> ReadAsync(string appId);
}
