using System;
using System.Numerics;

using Straylight.Editor.Core.Overlays;
using Straylight.Extensions.Terrain;

namespace Straylight.Editor.Core.Landscape;

/// <summary>The marks Landscape's tools draw over the ground, in the colours of the editor's selection.</summary>
public static class LandscapeMarks
{
    /// <summary>What is in hand.</summary>
    public static readonly Vector4 Hot = EditorIcons.SelectedColor;

    /// <summary>What a drag will come to, and where a shape ends in the ground.</summary>
    public static readonly Vector4 Guide = new Vector4(1, 0.86f, 0.62f, 0.7f);

    /// <summary>The middle of a point that is not in hand.</summary>
    public static readonly Vector4 Cold = new Vector4(0.12f, 0.1f, 0.08f, 0.9f);

    private const int RingPoints = 48;

    // Tiles whose borders show each way from the view's middle, and the pieces of a border.
    private const int TilesShown = 8;
    private const int TilePieces = 8;

    private static readonly Vector4 _tile = new Vector4(1, 1, 1, 0.45f);

    /// <summary>A flat ring.</summary>
    public static void AddRing(OverlayBuilder overlay, Vector3 centre, float radius, Vector4 color)
    {
        Span<Vector3> points = stackalloc Vector3[RingPoints];
        for (int i = 0; i < RingPoints; i++)
        {
            float angle = MathF.Tau * i / RingPoints;
            Vector3 away = new Vector3(MathF.Cos(angle), 0, MathF.Sin(angle));
            points[i] = centre + (away * radius);
        }

        overlay.AddLoop(points, color, OverlayLines.Thin, true);
    }

    /// <summary>A line laid on the ground, in steps of about a metre and 64 at the most, lifted so it does not sink into it.</summary>
    public static void AddDraped(OverlayBuilder overlay, LandscapeMode mode, Vector3 from, Vector3 to, Vector4 color, float width, bool isDashed = false)
    {
        float length = Vector3.Distance(from, to);
        int steps = Math.Clamp((int)MathF.Ceiling(length), 1, 64);
        Vector3 last = Drape(mode, from);
        for (int i = 1; i <= steps; i++)
        {
            Vector3 place = Vector3.Lerp(from, to, (float)i / steps);
            Vector3 next = Drape(mode, place);
            if (isDashed)
            {
                overlay.AddDashedLine(last, next, color, width);
            }
            else
            {
                overlay.AddLine(last, next, color, width);
            }

            last = next;
        }
    }

    /// <summary>The borders of the ground's tiles round a place, laid on it.</summary>
    public static void AddTiles(OverlayBuilder overlay, LandscapeMode mode, TerrainTable table, Vector3 middle)
    {
        float tile = table.Cell * TerrainDocument.TileCells;
        int column = (int)MathF.Floor((middle.X - table.Origin.X) / tile);
        int row = (int)MathF.Floor((middle.Z - table.Origin.Z) / tile);
        int firstX = Math.Max(column - TilesShown, 0);
        int firstZ = Math.Max(row - TilesShown, 0);
        int lastX = Math.Min(column + TilesShown, table.Head.TilesX);
        int lastZ = Math.Min(row + TilesShown, table.Head.TilesZ);
        for (int z = firstZ; z <= lastZ; z++)
        {
            for (int x = firstX; x <= lastX; x++)
            {
                Vector3 corner = table.Origin + new Vector3(x * tile, 0, z * tile);
                if (x < lastX)
                {
                    AddBorder(overlay, mode, corner, new Vector3(tile, 0, 0));
                }

                if (z < lastZ)
                {
                    AddBorder(overlay, mode, corner, new Vector3(0, 0, tile));
                }
            }
        }
    }

    private static void AddBorder(OverlayBuilder overlay, LandscapeMode mode, Vector3 corner, Vector3 side)
    {
        Vector3 last = Drape(mode, corner);
        for (int i = 1; i <= TilePieces; i++)
        {
            Vector3 place = corner + (side * i / TilePieces);
            Vector3 next = Drape(mode, place);
            overlay.AddLine(last, next, _tile, OverlayLines.Thin);
            last = next;
        }
    }

    private static Vector3 Drape(LandscapeMode mode, Vector3 place)
    {
        float height = mode.GetHeight(place.X, place.Z, place.Y);
        return new Vector3(place.X, height + 0.03f, place.Z);
    }
}
