using System;
using System.Numerics;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Map;

/// <summary>
/// One picture of a map and the ground it covers (a floor of a building, the streets of a town): <c>bounds</c> are the west, north,
/// east and south edges as world X and Z, the picture's top north (-Z) and its right edge east (+X); a layer may cover only the
/// heights between <c>minHeight</c> and <c>maxHeight</c>, so floors of one building share ground.
/// </summary>
public sealed class MapLayer
{
    public string Name = string.Empty;
    public LocalizedText DisplayName;
    public string Image = string.Empty;
    public float[] Bounds = new float[] { -500, -500, 500, 500 };
    public bool LimitHeight;
    public float MinHeight = -10;
    public float MaxHeight = 10;

    /// <summary>Whether the bounds are four finite edges with ground between them, whichever way round.</summary>
    internal bool HasBounds()
    {
        float[]? edges = Bounds;
        if (edges is null || edges.Length != 4)
        {
            return false;
        }

        for (int i = 0; i < 4; i++)
        {
            if (!float.IsFinite(edges[i]))
            {
                return false;
            }
        }

        return edges[0] != edges[2] && edges[1] != edges[3];
    }

    public bool ContainsGround(Vector3 point)
    {
        return point.X >= Bounds[0] && point.X <= Bounds[2] && point.Z >= Bounds[1] && point.Z <= Bounds[3];
    }

    public bool Contains(Vector3 point)
    {
        if (!ContainsGround(point))
        {
            return false;
        }

        return !LimitHeight || (point.Y >= MinHeight && point.Y <= MaxHeight);
    }

    /// <summary>Where a point lies on the picture, from 0 to 1 across and down.</summary>
    public Vector2 ToPicture(Vector3 point)
    {
        float width = Bounds[2] - Bounds[0];
        float depth = Bounds[3] - Bounds[1];
        return new Vector2((point.X - Bounds[0]) / width, (point.Z - Bounds[1]) / depth);
    }

    /// <summary>The world's point at a place on the picture, at the height given.</summary>
    public Vector3 ToWorld(Vector2 picture, float height)
    {
        float width = Bounds[2] - Bounds[0];
        float depth = Bounds[3] - Bounds[1];
        return new Vector3(Bounds[0] + (picture.X * width), height, Bounds[1] + (picture.Y * depth));
    }

    /// <summary>The metres one unit of the picture's width spans, at the least 1.</summary>
    public float Width
    {
        get
        {
            return MathF.Max(1, Bounds[2] - Bounds[0]);
        }
    }
}
