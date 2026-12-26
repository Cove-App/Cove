namespace Cove.UI.Files;

/// <summary>What a file is, as far as Cove's actions care.</summary>
public enum FileKind
{
    Photo,
    Video,
    Audio,
    Pdf,

    /// <summary>Anything else: it can only be uploaded.</summary>
    Other,
}
