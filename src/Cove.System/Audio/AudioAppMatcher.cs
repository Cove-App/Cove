using Cove.SystemModules.Media;

namespace Cove.SystemModules.Audio;

/// <summary>Finds the app someone means among the ones in the mixer.</summary>
public static class AudioAppMatcher
{
    private const StringComparison IgnoringCase = StringComparison.OrdinalIgnoreCase;

    /// <summary>The app best matching <paramref name="words"/>, such as "spotify"; null if none does.</summary>
    public static AudioApp? Find(IReadOnlyList<AudioApp> apps, string words)
    {
        ArgumentNullException.ThrowIfNull(apps);
        if (string.IsNullOrWhiteSpace(words))
        {
            return null;
        }

        return apps.FirstOrDefault(app => IsNamed(app, words))
            ?? apps.FirstOrDefault(app =>
                app.Name.StartsWith(words, IgnoringCase) || app.ProcessName.StartsWith(words, IgnoringCase))
            ?? apps.FirstOrDefault(app => app.Name.Contains(words, IgnoringCase));
    }

    /// <summary>
    /// The app behind a media player's id, such as "Spotify.exe", "Chrome" or "Publisher.App!Spotify".
    /// Null when the id doesn't name its process, as with Firefox's.
    /// </summary>
    public static AudioApp? ForMediaApp(IReadOnlyList<AudioApp> apps, string? mediaAppId)
    {
        ArgumentNullException.ThrowIfNull(apps);
        if (mediaAppId is null)
        {
            return null;
        }

        // Only an exact name: changing the wrong app's volume is worse than changing none.
        string name = WindowsAppDetailsReader.NameFromId(mediaAppId);
        return apps.FirstOrDefault(app => IsNamed(app, name));
    }

    private static bool IsNamed(AudioApp app, string name) =>
        app.Name.Equals(name, IgnoringCase) || app.ProcessName.Equals(name, IgnoringCase);
}
