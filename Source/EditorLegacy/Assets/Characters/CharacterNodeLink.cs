namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>
/// A setup's node named on the section of the character it reads, with what it names that the character has not, and whether what
/// the pointer is over lights it.
/// </summary>
public sealed record CharacterNodeLink(string Id, string Problem, bool IsLit = false)
{
    public bool HasProblem => Problem.Length > 0;

    /// <summary>The problem as a tooltip, none without one.</summary>
    public string? Tip => HasProblem ? Problem : null;
}
