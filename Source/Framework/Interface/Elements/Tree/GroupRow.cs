using System.Numerics;
using Straylight.Framework.Elements.Controls;

namespace Straylight.Framework.Elements.Tree;

/// <summary>Shapes painted that move as one: whose place they follow, and the group they are in on the list.</summary>
internal struct GroupRow
{
    /// <summary>The element that moves them; none for a view's own place, and for what is only cut off.</summary>
    public int Node;

    /// <summary>The row of the one they lie in.</summary>
    public int Around;

    /// <summary>The control that moves them, and which of what lies in it they are; null for what no control moves.</summary>
    public ActingControl? Control;
    public int Part;

    /// <summary>The element's place and size among what it lies in.</summary>
    public Vector2 Position;
    public Vector2 Size;

    /// <summary>Where they are on the target now, and how solid.</summary>
    public Matrix3x2 Place;
    public float Opacity;

    public int Group;
    public int Clip;
    public int Warp;

    /// <summary>Whether neither it nor what it lies in is on its way somewhere.</summary>
    public bool IsStill;
}
