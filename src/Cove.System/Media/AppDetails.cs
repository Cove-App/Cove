namespace Cove.SystemModules.Media;

/// <summary>How the panel shows the app that's playing.</summary>
/// <param name="Name">The app's name, e.g. "Spotify".</param>
/// <param name="Icon">Its icon as image bytes, or null to show the kit's generic icon.</param>
public sealed record AppDetails(string Name, byte[]? Icon);
