namespace Straylight.Framework.Elements.Tree;

/// <summary>An element to come back to later: once it was taken away, another in its place is not taken for it.</summary>
internal readonly struct ElementHandle
{
    public static readonly ElementHandle None = new ElementHandle(ElementTree.None, 0);

    public readonly int Node;

    /// <summary>How often the place had been used when it was this one's.</summary>
    public readonly int Use;

    public ElementHandle(int node, int use)
    {
        Node = node;
        Use = use;
    }
}
