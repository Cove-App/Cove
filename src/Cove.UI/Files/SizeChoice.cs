namespace Cove.UI.Files;

/// <summary>A size files can be compressed to fit under.</summary>
/// <param name="Label">What its button says: "10 MB".</param>
/// <param name="TargetMb">The size in megabytes, or null for Custom, where the user types it.</param>
public sealed record SizeChoice(string Label, double? TargetMb)
{
    /// <summary>The choice that lets the user type a size.</summary>
    public static SizeChoice Custom { get; } = new("Custom", null);

    // Screen readers say this for a choice in a list.
    public override string ToString() => Label;
}
