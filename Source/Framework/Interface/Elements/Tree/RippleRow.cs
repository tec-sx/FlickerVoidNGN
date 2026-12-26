using System.Numerics;

namespace Straylight.Framework.Elements.Tree;

/// <summary>An element that was pressed not long ago: where, in its own units, and when.</summary>
internal struct RippleRow
{
    public ElementHandle Element;
    public Vector2 At;
    public float Start;
    public float Seconds;
}
