using System;
using System.Numerics;

namespace Straylight.Framework.Navigation.Ground;

/// <summary>
/// One square of the walkable ground: convex polygons of up to six corners, each edge a wall, a way into another polygon of the
/// tile, or an opening onto the next tile; the links between polygons, rebuilt when the tile or one beside it changes; and the
/// columns a path search keeps per polygon, stamped so a new search needs no clearing.
/// </summary>
internal sealed class NavigationTile
{
    public const int MaxCorners = 6;

    /// <summary>An edge's neighbour that is a wall.</summary>
    public const int Wall = -1;

    // An edge's neighbour that opens onto the next tile is -2 - side: 0 toward -x, 1 toward +z, 2 toward +x, 3 toward -z.
    public const int FirstOpening = -2;

    public int X;
    public int Z;
    public readonly int Slot;

    /// <summary>Whether its ground was built since it was put here; one never built is asked for ahead of those that changed.</summary>
    public bool IsBuilt;

    /// <summary>The job building it, null when none is; a change meanwhile waits until that one is done.</summary>
    public TileJob? Job;

    /// <summary>Raised each time the tile is built again, so a polygon kept from before is known to be gone.</summary>
    public int Stamp;

    /// <summary>When the tile's ground last changed; it is built again once it has stayed still a while.</summary>
    public double ChangedAt;
    public bool IsDirty;
    public bool IsQueued;

    /// <summary>The relinking round the tile was last put in, so a round links it once.</summary>
    public int RelinkStamp;

    public int PolygonCount;
    public Vector3[] Points = Array.Empty<Vector3>();
    public int PointCount;

    /// <summary>Per polygon, <see cref="MaxCorners"/> point indices of which the first <see cref="CornerCounts"/> are used.</summary>
    public int[] Corners = Array.Empty<int>();
    public byte[] CornerCounts = Array.Empty<byte>();

    /// <summary>Per polygon, its kind of ground (<see cref="NavigationAreas"/>).</summary>
    public byte[] Kinds = Array.Empty<byte>();

    /// <summary>Per polygon and edge (from corner i to corner i + 1): a polygon of this tile, <see cref="Wall"/>, or an opening.</summary>
    public int[] Neighbours = Array.Empty<int>();

    /// <summary>Per polygon, the lowest corner across and its lowest height, and the highest.</summary>
    public Vector3[] Lows = Array.Empty<Vector3>();
    public Vector3[] Highs = Array.Empty<Vector3>();

    public NavigationLink[] Links = Array.Empty<NavigationLink>();
    public int LinkCount;
    public int[] FirstLinks = Array.Empty<int>();
    public int[] LinkCounts = Array.Empty<int>();

    // A path search's columns, valid where the stamp is the search's.
    public int[] SearchStamps = Array.Empty<int>();
    public float[] Costs = Array.Empty<float>();
    public float[] Totals = Array.Empty<float>();
    public int[] Parents = Array.Empty<int>();
    public int[] Crossings = Array.Empty<int>();
    public Vector3[] Entries = Array.Empty<Vector3>();
    public bool[] Closed = Array.Empty<bool>();

    public NavigationTile(int slot)
    {
        Slot = slot;
    }

    public Vector3 GetCorner(int polygon, int corner)
    {
        return Points[Corners[polygon * MaxCorners + corner]];
    }

    /// <summary>
    /// Takes the polygons built for it in place of its own, and hands its old arrays to the build's data for the next build; links
    /// are made apart, once its neighbours are known.
    /// </summary>
    public void Take(NavigationTileData data)
    {
        PolygonCount = data.PolygonCount;
        PointCount = data.PointCount;
        Vector3[] points = Points;
        Points = data.Points;
        data.Points = points;
        int[] corners = Corners;
        Corners = data.Corners;
        data.Corners = corners;
        byte[] cornerCounts = CornerCounts;
        CornerCounts = data.CornerCounts;
        data.CornerCounts = cornerCounts;
        byte[] kinds = Kinds;
        Kinds = data.Kinds;
        data.Kinds = kinds;
        int[] neighbours = Neighbours;
        Neighbours = data.Neighbours;
        data.Neighbours = neighbours;
        Vector3[] lows = Lows;
        Lows = data.Lows;
        data.Lows = lows;
        Vector3[] highs = Highs;
        Highs = data.Highs;
        data.Highs = highs;
        int count = PolygonCount;
        if (FirstLinks.Length < count)
        {
            FirstLinks = new int[count];
            LinkCounts = new int[count];
            SearchStamps = new int[count];
            Costs = new float[count];
            Totals = new float[count];
            Parents = new int[count];
            Crossings = new int[count];
            Entries = new Vector3[count];
            Closed = new bool[count];
        }

        LinkCount = 0;
        IsBuilt = true;
        Stamp++;
    }
}
