using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Serilog;

namespace Cove.SystemModules.Media;

/// <summary>Turns image bytes, such as album art or an app's icon, into something WPF can show.</summary>
public static class ImageBytes
{
    /// <summary>Null for no picture, or one that can't be decoded, which shows the kit's placeholder.</summary>
    public static ImageSource? ToImage(byte[]? bytes)
    {
        if (bytes is null || bytes.Length == 0)
        {
            return null;
        }

        try
        {
            var image = new BitmapImage();
            using var stream = new MemoryStream(bytes);
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "Couldn't decode a picture");
            return null;
        }
    }
}
