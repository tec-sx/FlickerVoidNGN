using System.Numerics;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Tree;

/// <summary>What an element is painted with that comes from those around it.</summary>
internal struct PaintContext
{
    /// <summary>The row of the group, its number on the list, and the clip.</summary>
    public int Row;
    public int Group;
    public int Clip;

    /// <summary>Where the element around lies in the group.</summary>
    public Vector2 Origin;

    /// <summary>The colour of texts and icons.</summary>
    public PaintColor Color;

    /// <summary>Whether the pointer goes through all of it.</summary>
    public bool IsThrough;
}
