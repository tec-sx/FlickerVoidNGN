namespace FlickerVoid.EditorLegacy.Core.Characters;

/// <summary>
/// What the pointer is over in the Character Tool, lit in the setup's graph, on the Character tab and on the bones alike: a section
/// and the limbs, chains or impulses of it named, or the whole section when none are.
/// </summary>
public sealed record CharacterLight(CharacterSetupSection Section, IReadOnlyList<string> Names)
{
    public bool Equals(CharacterLight? other)
    {
        return other is not null && Section == other.Section && Names.SequenceEqual(other.Names, StringComparer.Ordinal);
    }

    public override int GetHashCode()
    {
        HashCode hash = new();
        hash.Add(Section);
        foreach (string name in Names)
        {
            hash.Add(name, StringComparer.Ordinal);
        }

        return hash.ToHashCode();
    }

    /// <summary>Whether it names the given name, or the whole section.</summary>
    public bool Covers(string name) => Names.Count == 0 || Names.Contains(name, StringComparer.Ordinal);
}
