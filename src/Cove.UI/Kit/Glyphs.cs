namespace Cove.UI.Kit;

/// <summary>
/// Named icons for panels, used in XAML as <c>{x:Static kit:Glyphs.Pause}</c>. Every one is in Segoe
/// MDL2 Assets on Windows 10 (checked on 22H2). Windows 11 has that font too, and WPF falls back to
/// it for any icon Segoe Fluent Icons lacks, so nothing shows as a box.
/// </summary>
public static class Glyphs
{
    public const string Add = "\uE710";
    public const string Back = "\uE76B";
    public const string ChevronDown = "\uE70D";
    public const string Close = "\uE711";
    public const string Download = "\uE896";
    public const string Headphone = "\uE7F6";
    public const string History = "\uE81C";
    public const string Link = "\uE71B";
    public const string Microphone = "\uE720";
    public const string MusicNote = "\uEC4F";
    public const string Mute = "\uE74F";
    public const string Stop = "\uE71A"; // an outline: Windows 10 has no solid one
    public const string Volume = "\uE767";

    // The solid versions, as in the design.
    public const string Next = "\uF8AD";
    public const string Pause = "\uF8AE";
    public const string Play = "\uF5B0";
    public const string Previous = "\uF8AC";

    // The Files actions. Windows' icon font has nothing like the board's Copy text icon, so that
    // one is its letters icon.
    public const string Compress = "\uE73F";
    public const string Convert = "\uE8AB";
    public const string CopyText = "\uE8D2";
    public const string Shelf = "\uE7B8";
    public const string Upload = "\uE898";

    // The Menu's tiles; MenuTiles says which goes where. The font has no box with a slash in it, as the
    // board draws for typing a command, so that one is its command prompt.
    public const string CommandPrompt = "\uE756";
    public const string Folder = "\uED25";
    public const string OtherPanel = "\uE74C";
    public const string Settings = "\uE9E9"; // sliders, as on the board
    public const string Stopwatch = "\uE916";

    // File types; FileTypeGlyphs picks one from a file's name.
    public const string AudioFile = "\uE8D6";
    public const string Document = "\uE8A5";
    public const string OtherFile = "\uE7C3";
    public const string Pdf = "\uEA90";
    public const string Picture = "\uEB9F";
    public const string VideoFile = "\uE714";
}
