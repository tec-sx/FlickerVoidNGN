using System.Collections.Generic;

namespace Straylight.Framework.Elements.Tree;

/// <summary>Elements that are made and taken away together: a view's own, or those of one item of a list.</summary>
internal sealed class PlanBlock
{
    /// <summary>The list's element in the block around, as the view counts them; none for the view's own block.</summary>
    public readonly int Host;

    /// <summary>The block the host lies in.</summary>
    public readonly int Around;

    /// <summary>Its elements in the order written.</summary>
    public readonly List<PlanNode> Nodes = new List<PlanNode>();

    /// <summary>The models they read, each after those it comes from.</summary>
    public readonly List<PlanScope> Scopes = new List<PlanScope>();

    /// <summary>Those of its elements that hold other blocks.</summary>
    public readonly List<int> Hosts = new List<int>();

    /// <summary>Those that act by themselves.</summary>
    public readonly List<int> Acting = new List<int>();

    public PlanBlock(int host, int around)
    {
        Host = host;
        Around = around;
    }
}
