using System.Numerics;

namespace Straylight.Engine.Managers.Graphics.Rendering;

/// <summary>A view the shadow pass draws depth from into one atlas tile, and the run of the frame's caster rows that lie in it.</summary>
public struct ShadowView
{
    public Matrix4x4 ViewProjection;
    public ShadowTile Tile;
    public int FirstCaster;
    public int CasterCount;

    public ShadowView(in Matrix4x4 viewProjection, in ShadowTile tile)
    {
        ViewProjection = viewProjection;
        Tile = tile;
        FirstCaster = 0;
        CasterCount = 0;
    }
}
