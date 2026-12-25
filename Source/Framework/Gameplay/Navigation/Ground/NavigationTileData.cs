using System;
using System.Numerics;

namespace Straylight.Framework.Navigation.Ground;

/// <summary>The polygons a tile build made, in the tile's own form, handed from the worker that built them to the tile on the main thread.</summary>
internal sealed class NavigationTileData
{
    public int PolygonCount;
    public int PointCount;
    public Vector3[] Points = Array.Empty<Vector3>();
    public int[] Corners = Array.Empty<int>();
    public byte[] CornerCounts = Array.Empty<byte>();
    public byte[] Kinds = Array.Empty<byte>();
    public int[] Neighbours = Array.Empty<int>();
    public Vector3[] Lows = Array.Empty<Vector3>();
    public Vector3[] Highs = Array.Empty<Vector3>();
}
