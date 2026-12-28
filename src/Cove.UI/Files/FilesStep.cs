namespace Cove.UI.Files;

/// <summary>The Files panel's steps (SPEC.md §9). Each is only as big as it needs to be.</summary>
public enum FilesStep
{
    /// <summary>Pick what to do: the strip of actions.</summary>
    Actions,

    /// <summary>No files yet: drop or browse for some.</summary>
    DropZone,

    /// <summary>The files, the action's options and the main button.</summary>
    Files,
}
