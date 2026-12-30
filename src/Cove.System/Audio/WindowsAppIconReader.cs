using System.IO;
using Serilog;
using Windows.Storage;
using Windows.Storage.FileProperties;

namespace Cove.SystemModules.Audio;

/// <summary>
/// The real <see cref="IAppIconReader"/>.
/// </summary>
/// <remarks>
/// Windows API: <c>StorageFile.GetThumbnailAsync</c> in <c>Windows.Storage</c>, which gives the icon
/// Explorer shows for a program.
/// </remarks>
public sealed class WindowsAppIconReader : IAppIconReader
{
    // Twice the size the icon is shown at, so it stays sharp at 200% scaling.
    private const uint IconSize = 40;

    /// <inheritdoc />
    public async Task<byte[]?> ReadAsync(string executablePath)
    {
        try
        {
            var file = await StorageFile.GetFileFromPathAsync(executablePath).AsTask();
            using var thumbnail = await file.GetThumbnailAsync(ThumbnailMode.SingleItem, IconSize).AsTask();
            if (thumbnail is null)
            {
                return null;
            }

            using var memory = new MemoryStream();
            await thumbnail.AsStreamForRead().CopyToAsync(memory);
            return memory.ToArray();
        }
        catch (Exception ex)
        {
            // A missing icon is never worth more than the kit's generic one.
            Log.Debug(ex, "No icon for {Path}", executablePath);
            return null;
        }
    }
}
