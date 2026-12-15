using System;
using System.Numerics;
using DotRecast.Core;
using DotRecast.Core.Numerics;
using DotRecast.Recast;
using Straylight.Framework.Gameplay.Physics;

namespace Straylight.Framework.Gameplay.Navigation;

/// <summary>
/// Builds one tile's polygons from the triangles of the ground around it, with Recast: the triangles are laid into a grid of cells,
/// the cells a walker fits on are kept and shrunk by its radius, cut into regions and traced into convex polygons. A build reads only
/// what it is given and writes only its own result, so several run at once on the workers.
/// </summary>
internal sealed class TileBuilder
{
    private readonly RcConfig _config;
    private readonly float _tileSize;
    private readonly float _border;

    public TileBuilder(NavigationOptions options)
    {
        float cell = options.CellSize;
        float area = cell * cell;
        int border = RcConfig.CalcBorder(options.WalkerRadius, cell);
        RcAreaModification walkable = new RcAreaModification(RcRecast.RC_WALKABLE_AREA);
        _config = new RcConfig(
            true, options.TileCells, options.TileCells, border, RcPartition.LAYERS, cell, cell * 0.5f, options.MaxSlope,
            options.WalkerHeight, options.WalkerRadius, options.StepHeight, 8 * 8 * area, 20 * 20 * area, 12, 1.3f,
            NavigationTile.MaxCorners, 6, 1, true, true, true, walkable, false);
        _tileSize = options.TileSize;
        _border = border * cell;
        Margin = _border + cell;
        Height = options.WalkerHeight;
    }

    /// <summary>How far past a tile's sides the ground is read for it.</summary>
    public float Margin { get; }

    /// <summary>The room kept above the highest ground read.</summary>
    public float Height { get; }

    /// <summary>The tile's polygons over the triangles given, which reach <see cref="Margin"/> past its sides; empty when none is walkable.</summary>
    public void Build(int tileX, int tileZ, TriangleList triangles, NavigationTileData into)
    {
        into.PolygonCount = 0;
        into.PointCount = 0;
        if (triangles.TriangleCount == 0)
        {
            return;
        }

        float low = float.MaxValue;
        float high = float.MinValue;
        float[] points = triangles.Points;
        int pointFloats = triangles.PointCount * 3;
        for (int i = 1; i < pointFloats; i += 3)
        {
            float y = points[i];
            if (y < low)
            {
                low = y;
            }

            if (y > high)
            {
                high = y;
            }
        }

        RcContext context = new RcContext();
        RcVec3f min = new RcVec3f(tileX * _tileSize, low - 1, tileZ * _tileSize);
        RcVec3f max = new RcVec3f(min.X + _tileSize, high + Height, min.Z + _tileSize);
        RcBuilderConfig tile = new RcBuilderConfig(_config, min, max, 0, 0);
        RcHeightfield solid = new RcHeightfield(tile.width, tile.height, tile.bmin, tile.bmax, _config.Cs, _config.Ch, _config.BorderSize);
        int count = triangles.TriangleCount;
        int[] indices = triangles.Indices;
        int[] areas = RcRecast.MarkWalkableTriangles(context, _config.WalkableSlopeAngle, points, indices, count, _config.WalkableAreaMod);
        RcRasterizations.RasterizeTriangles(context, points, indices, areas, count, solid, _config.WalkableClimb);
        FillSolids(triangles, solid, _config.WalkableClimb);
        RcBuilder builder = new RcBuilder();
        RcBuilderResult result = builder.Build(context, 0, 0, null, _config, solid, false);
        Take(result.Mesh, into);
    }

    // Recast lays out only a shape's faces; a closed shape is filled from its lowest face to its highest in each cell its middle is
    // over, so the floor under a box is never ground.
    private static void FillSolids(TriangleList triangles, RcHeightfield solid, int mergeThreshold)
    {
        float[] points = triangles.Points;
        int[] indices = triangles.Indices;
        float cell = solid.cs;
        float layer = solid.ch;
        float originX = solid.bmin.X;
        float originY = solid.bmin.Y;
        float originZ = solid.bmin.Z;
        for (int s = 0; s < triangles.SolidCount; s++)
        {
            int first = triangles.Solids[s * 2];
            int count = triangles.Solids[s * 2 + 1];
            float minX = float.MaxValue;
            float minZ = float.MaxValue;
            float maxX = float.MinValue;
            float maxZ = float.MinValue;
            for (int i = first * 3; i < (first + count) * 3; i++)
            {
                int at = indices[i] * 3;
                minX = MathF.Min(minX, points[at]);
                maxX = MathF.Max(maxX, points[at]);
                minZ = MathF.Min(minZ, points[at + 2]);
                maxZ = MathF.Max(maxZ, points[at + 2]);
            }

            int firstX = Math.Max(0, (int)MathF.Floor((minX - originX) / cell));
            int lastX = Math.Min(solid.width - 1, (int)MathF.Floor((maxX - originX) / cell));
            int firstZ = Math.Max(0, (int)MathF.Floor((minZ - originZ) / cell));
            int lastZ = Math.Min(solid.height - 1, (int)MathF.Floor((maxZ - originZ) / cell));
            for (int z = firstZ; z <= lastZ; z++)
            {
                float middleZ = originZ + (z + 0.5f) * cell;
                for (int x = firstX; x <= lastX; x++)
                {
                    float middleX = originX + (x + 0.5f) * cell;
                    float low = float.MaxValue;
                    float high = float.MinValue;
                    for (int t = first; t < first + count; t++)
                    {
                        float height;
                        if (HeightOver(points, indices, t, middleX, middleZ, out height))
                        {
                            low = MathF.Min(low, height);
                            high = MathF.Max(high, height);
                        }
                    }

                    if (high <= low)
                    {
                        continue;
                    }

                    int bottom = Math.Clamp((int)MathF.Floor((low - originY) / layer), 0, RcRecast.RC_SPAN_MAX_HEIGHT);
                    int top = Math.Clamp((int)MathF.Ceiling((high - originY) / layer), bottom + 1, RcRecast.RC_SPAN_MAX_HEIGHT);
                    RcRasterizations.AddSpan(solid, x, z, bottom, top, RcRecast.RC_NULL_AREA, mergeThreshold);
                }
            }
        }
    }

    // The height of a triangle over a point seen from above, when the point is within it.
    private static bool HeightOver(float[] points, int[] indices, int triangle, float x, float z, out float height)
    {
        int a = indices[triangle * 3] * 3;
        int b = indices[triangle * 3 + 1] * 3;
        int c = indices[triangle * 3 + 2] * 3;
        float abx = points[b] - points[a];
        float abz = points[b + 2] - points[a + 2];
        float acx = points[c] - points[a];
        float acz = points[c + 2] - points[a + 2];
        float apx = x - points[a];
        float apz = z - points[a + 2];
        float denominator = abx * acz - abz * acx;
        height = 0;
        if (MathF.Abs(denominator) < 1e-9f)
        {
            return false;
        }

        float u = (apx * acz - apz * acx) / denominator;
        float v = (abx * apz - abz * apx) / denominator;
        if (u < -1e-5f || v < -1e-5f || u + v > 1 + 1e-5f)
        {
            return false;
        }

        height = points[a + 1] + (points[b + 1] - points[a + 1]) * u + (points[c + 1] - points[a + 1]) * v;
        return true;
    }

    private static void Take(RcPolyMesh mesh, NavigationTileData into)
    {
        int polygons = 0;
        for (int p = 0; p < mesh.npolys; p++)
        {
            if (mesh.areas[p] != RcRecast.RC_NULL_AREA)
            {
                polygons++;
            }
        }

        if (polygons == 0)
        {
            return;
        }

        int points = mesh.nverts;
        if (into.Points.Length < points)
        {
            into.Points = new Vector3[points];
        }

        if (into.CornerCounts.Length < polygons)
        {
            into.Corners = new int[polygons * NavigationTile.MaxCorners];
            into.Neighbours = new int[polygons * NavigationTile.MaxCorners];
            into.CornerCounts = new byte[polygons];
            into.Lows = new Vector3[polygons];
            into.Highs = new Vector3[polygons];
        }

        float cell = mesh.cs;
        float layer = mesh.ch;
        Vector3 origin = new Vector3(mesh.bmin.X, mesh.bmin.Y, mesh.bmin.Z);
        int[] verts = mesh.verts;
        for (int v = 0; v < points; v++)
        {
            Vector3 offset = new Vector3(verts[v * 3] * cell, verts[v * 3 + 1] * layer, verts[v * 3 + 2] * cell);
            into.Points[v] = origin + offset;
        }

        // Recast numbers polygons with the null ones among them; neighbours are renumbered to the kept polygons.
        Span<int> kept = mesh.npolys <= 1024 ? stackalloc int[mesh.npolys] : new int[mesh.npolys];
        int next = 0;
        for (int p = 0; p < mesh.npolys; p++)
        {
            if (mesh.areas[p] != RcRecast.RC_NULL_AREA)
            {
                kept[p] = next;
                next++;
            }
            else
            {
                kept[p] = -1;
            }
        }

        int sides = mesh.nvp;
        int[] polys = mesh.polys;
        for (int p = 0; p < mesh.npolys; p++)
        {
            int polygon = kept[p];
            if (polygon < 0)
            {
                continue;
            }

            int start = p * sides * 2;
            int corners = 0;
            Vector3 low = new Vector3(float.MaxValue);
            Vector3 high = new Vector3(float.MinValue);
            for (int j = 0; j < sides; j++)
            {
                int vertex = polys[start + j];
                if (vertex == RcRecast.RC_MESH_NULL_IDX)
                {
                    break;
                }

                into.Corners[polygon * NavigationTile.MaxCorners + j] = vertex;
                Vector3 point = into.Points[vertex];
                low = Vector3.Min(low, point);
                high = Vector3.Max(high, point);
                int neighbour = polys[start + sides + j];
                int written = NavigationTile.Wall;
                if ((neighbour & 0x8000) != 0)
                {
                    int side = neighbour & 0xf;
                    if (side <= 3)
                    {
                        written = NavigationTile.FirstOpening - side;
                    }
                }
                else if (neighbour != RcRecast.RC_MESH_NULL_IDX && kept[neighbour] >= 0)
                {
                    written = kept[neighbour];
                }

                into.Neighbours[polygon * NavigationTile.MaxCorners + j] = written;
                corners++;
            }

            into.CornerCounts[polygon] = (byte)corners;
            into.Lows[polygon] = low;
            into.Highs[polygon] = high;
        }

        into.PolygonCount = polygons;
        into.PointCount = points;
    }
}
