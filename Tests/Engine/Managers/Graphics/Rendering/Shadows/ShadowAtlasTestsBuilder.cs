using System.Collections.Generic;
using Straylight.Engine.Managers.Graphics.Rendering.Shadows;


namespace Straylight.Engine.Managers.Graphics.Tests.Rendering.Shadows;

/// <summary>Builds an empty shadow atlas.</summary>
internal sealed class ShadowAtlasTestsBuilder
{
    public ShadowAtlas Build()
    {
        return new ShadowAtlas();
    }

    public static List<ShadowTile> AllocateAll(ShadowAtlas atlas)
    {
        List<ShadowTile> tiles = new List<ShadowTile>();
        ShadowTile tile;
        while (atlas.TryAllocate(out tile))
        {
            tiles.Add(tile);
        }

        return tiles;
    }

    public static bool Overlaps(ShadowTile a, ShadowTile b)
    {
        bool apartX = a.X + a.Size <= b.X || b.X + b.Size <= a.X;
        bool apartY = a.Y + a.Size <= b.Y || b.Y + b.Size <= a.Y;
        return !apartX && !apartY;
    }
}
