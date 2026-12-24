using System.Numerics;

namespace Straylight.Framework.Elements.Tree;

/// <summary>An element that stops the pointer, where it was painted.</summary>
internal struct HitRow
{
    public ElementHandle Element;

    /// <summary>The row of its group, and the clip it is cut off at or none.</summary>
    public int Group;
    public int Clip;

    public Vector2 Position;
    public Vector2 Size;
}
