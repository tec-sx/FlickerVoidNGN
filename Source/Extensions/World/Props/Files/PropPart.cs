using System.Numerics;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Extensions.Props.Files;

/// <summary>One solid of a prop, in the prop's space. A part with no joint is one with its parent; one with a joint moves with all that is on it.</summary>
public struct PropPart
{
    /// <summary>Never given again in the file: entities, saves and rules hold on to it.</summary>
    public int Id;
    public string Name;
    public Solid Shape;
    public PropShapeType ShapeType;

    /// <summary>What a box and a wedge measure, and a cylinder by its radius and its height.</summary>
    public Vector3 Size;
    public float Bevel;

    /// <summary>A turned part's outline from its foot up, each a radius and a height; empty for any other.</summary>
    public Vector2[] Lathe;

    /// <summary>Of a cylinder or a turned part.</summary>
    public int Sides;

    /// <summary>How thick a turned part's wall is; 0 for a full one.</summary>
    public float Wall;

    /// <summary>From the shape's own space to the prop's.</summary>
    public Matrix4x4 Place;

    /// <summary>Its look by its number in the file.</summary>
    public int Look;

    /// <summary>Its own matter by its number in the matter table; -1 for the prop's.</summary>
    public int Matter;

    /// <summary>The part it is on by its number in the file; -1 for the prop itself.</summary>
    public int Parent;

    /// <summary>False for one that is drawn and touches nothing, as a tablecloth.</summary>
    public bool IsSolid;
    public PropJoint Joint;
}
