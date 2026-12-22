namespace Straylight.Framework.Saves;

/// <summary>
/// One part's share of a save, written and read by the part itself. A section's version goes up when what it writes changes; it
/// reads every older version it was given. Pattern: Memento.
/// </summary>
public abstract class SaveSection
{
    /// <summary>The section's key in the save, unique among the registered.</summary>
    public abstract string Name { get; }

    public abstract int Version { get; }

    public abstract void Write(SaveWriter writer);

    /// <summary>Reads what <see cref="Write"/> wrote, by a game whose section had <paramref name="version"/>.</summary>
    public abstract void Read(ref SaveReader reader, int version);

    /// <summary>
    /// Whether what <see cref="Write"/> wrote can be laid back, asked before anything is: false with what is missing, such as a scene the
    /// game no longer has.
    /// </summary>
    public virtual bool Check(ref SaveReader reader, int version, out string problem)
    {
        problem = string.Empty;
        return true;
    }

    /// <summary>A new game, or a save made before the section was there.</summary>
    public virtual void Reset()
    {
    }
}
