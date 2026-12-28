namespace Cove.SystemModules.Media;

/// <summary>
/// One app with media open, for the Now Playing panel's switcher.
/// </summary>
/// <param name="AppId">Which app, e.g. "Spotify.exe" or a browser's id.</param>
/// <param name="IsPlaying">True while it's playing; false when paused or stopped.</param>
/// <param name="IsSelected">True for the player Cove is showing and controlling.</param>
public sealed record MediaPlayerInfo(string AppId, bool IsPlaying, bool IsSelected);
