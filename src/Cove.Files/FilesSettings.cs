namespace Cove.Files;

/// <summary>
/// The Files module's settings, saved through <c>ISettingsStore</c> under <see cref="SectionId"/>.
/// </summary>
/// <remarks>
/// The toggle on the Settings window's Files page comes with the Settings window (KAN-43, System owner).
/// Until then the default applies, unless it's changed in <c>settings.json</c>.
/// </remarks>
public sealed class FilesSettings
{
    /// <summary>The settings section these are saved under: the module's id.</summary>
    public const string SectionId = FilesModule.ModuleId;

    /// <summary>
    /// Whether a folder dropped on the Files panel also adds the files in its subfolders. Off by
    /// default (card F-08): a dropped folder adds only the files directly inside it.
    /// </summary>
    public bool IncludeSubfolders { get; set; }
}
