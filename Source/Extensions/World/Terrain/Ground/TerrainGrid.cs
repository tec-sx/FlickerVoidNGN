using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Extensions.Terrain.Ground;

/// <summary>
/// The samples of one loaded ground, in tiles of 64 by 64 cells: what was sculpted and painted (the base), the final ground with the
/// modifiers laid over it, and what of each tile waits to be made. Its arrays never change size, so the final ground may be read
/// from any thread while the main thread changes it: a reader sees the old or the new sample. The square between the samples a
/// (its first corner), b (next in x), c (next in z) and d is the triangles a, c, d and a, d, b, as the ground's bodies split it.
/// </summary>
internal sealed class TerrainGrid
{
    /// <summary>Cells a side of a tile.</summary>
    public const int TileCells = 64;

    /// <summary>Samples a side of a tile, the last ones the next tile's first.</summary>
    public const int TileSamples = TileCells + 1;

    public const float LowestHeight = -2000;
    public const float HighestHeight = 8000;

    /// <summary>The tone that changes nothing, dry.</summary>
    public const uint NoTone = 0x00808080;

    /// <summary>The bit of a cell with no ground in it.</summary>
    public const byte Hole = 1;

    // How much of its colour wholly damp ground loses, as Ground.hlsl draws it.
    private const float DampDarkens = 0.45f;

    public readonly TerrainHead Head;
    public readonly TerrainSeason Season = new TerrainSeason();
    public readonly int TilesX;
    public readonly int TilesZ;
    public readonly int SamplesX;
    public readonly int SamplesZ;
    public readonly float Cell;

    /// <summary>The world place of the first sample, at height zero.</summary>
    public Vector3 Origin;

    public readonly float[] BaseHeights;
    public readonly float[] Heights;
    public readonly uint[] BaseControl;
    public readonly uint[] Control;
    public readonly uint[] Tone;
    public readonly byte[] BaseCells;
    public readonly byte[] Cells;

    // A row a tile.
    public readonly TileFlags[] Flags;
    public readonly float[] Lowest;
    public readonly float[] Highest;

    private readonly float _inverseCell;

    public TerrainGrid(TerrainHead head)
    {
        if (!TerrainHead.IsCell(head.Cell) || head.TilesX < 1 || head.TilesX > TerrainHead.MostTiles || head.TilesZ < 1 || head.TilesZ > TerrainHead.MostTiles)
        {
            throw new ArgumentException("A ground has 1 to 32 tiles a side and cells of 0.25, 0.5, 1 or 2 metres.", nameof(head));
        }

        Head = head;
        Season.Color(head.Layers);
        TilesX = head.TilesX;
        TilesZ = head.TilesZ;
        Cell = head.Cell;
        _inverseCell = 1 / Cell;
        SamplesX = (TilesX * TileCells) + 1;
        SamplesZ = (TilesZ * TileCells) + 1;
        int samples = SamplesX * SamplesZ;
        int cells = (SamplesX - 1) * (SamplesZ - 1);
        BaseHeights = new float[samples];
        Heights = new float[samples];
        BaseControl = new uint[samples];
        Control = new uint[samples];
        Tone = new uint[samples];
        Array.Fill(Tone, NoTone);
        BaseCells = new byte[cells];
        Cells = new byte[cells];
        Flags = new TileFlags[TilesX * TilesZ];
        Lowest = new float[Flags.Length];
        Highest = new float[Flags.Length];
    }

    /// <summary>The ground's box in the world, from its lowest to its highest final height.</summary>
    public Bounds Box
    {
        get
        {
            float lowest = float.MaxValue;
            float highest = float.MinValue;
            for (int tile = 0; tile < Lowest.Length; tile++)
            {
                lowest = MathF.Min(lowest, Lowest[tile]);
                highest = MathF.Max(highest, Highest[tile]);
            }

            SampleArea whole = new SampleArea(0, 0, SamplesX - 1, SamplesZ - 1);
            return BoxOf(in whole, lowest, highest);
        }
    }

    public bool TryGetHeight(float x, float z, out float height)
    {
        height = 0;
        int cellX;
        int cellZ;
        float shareX;
        float shareZ;
        if (!TryFindCell(x, z, out cellX, out cellZ, out shareX, out shareZ))
        {
            return false;
        }

        int first = (cellZ * SamplesX) + cellX;
        float a = Heights[first];
        float d = Heights[first + SamplesX + 1];
        if (shareX >= shareZ)
        {
            float b = Heights[first + 1];
            height = Origin.Y + a + ((b - a) * shareX) + ((d - b) * shareZ);
            return true;
        }

        float c = Heights[first + SamplesX];
        height = Origin.Y + a + ((d - c) * shareX) + ((c - a) * shareZ);
        return true;
    }

    public bool TryGetNormal(float x, float z, out Vector3 normal)
    {
        normal = Vector3.UnitY;
        int cellX;
        int cellZ;
        float shareX;
        float shareZ;
        if (!TryFindCell(x, z, out cellX, out cellZ, out shareX, out shareZ))
        {
            return false;
        }

        Vector3 a = GetSampleNormal(cellX, cellZ);
        Vector3 b = GetSampleNormal(cellX + 1, cellZ);
        Vector3 c = GetSampleNormal(cellX, cellZ + 1);
        Vector3 d = GetSampleNormal(cellX + 1, cellZ + 1);
        Vector3 blended = Blend(a, b, c, d, shareX, shareZ);
        normal = Vector3.Normalize(blended);
        return true;
    }

    /// <summary>The final ground's normal at a sample, by the samples on either side of it; at the rim by the one there is.</summary>
    public Vector3 GetSampleNormal(int sampleX, int sampleZ)
    {
        int west = Math.Max(sampleX - 1, 0);
        int east = Math.Min(sampleX + 1, SamplesX - 1);
        int north = Math.Max(sampleZ - 1, 0);
        int south = Math.Min(sampleZ + 1, SamplesZ - 1);
        int row = sampleZ * SamplesX;
        float riseX = (Heights[row + east] - Heights[row + west]) / ((east - west) * Cell);
        float riseZ = (Heights[(south * SamplesX) + sampleX] - Heights[(north * SamplesX) + sampleX]) / ((south - north) * Cell);
        Vector3 way = new Vector3(-riseX, 1, -riseZ);
        return Vector3.Normalize(way);
    }

    /// <summary>Whether a sample has no ground round it: every cell it is a corner of is a hole.</summary>
    public bool IsInHole(int sampleX, int sampleZ)
    {
        int west = Math.Max(sampleX - 1, 0);
        int east = Math.Min(sampleX, SamplesX - 2);
        int north = Math.Max(sampleZ - 1, 0) * (SamplesX - 1);
        int south = Math.Min(sampleZ, SamplesZ - 2) * (SamplesX - 1);
        return (Cells[north + west] & Cells[north + east] & Cells[south + west] & Cells[south + east] & Hole) != 0;
    }

    /// <summary>The final layers' weights by their numbers, summing to 1; how many layers there are, or 0 where there is no ground.</summary>
    public int GetLayerWeights(float x, float z, Span<float> weights)
    {
        int cellX;
        int cellZ;
        float shareX;
        float shareZ;
        if (!TryFindCell(x, z, out cellX, out cellZ, out shareX, out shareZ))
        {
            return 0;
        }

        int layers = Head.Layers.Length;
        weights.Slice(0, layers).Clear();
        int first = (cellZ * SamplesX) + cellX;
        AddWeights(first, (1 - shareX) * (1 - shareZ), layers, weights);
        AddWeights(first + 1, shareX * (1 - shareZ), layers, weights);
        AddWeights(first + SamplesX, (1 - shareX) * shareZ, layers, weights);
        AddWeights(first + SamplesX + 1, shareX * shareZ, layers, weights);
        return layers;
    }

    public bool TryGetColor(float x, float z, out Vector3 color)
    {
        color = default;
        int cellX;
        int cellZ;
        float shareX;
        float shareZ;
        if (!TryFindCell(x, z, out cellX, out cellZ, out shareX, out shareZ))
        {
            return false;
        }

        ReadOnlySpan<Vector3> colors = Season.Colors;
        int first = (cellZ * SamplesX) + cellX;
        Vector3 a = GetSampleColor(first, colors);
        Vector3 b = GetSampleColor(first + 1, colors);
        Vector3 c = GetSampleColor(first + SamplesX, colors);
        Vector3 d = GetSampleColor(first + SamplesX + 1, colors);
        color = Blend(a, b, c, d, shareX, shareZ);
        return true;
    }

    /// <summary>A sample's colour, linear: its layers' colours of the season by how much each covers, times its tone and darker where it is damp.</summary>
    public Vector3 GetSampleColor(int sample, ReadOnlySpan<Vector3> colors)
    {
        uint control = Control[sample];
        int last = colors.Length - 1;
        int below = Math.Min((int)(control & 255), last);
        int over = Math.Min((int)((control >> 8) & 255), last);
        float cover = ((control >> 16) & 255) / 255f;
        Vector3 color = Vector3.Lerp(colors[below], colors[over], cover);
        uint tone = Tone[sample];
        Vector3 painted = new Vector3(tone & 255, (tone >> 8) & 255, (tone >> 16) & 255) / 128;
        float damp = (tone >> 24) / 255f;
        return color * painted * (1 - (DampDarkens * damp));
    }

    /// <summary>
    /// Where a ray first meets the final ground, from above or below. It walks the tiles under the ray, and the cells of those whose
    /// heights it passes.
    /// </summary>
    public bool Raycast(in Ray ray, float distance, out Vector3 point)
    {
        point = default;
        Vector3 from = ray.Origin - Origin;
        float sideX = (SamplesX - 1) * Cell;
        float sideZ = (SamplesZ - 1) * Cell;
        float enter = 0;
        float exit = distance;
        if (!Cut(from.X, ray.Direction.X, 0, sideX, ref enter, ref exit) || !Cut(from.Z, ray.Direction.Z, 0, sideZ, ref enter, ref exit))
        {
            return false;
        }

        Ray local = new Ray(from, ray.Direction);
        float nearest = float.MaxValue;
        GridWalk tiles = new GridWalk(in local, TileCells * Cell, TilesX, TilesZ, enter, exit);
        while (tiles.Next())
        {
            int tile = (tiles.Z * TilesX) + tiles.X;
            float firstY = local.Origin.Y + (local.Direction.Y * tiles.Enter);
            float lastY = local.Origin.Y + (local.Direction.Y * tiles.Exit);
            if (MathF.Min(firstY, lastY) > Highest[tile] || MathF.Max(firstY, lastY) < Lowest[tile])
            {
                continue;
            }

            GridWalk cells = new GridWalk(in local, Cell, SamplesX - 1, SamplesZ - 1, tiles.Enter, tiles.Exit);
            while (cells.Next())
            {
                if (Meets(in local, cells.X, cells.Z, ref nearest) && nearest <= distance)
                {
                    point = Origin + local.GetPoint(nearest);
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Lays a tile's final ground and marks what is made from the samples that differ from those before.</summary>
    /// <returns>The world box in which the ground changed, empty when it is as it was.</returns>
    public Bounds SetFinal(int tileX, int tileZ, ReadOnlySpan<float> heights, ReadOnlySpan<uint> control, ReadOnlySpan<byte> cells)
    {
        SampleArea shaped = SampleArea.Empty;
        SampleArea painted = SampleArea.Empty;
        int firstX = tileX * TileCells;
        int firstZ = tileZ * TileCells;
        for (int row = 0; row < TileSamples; row++)
        {
            int z = firstZ + row;
            int into = (z * SamplesX) + firstX;
            ReadOnlySpan<float> rowHeights = heights.Slice(row * TileSamples, TileSamples);
            Span<float> oldHeights = Heights.AsSpan(into, TileSamples);
            SetRow(rowHeights, oldHeights, firstX, z, 0, ref shaped);
            ReadOnlySpan<uint> rowControl = control.Slice(row * TileSamples, TileSamples);
            Span<uint> oldControl = Control.AsSpan(into, TileSamples);
            SetRow(rowControl, oldControl, firstX, z, 0, ref painted);
            if (row == TileCells)
            {
                break;
            }

            int cell = (z * (SamplesX - 1)) + firstX;
            ReadOnlySpan<byte> rowCells = cells.Slice(row * TileCells, TileCells);
            Span<byte> oldCells = Cells.AsSpan(cell, TileCells);
            SetRow(rowCells, oldCells, firstX, z, 1, ref shaped);
        }

        int tile = (tileZ * TilesX) + tileX;
        float lowest = Lowest[tile];
        float highest = Highest[tile];
        if (!shaped.IsEmpty)
        {
            // One sample wider: the samples beside a changed one take their normals from it.
            Mark(shaped.FirstX - 1, shaped.FirstZ - 1, shaped.LastX + 1, shaped.LastZ + 1, TileFlags.Mesh | TileFlags.Body);
            FindRange(heights, out Lowest[tile], out Highest[tile]);
        }

        if (!painted.IsEmpty)
        {
            Mark(painted.FirstX, painted.FirstZ, painted.LastX, painted.LastZ, TileFlags.Picture);
            shaped.Include(painted.FirstX, painted.FirstZ, painted.LastX, painted.LastZ);
        }

        if (shaped.IsEmpty)
        {
            return Bounds.Empty;
        }

        SampleArea wider = new SampleArea(shaped.FirstX - 1, shaped.FirstZ - 1, shaped.LastX + 1, shaped.LastZ + 1);
        SampleArea changed = wider.Clip(SamplesX, SamplesZ);
        return BoxOf(in changed, MathF.Min(lowest, Lowest[tile]), MathF.Max(highest, Highest[tile]));
    }

    /// <summary>Marks the tiles that hold any of the samples, their shared edges too.</summary>
    public void Mark(int firstX, int firstZ, int lastX, int lastZ, TileFlags flags)
    {
        int tileFirstX = Math.Max(firstX - 1, 0) / TileCells;
        int tileFirstZ = Math.Max(firstZ - 1, 0) / TileCells;
        int tileLastX = Math.Min(lastX / TileCells, TilesX - 1);
        int tileLastZ = Math.Min(lastZ / TileCells, TilesZ - 1);
        for (int tileZ = tileFirstZ; tileZ <= tileLastZ; tileZ++)
        {
            for (int tileX = tileFirstX; tileX <= tileLastX; tileX++)
            {
                Flags[(tileZ * TilesX) + tileX] |= flags;
            }
        }
    }

    public void MarkAll(TileFlags flags)
    {
        for (int tile = 0; tile < Flags.Length; tile++)
        {
            Flags[tile] |= flags;
        }
    }

    /// <summary>Whether any tile waits for any of these.</summary>
    public bool IsWaiting(TileFlags flags)
    {
        TileFlags found = TileFlags.None;
        for (int tile = 0; tile < Flags.Length; tile++)
        {
            found |= Flags[tile];
        }

        return (found & flags) != 0;
    }

    /// <summary>The samples whose world place lies in a box seen from above.</summary>
    public SampleArea FindSamples(Vector2 min, Vector2 max)
    {
        float most = Math.Max(SamplesX, SamplesZ);
        Vector2 origin = new Vector2(Origin.X, Origin.Z);
        Vector2 first = Vector2.Clamp((min - origin) * _inverseCell, new Vector2(-1), new Vector2(most));
        Vector2 last = Vector2.Clamp((max - origin) * _inverseCell, new Vector2(-1), new Vector2(most));
        SampleArea area = new SampleArea((int)MathF.Ceiling(first.X), (int)MathF.Ceiling(first.Y), (int)MathF.Floor(last.X), (int)MathF.Floor(last.Y));
        return area.Clip(SamplesX, SamplesZ);
    }

    /// <summary>Rows a tile has of a kind of data: its samples, or its cells.</summary>
    public static int GetSide(TerrainDataType data)
    {
        if (data == TerrainDataType.Cells)
        {
            return TileCells;
        }

        return TileSamples;
    }

    /// <summary>The bytes a tile takes of a kind of data.</summary>
    public static int GetTileBytes(TerrainDataType data)
    {
        int side = GetSide(data);
        if (data == TerrainDataType.Cells)
        {
            return side * side;
        }

        return side * side * sizeof(uint);
    }

    /// <summary>One row of a tile's base data, as bytes.</summary>
    public Span<byte> GetRow(TerrainDataType data, int tileX, int tileZ, int row)
    {
        int z = (tileZ * TileCells) + row;
        int x = tileX * TileCells;
        int first = (z * SamplesX) + x;
        switch (data)
        {
            case TerrainDataType.Heights:
                return MemoryMarshal.AsBytes(BaseHeights.AsSpan(first, TileSamples));
            case TerrainDataType.Control:
                return MemoryMarshal.AsBytes(BaseControl.AsSpan(first, TileSamples));
            case TerrainDataType.Tone:
                return MemoryMarshal.AsBytes(Tone.AsSpan(first, TileSamples));
            default:
                return BaseCells.AsSpan((z * (SamplesX - 1)) + x, TileCells);
        }
    }

    private static void SetRow<T>(ReadOnlySpan<T> from, Span<T> to, int firstX, int z, int more, ref SampleArea area)
        where T : unmanaged, IEquatable<T>
    {
        ReadOnlySpan<T> before = to;
        if (from.SequenceEqual(before))
        {
            return;
        }

        int first = from.CommonPrefixLength(before);
        int last = from.Length - 1;
        while (from[last].Equals(before[last]))
        {
            last--;
        }

        area.Include(firstX + first, z, firstX + last + more, z + more);
        from.CopyTo(to);
    }

    private static void FindRange(ReadOnlySpan<float> heights, out float lowest, out float highest)
    {
        Vector<float> least = new Vector<float>(float.MaxValue);
        Vector<float> most = new Vector<float>(float.MinValue);
        int index = 0;
        while (index <= heights.Length - Vector<float>.Count)
        {
            Vector<float> some = new Vector<float>(heights.Slice(index));
            least = Vector.Min(least, some);
            most = Vector.Max(most, some);
            index += Vector<float>.Count;
        }

        lowest = float.MaxValue;
        highest = float.MinValue;
        for (int lane = 0; lane < Vector<float>.Count; lane++)
        {
            lowest = MathF.Min(lowest, least[lane]);
            highest = MathF.Max(highest, most[lane]);
        }

        while (index < heights.Length)
        {
            lowest = MathF.Min(lowest, heights[index]);
            highest = MathF.Max(highest, heights[index]);
            index++;
        }
    }

    private static Vector3 Blend(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float shareX, float shareZ)
    {
        Vector3 near = Vector3.Lerp(a, b, shareX);
        Vector3 far = Vector3.Lerp(c, d, shareX);
        return Vector3.Lerp(near, far, shareZ);
    }

    // Narrows the stretch of a ray to where it lies between two planes across an axis; false when none of it does.
    private static bool Cut(float from, float way, float least, float most, ref float enter, ref float exit)
    {
        if (way == 0)
        {
            return from >= least && from <= most;
        }

        float first = (least - from) / way;
        float second = (most - from) / way;
        enter = MathF.Max(enter, MathF.Min(first, second));
        exit = MathF.Min(exit, MathF.Max(first, second));
        return enter <= exit;
    }

    private bool Meets(in Ray local, int cellX, int cellZ, ref float nearest)
    {
        if ((Cells[(cellZ * (SamplesX - 1)) + cellX] & Hole) != 0)
        {
            return false;
        }

        int first = (cellZ * SamplesX) + cellX;
        float x = cellX * Cell;
        float z = cellZ * Cell;
        Vector3 a = new Vector3(x, Heights[first], z);
        Vector3 b = new Vector3(x + Cell, Heights[first + 1], z);
        Vector3 c = new Vector3(x, Heights[first + SamplesX], z + Cell);
        Vector3 d = new Vector3(x + Cell, Heights[first + SamplesX + 1], z + Cell);
        float distance;
        bool found = false;
        if (local.IntersectTriangle(a, c, d, out distance))
        {
            nearest = MathF.Min(nearest, distance);
            found = true;
        }

        if (local.IntersectTriangle(a, d, b, out distance))
        {
            nearest = MathF.Min(nearest, distance);
            found = true;
        }

        return found;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool TryFindCell(float x, float z, out int cellX, out int cellZ, out float shareX, out float shareZ)
    {
        float alongX = (x - Origin.X) * _inverseCell;
        float alongZ = (z - Origin.Z) * _inverseCell;
        if (!(alongX >= 0 && alongX <= SamplesX - 1 && alongZ >= 0 && alongZ <= SamplesZ - 1))
        {
            cellX = 0;
            cellZ = 0;
            shareX = 0;
            shareZ = 0;
            return false;
        }

        cellX = Math.Min((int)alongX, SamplesX - 2);
        cellZ = Math.Min((int)alongZ, SamplesZ - 2);
        shareX = alongX - cellX;
        shareZ = alongZ - cellZ;
        return (Cells[(cellZ * (SamplesX - 1)) + cellX] & Hole) == 0;
    }

    private void AddWeights(int sample, float share, int layers, Span<float> weights)
    {
        uint control = Control[sample];
        int below = Math.Min((int)(control & 255), layers - 1);
        int over = Math.Min((int)((control >> 8) & 255), layers - 1);
        float cover = ((control >> 16) & 255) / 255f;
        weights[below] += share * (1 - cover);
        weights[over] += share * cover;
    }

    private Bounds BoxOf(in SampleArea area, float lowest, float highest)
    {
        Vector3 min = new Vector3(area.FirstX * Cell, lowest, area.FirstZ * Cell);
        Vector3 max = new Vector3(area.LastX * Cell, highest, area.LastZ * Cell);
        return new Bounds(Origin + min, Origin + max);
    }
}
