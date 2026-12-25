using System.Numerics;

using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Paint;

/// <summary>Where a ray first meets what the view shows (<see cref="SurfacePicker"/>).</summary>
public struct SurfaceHit
{
    /// <summary>Whose look it met, or the ground's entity; none where it met nothing.</summary>
    public Entity Entity;

    public Vector3 Point;

    /// <summary>The way the surface itself faces, of length 1: away from the viewer where a look drawn on both sides is met from its back.</summary>
    public Vector3 Normal;

    public float Distance;

    /// <summary>The number of the mesh's part it met, by which its look has a material each.</summary>
    public int Part;

    /// <summary>It met the terrain.</summary>
    public bool IsGround;
}
