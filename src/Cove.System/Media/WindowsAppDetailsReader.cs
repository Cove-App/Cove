using System.IO;
using Serilog;
using Windows.ApplicationModel;
using Windows.Storage.Streams;

namespace Cove.SystemModules.Media;

/// <summary>
/// The real <see cref="IAppDetailsReader"/>.
/// </summary>
/// <remarks>
/// Windows API: <c>AppInfo.GetFromAppUserModelId</c> in <c>Windows.ApplicationModel</c> (Windows 10
/// 2004 and later). Windows doesn't know every desktop app this way; those get the generic icon.
/// </remarks>
public sealed class WindowsAppDetailsReader : IAppDetailsReader
{
    // Twice the size the icon is shown at, so it stays sharp at 200% scaling.
    private const int IconSize = 40;

    /// <inheritdoc />
    public async Task<AppDetails> ReadAsync(string appId)
    {
        string name = NameFromId(appId);
        try
        {
            var display = AppInfo.GetFromAppUserModelId(appId).DisplayInfo;
            if (!string.IsNullOrWhiteSpace(display.DisplayName))
            {
                name = display.DisplayName;
            }

            var logo = display.GetLogo(new Windows.Foundation.Size(IconSize, IconSize));
            using IRandomAccessStreamWithContentType stream = await logo.OpenReadAsync().AsTask();
            using var memory = new MemoryStream();
            await stream.AsStreamForRead().CopyToAsync(memory);
            return new AppDetails(name, memory.ToArray());
        }
        catch (Exception ex)
        {
            // Windows throws various exception types for an app it doesn't know. A missing icon
            // is never worth more than the fallback.
            Log.Debug(ex, "No app details for {AppId}", appId);
            return new AppDetails(name, null);
        }
    }

    /// <summary>A readable name from an id such as "Spotify.exe" or "Publisher.App_abc123!App".</summary>
    public static string NameFromId(string appId)
    {
        string name = appId[(appId.LastIndexOf('!') + 1)..];
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }
}
