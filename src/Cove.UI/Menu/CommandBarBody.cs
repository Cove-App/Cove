namespace Cove.UI.Menu;

/// <summary>What the command bar shows under its text field (SPEC.md §12).</summary>
public enum CommandBarBody
{
    /// <summary>Nothing: the field is empty and no command has been run yet.</summary>
    None,

    /// <summary>The last commands, while the field is empty.</summary>
    Recent,

    /// <summary>Ways to finish what's typed.</summary>
    Suggestions,

    /// <summary>Nothing matches what's typed; maybe a few that are close.</summary>
    NotFound,

    /// <summary>Why the command didn't work.</summary>
    Problem,
}
