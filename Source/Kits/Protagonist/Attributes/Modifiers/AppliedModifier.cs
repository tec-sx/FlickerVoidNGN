using Straylight.Framework.Rules;

namespace Straylight.Kits.Attributes.Modifiers;

/// <summary>A modifier on one sheet: what it is, what gave it, its level, whether it is awake, and what is left of it.</summary>
public struct AppliedModifier
{
    /// <summary>The hour of one that no hour ends.</summary>
    public const double Never = double.MaxValue;

    public ModifierDefinition Definition;

    /// <summary>What gave it; none for one chosen or given by nothing in particular.</summary>
    public Tag Source;

    public int Level;

    /// <summary>How many more checks may count it; 0 when uses don't end it.</summary>
    public int UsesLeft;

    /// <summary>When it ends, as the world clock's <c>TotalHours</c>; <see cref="Never"/> when no hour ends it.</summary>
    public double EndsAtHour;

    public bool IsAwake;

    /// <summary>A bit for each line whose own conditions hold.</summary>
    internal int AwakeLines;

    /// <summary>Whether it is awake and the line's conditions hold.</summary>
    public readonly bool IsLineAwake(int line)
    {
        return IsAwake && (AwakeLines & (1 << line)) != 0;
    }
}
