namespace Straylight.Framework.Elements.Tree;

/// <summary>The style an element has while certain of its rules hold, a bit for each.</summary>
internal struct StyleVariant
{
    public ulong Holding;

    /// <summary>The row of the <see cref="StyleTable"/>.</summary>
    public int Style;
}
