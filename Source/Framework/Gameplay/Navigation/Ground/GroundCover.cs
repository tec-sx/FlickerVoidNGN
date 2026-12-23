using System;
using System.Numerics;
using DotRecast.Recast;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Navigation.Ground;

/// <summary>One owner's cover as the tile builders read it: it never changes once made.</summary>
internal sealed class GroundCover
{
    public readonly Entity Owner;
    public readonly Bounds Box;

    private readonly NavigationCover _cover;
    private readonly float[] _heights;

    public GroundCover(Entity owner, in NavigationCover cover, float[] heights)
    {
        Owner = owner;
        _cover = cover;
        _heights = heights;
        Vector3 min = new Vector3(cover.X, 0, cover.Z);
        Vector3 max = new Vector3(cover.X + (cover.Width * cover.Cell), 0, cover.Z + (cover.Depth * cover.Cell));
        Box = new Bounds(min, max);
    }

    /// <summary>Gives the highest walkable ground under the cover in each of the tile's cells its kind; of two covers the deeper kind stays.</summary>
    public void Mark(RcHeightfield solid)
    {
        for (int z = 0; z < solid.height; z++)
        {
            float middleZ = solid.bmin.Z + ((z + 0.5f) * solid.cs);
            int row = (int)MathF.Floor((middleZ - _cover.Z) / _cover.Cell);
            if (row < 0 || row >= _cover.Depth)
            {
                continue;
            }

            for (int x = 0; x < solid.width; x++)
            {
                float middleX = solid.bmin.X + ((x + 0.5f) * solid.cs);
                int column = (int)MathF.Floor((middleX - _cover.X) / _cover.Cell);
                if (column < 0 || column >= _cover.Width)
                {
                    continue;
                }

                float height = _heights[(row * _cover.Width) + column];
                RcSpan? found = null;
                float depth = 0;
                for (RcSpan? span = solid.spans[(z * solid.width) + x]; span is not null; span = span.next)
                {
                    float top = solid.bmin.Y + (span.smax * solid.ch);
                    if (top > height)
                    {
                        break;
                    }

                    found = span;
                    depth = height - top;
                }

                if (found is null || found.area == RcRecast.RC_NULL_AREA)
                {
                    continue;
                }

                if (depth > _cover.DeepDepth && _cover.DeepKind != 0)
                {
                    found.area = _cover.DeepKind == NavigationAreas.NoGround ? RcRecast.RC_NULL_AREA : _cover.DeepKind;
                }
                else if (depth > _cover.ShallowDepth && _cover.ShallowKind != 0 && found.area == RcRecast.RC_WALKABLE_AREA)
                {
                    found.area = _cover.ShallowKind;
                }
            }
        }
    }
}
