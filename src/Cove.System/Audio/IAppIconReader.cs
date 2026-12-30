namespace Cove.SystemModules.Audio;

/// <summary>
/// Gets a program's icon. An interface so the Mixer can be tested without real programs.
/// </summary>
public interface IAppIconReader
{
    /// <summary>The icon of the program at <paramref name="executablePath"/> as image bytes, or null.</summary>
    Task<byte[]?> ReadAsync(string executablePath);
}
