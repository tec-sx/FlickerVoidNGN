using System.Numerics;

namespace Straylight.Extensions.Terrain;

/// <summary>A path or an area drawn by hand in a scene, as its row says it, in its entity's space.</summary>
internal struct TerrainShape
{
    /// <summary>A path's points, or an outline's, which have no height of their own.</summary>
    public Vector3[] Points;

    /// <summary>A path's whole width at each point; empty when it is <see cref="Width"/> all along.</summary>
    public float[] Widths;
    public float Width;
    public float Height;
    public float Bank;
    public TerrainModifierModeType Mode;
    public string Layer;
    public bool IsHole;

    /// <summary>Where its entity stood when it was laid; all zeros while it is not, which no entity's place is.</summary>
    public Matrix4x4 Place;
}
