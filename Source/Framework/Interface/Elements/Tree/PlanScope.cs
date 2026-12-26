using System.Collections.Generic;

namespace Straylight.Framework.Elements.Tree;

/// <summary>A model the elements of a block read, where it comes from, and what reads it.</summary>
internal sealed class PlanScope
{
    public readonly ScopeType Type;

    /// <summary>For one of a block around: how many blocks outward. The scope is <see cref="Source"/> there.</summary>
    public readonly int Outward;

    /// <summary>The scope it comes from, as its block counts them.</summary>
    public readonly int Source;

    /// <summary>For one a property gives: the part that reads it, among the source's.</summary>
    public readonly PlanPart? Part;

    /// <summary>All that reads a property of it, in the order of <see cref="PlanPart.Index"/>.</summary>
    public readonly List<PlanPart> Parts = new List<PlanPart>();

    public readonly List<PlanBinding> Bindings = new List<PlanBinding>();

    /// <summary>What the parts read, for each kind of model met so far.</summary>
    public readonly List<ScopeReader> Readers = new List<ScopeReader>();

    public PlanScope(ScopeType type, int outward, int source, PlanPart? part)
    {
        Type = type;
        Outward = outward;
        Source = source;
        Part = part;
    }
}
