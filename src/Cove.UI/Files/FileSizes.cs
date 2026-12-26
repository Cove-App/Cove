using System.Globalization;
using System.IO;

namespace Cove.UI.Files;

/// <summary>Reads file sizes and writes them the way File Explorer does, with 1024 KB in a MB.</summary>
public static class FileSizes
{
    /// <summary>Bytes in a megabyte, for sizes given in MB.</summary>
    public const double BytesPerMegabyte = BytesPerKilobyte * BytesPerKilobyte;

    private const double BytesPerKilobyte = 1024;
    private const double BytesPerGigabyte = BytesPerMegabyte * BytesPerKilobyte;

    /// <summary>A size in words: "48 KB", "3.2 MB". Decimals follow the user's regional settings.</summary>
    public static string Format(double bytes) => bytes switch
    {
        < BytesPerKilobyte => $"{bytes.ToString("0", CultureInfo.CurrentCulture)} bytes",

        // From 1023.5 KB on, rounding would say "1024 KB".
        < BytesPerMegabyte - (BytesPerKilobyte / 2) => $"{In(bytes, BytesPerKilobyte, "0")} KB",
        < BytesPerGigabyte => $"{In(bytes, BytesPerMegabyte, "0.0")} MB",
        _ => $"{In(bytes, BytesPerGigabyte, "0.0")} GB",
    };

    /// <summary>
    /// A file's size in bytes, or null if it can't be read. It can wait on a slow or network drive, so
    /// call it off the UI thread. A OneDrive file that's only in the cloud isn't downloaded.
    /// </summary>
    public static long? Read(string path)
    {
        try
        {
            return new FileInfo(path).Length;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            // The row just shows no size; the job itself reports a file it can't read.
            return null;
        }
    }

    private static string In(double bytes, double unit, string format) =>
        (bytes / unit).ToString(format, CultureInfo.CurrentCulture);
}
