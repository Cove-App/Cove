namespace Cove.SystemModules.Media;

/// <summary>One app in the Now Playing panel's switcher.</summary>
/// <param name="AppId">Which app, to pass to <see cref="IMediaSessionSource.SelectPlayer"/>.</param>
/// <param name="Name">What the switcher shows.</param>
public sealed record PlayerChoice(string AppId, string Name)
{
    // Screen readers name a list item with this.
    public override string ToString() => Name;
}
