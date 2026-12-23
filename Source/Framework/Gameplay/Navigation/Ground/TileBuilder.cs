using System;
using System.Buffers;
using System.Collections.Generic;
using System.Numerics;
using DotRecast.Core;
using DotRecast.Core.Numerics;
using DotRecast.Recast;
using Straylight.Framework.Physics.Shapes;

namespace Straylight.Framework.Navigation.Ground;

/// <summary>
/// Builds one tile's polygons from the triangles of the ground around it, with Recast: the triangles are laid into a grid of cells,
/// the cells a walker fits on are kept and shrunk by its radius, cut into regions and traced into convex polygons. A build reads only
/// what it is given and writes only its own result, so several run at once on the workers.
/// </summary>
internal sealed class TileBuilder
{
    /// <summary>How far past the layer under a corner a surface may be and still be the one it stands on.</summary>
    private const float SurfaceTolerance = 0.01f;

    private readonly RcConfig _config;
    private readonly RcConfig _coveredConfig;
    private readonly float _tileSize;
    private readonly float _border;

    public TileBuilder(NavigationOptions options)
    {
        float cell = options.CellSize;
        float area = cell * cell;
        int border = RcConfig.CalcBorder(options.WalkerRadius, cell);
        _config = Configure(options, border, 8 * 8 * area);
        // Ground is cut where its kind changes, and a narrow strip of a kind left out for its size would be a wall between the others.
        _coveredConfig = Configure(options, border, 4 * area);
        _tileSize = options.TileSize;
        _border = border * cell;
        Margin = _border + cell;
        Height = options.WalkerHeight;
    }

    /// <summary>How far past a tile's sides the ground is read for it.</summary>
    public float Margin { get; }

    /// <summary>The room kept above the highest ground read.</summary>
    public float Height { get; }

    private static RcConfig Configure(NavigationOptions options, int border, float leastRegion)
    {
        float cell = options.CellSize;
        RcAreaModification walkable = new RcAreaModification(RcRecast.RC_WALKABLE_AREA);
        return new RcConfig(
            true, options.TileCells, options.TileCells, border, RcPartition.LAYERS, cell, cell * 0.5f, options.MaxSlope,
            options.WalkerHeight, options.WalkerRadius, options.StepHeight, leastRegion, 20 * 20 * cell * cell, 12, 1.3f,
            NavigationTile.MaxCorners, 6, 1, false, false, true, walkable, false);
    }

    /// <summary>
    /// The tile's polygons over the triangles given, which reach <see cref="Margin"/> past its sides, each of one kind of ground by the
    /// covers over it; empty when none is walkable.
    /// </summary>
    public void Build(int tileX, int tileZ, TriangleList triangles, List<GroundCover> covers, NavigationTileData into)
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
        RcConfig config = _config;
        if (covers.Count > 0)
        {
            config = _coveredConfig;
            for (int i = 0; i < covers.Count; i++)
            {
                covers[i].Mark(solid);
            }
        }

        RcFilters.FilterLowHangingWalkableObstacles(context, config.WalkableClimb, solid);
        FilterLedges(solid, config.WalkableHeight, config.WalkableClimb);
        RcBuilder builder = new RcBuilder();
        RcBuilderResult result = builder.Build(context, 0, 0, null, config, solid, false);
        Take(result.Mesh, triangles, areas, into);
    }

    // Takes the ground from every span with a drop deeper than a step beside it. Recast's own filter also takes it where the ground
    // rises by more than a step over two cells, which is any slope over 37 degrees and many under it, whatever the options allow.
    private static void FilterLedges(RcHeightfield solid, int walkableHeight, int walkableClimb)
    {
        int width = solid.width;
        int height = solid.height;
        for (int z = 0; z < height; z++)
        {
            for (int x = 0; x < width; x++)
            {
                int cell = x + (z * width);
                bool rim = x == 0 || z == 0 || x == width - 1 || z == height - 1;
                for (RcSpan? span = solid.spans[cell]; span is not null; span = span.next)
                {
                    if (span.area == RcRecast.RC_NULL_AREA)
                    {
                        continue;
                    }

                    if (rim || Drops(span, solid.spans[cell - 1], walkableHeight, walkableClimb) || Drops(span, solid.spans[cell + 1], walkableHeight, walkableClimb) ||
                        Drops(span, solid.spans[cell - width], walkableHeight, walkableClimb) || Drops(span, solid.spans[cell + width], walkableHeight, walkableClimb))
                    {
                        span.area = RcRecast.RC_NULL_AREA;
                    }
                }
            }
        }
    }

    // Whether one who steps from the span into the column beside it, where there is room to, falls deeper than a step.
    private static bool Drops(RcSpan span, RcSpan? beside, int walkableHeight, int walkableClimb)
    {
        int floor = span.smax;
        int ceiling = CeilingOf(span);
        int underneath = RcRecast.RC_SPAN_MAX_HEIGHT;
        if (beside is not null)
        {
            underneath = beside.smin;
        }

        if (Math.Min(ceiling, underneath) - floor >= walkableHeight)
        {
            return true;
        }

        for (; beside is not null; beside = beside.next)
        {
            int room = Math.Min(ceiling, CeilingOf(beside)) - Math.Max(floor, beside.smax);
            if (room >= walkableHeight && beside.smax - floor < -walkableClimb)
            {
                return true;
            }
        }

        return false;
    }

    private static int CeilingOf(RcSpan span)
    {
        if (span.next is null)
        {
            return RcRecast.RC_SPAN_MAX_HEIGHT;
        }

        return span.next.smin;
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

    // Recast stands each corner on the top of the layer its ground is in, a layer above the ground or less; each is laid on the
    // highest walkable triangle under it within that layer. The triangles are sorted first into a grid over the corners, so a
    // corner tries only those over its cell.
    private static void LayOnSurfaces(TriangleList triangles, int[] areas, float layer, Span<Vector3> corners)
    {
        SurfaceCells cells = new SurfaceCells(corners);
        Span<int> starts = stackalloc int[SurfaceCells.Count + 1];
        Span<int> next = stackalloc int[SurfaceCells.Count];
        starts.Clear();
        SortSurfaces(triangles, areas, in cells, starts, next, null);
        for (int cell = 0; cell < SurfaceCells.Count; cell++)
        {
            starts[cell + 1] += starts[cell];
            next[cell] = starts[cell];
        }

        int[] entries = ArrayPool<int>.Shared.Rent(Math.Max(starts[SurfaceCells.Count], 1));
        SortSurfaces(triangles, areas, in cells, starts, next, entries);
        float[] points = triangles.Points;
        int[] indices = triangles.Indices;
        for (int i = 0; i < corners.Length; i++)
        {
            Vector3 corner = corners[i];
            int cell = cells.Find(corner.X, corner.Z);
            float best = float.MinValue;
            float lowest = corner.Y - layer - SurfaceTolerance;
            float highest = corner.Y + SurfaceTolerance;
            for (int e = starts[cell]; e < starts[cell + 1]; e++)
            {
                float height;
                if (HeightOver(points, indices, entries[e], corner.X, corner.Z, out height) && height >= lowest && height <= highest && height > best)
                {
                    best = height;
                }
            }

            if (best > float.MinValue)
            {
                corners[i] = new Vector3(corner.X, best, corner.Z);
            }
        }

        ArrayPool<int>.Shared.Return(entries);
    }

    // Counts the walkable triangles over each cell (with no entries) or writes them in their cells' places (with entries).
    private static void SortSurfaces(TriangleList triangles, int[] areas, in SurfaceCells cells, Span<int> starts, Span<int> next, int[]? entries)
    {
        float[] points = triangles.Points;
        int[] indices = triangles.Indices;
        int count = triangles.TriangleCount;
        for (int t = 0; t < count; t++)
        {
            if (areas[t] == RcRecast.RC_NULL_AREA)
            {
                continue;
            }

            int a = indices[t * 3] * 3;
            int b = indices[t * 3 + 1] * 3;
            int c = indices[t * 3 + 2] * 3;
            float lowX = MathF.Min(points[a], MathF.Min(points[b], points[c]));
            float highX = MathF.Max(points[a], MathF.Max(points[b], points[c]));
            float lowZ = MathF.Min(points[a + 2], MathF.Min(points[b + 2], points[c + 2]));
            float highZ = MathF.Max(points[a + 2], MathF.Max(points[b + 2], points[c + 2]));
            if (highX < cells.MinX || lowX > cells.MaxX || highZ < cells.MinZ || lowZ > cells.MaxZ)
            {
                continue;
            }

            int firstX = cells.Column(lowX);
            int lastX = cells.Column(highX);
            int firstZ = cells.Row(lowZ);
            int lastZ = cells.Row(highZ);
            for (int z = firstZ; z <= lastZ; z++)
            {
                for (int x = firstX; x <= lastX; x++)
                {
                    int cell = z * SurfaceCells.Side + x;
                    if (entries is null)
                    {
                        starts[cell + 1]++;
                    }
                    else
                    {
                        entries[next[cell]] = t;
                        next[cell]++;
                    }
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

    private static void Take(RcPolyMesh mesh, TriangleList triangles, int[] areas, NavigationTileData into)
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
            into.Kinds = new byte[polygons];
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

        LayOnSurfaces(triangles, areas, layer, into.Points.AsSpan(0, points));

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
            int area = mesh.areas[p];
            into.Kinds[polygon] = area == RcRecast.RC_WALKABLE_AREA ? (byte)0 : (byte)area;
            into.Lows[polygon] = low;
            into.Highs[polygon] = high;
        }

        into.PolygonCount = polygons;
        into.PointCount = points;
    }

    /// <summary>A grid of four cells a side over the corners of a tile, seen from above.</summary>
    private readonly struct SurfaceCells
    {
        public const int Side = 4;
        public const int Count = Side * Side;

        public readonly float MinX;
        public readonly float MinZ;
        public readonly float MaxX;
        public readonly float MaxZ;
        public readonly float SizeX;
        public readonly float SizeZ;

        public SurfaceCells(ReadOnlySpan<Vector3> corners)
        {
            float minX = float.MaxValue;
            float minZ = float.MaxValue;
            float maxX = float.MinValue;
            float maxZ = float.MinValue;
            for (int i = 0; i < corners.Length; i++)
            {
                minX = MathF.Min(minX, corners[i].X);
                minZ = MathF.Min(minZ, corners[i].Z);
                maxX = MathF.Max(maxX, corners[i].X);
                maxZ = MathF.Max(maxZ, corners[i].Z);
            }

            MinX = minX;
            MinZ = minZ;
            MaxX = maxX;
            MaxZ = maxZ;
            SizeX = MathF.Max((maxX - minX) / Side, 1e-3f);
            SizeZ = MathF.Max((maxZ - minZ) / Side, 1e-3f);
        }

        public int Column(float x)
        {
            int column = (int)((x - MinX) / SizeX);
            return Math.Clamp(column, 0, Side - 1);
        }

        public int Row(float z)
        {
            int row = (int)((z - MinZ) / SizeZ);
            return Math.Clamp(row, 0, Side - 1);
        }

        public int Find(float x, float z)
        {
            return Row(z) * Side + Column(x);
        }
    }
}
