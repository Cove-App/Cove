namespace Cove.UI.Files;

/// <summary>A format files can be converted to.</summary>
/// <param name="Format">What the convert job is given: "jpg".</param>
/// <param name="Label">What its button says: "JPG".</param>
public sealed record FormatChoice(string Format, string Label)
{
    // Screen readers say this for a choice in a list.
    public override string ToString() => Label;
}
