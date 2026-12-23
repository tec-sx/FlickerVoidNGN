using System;
using System.Numerics;
using Straylight.Extensions.Terrain.Ground;

namespace Straylight.Extensions.Terrain.Modifiers;

/// <summary>
/// Lays the modifiers over the ground, a tile at a time. What a sample comes to hangs on its place alone, never on the tile it was
/// asked for, so the samples two tiles share come out the same.
/// </summary>
internal sealed class ModifierRaster
{
    // For each sample of the tile the metres to where a modifier is flat, 0 or less where it is, and the height it wants there.
    private readonly float[] _edges = new float[TerrainGrid.TileSamples * TerrainGrid.TileSamples];
    private readonly float[] _targets = new float[TerrainGrid.TileSamples * TerrainGrid.TileSamples];

    // The samples of the tile, and those of them under the modifier at work, by their places on the whole ground.
    private SampleArea _tile;
    private SampleArea _under;

    /// <summary>Lays them in order over a tile's samples and cells, each over what the ones before it left.</summary>
    public void Lay(TerrainGrid grid, int tileX, int tileZ, ReadOnlySpan<Modifier> modifiers, Span<float> heights, Span<uint> control, Span<byte> cells)
    {
        int firstX = tileX * TerrainGrid.TileCells;
        int firstZ = tileZ * TerrainGrid.TileCells;
        _tile = new SampleArea(firstX, firstZ, firstX + TerrainGrid.TileCells, firstZ + TerrainGrid.TileCells);
        for (int i = 0; i < modifiers.Length; i++)
        {
            Modifier modifier = modifiers[i];
            _under = FindSamples(grid, modifier.Min, modifier.Max);
            if (_under.IsEmpty)
            {
                continue;
            }

            Clear();
            if (modifier.Type == ModifierType.Path)
            {
                MeasurePath(grid, modifier);
            }
            else
            {
                MeasureOutline(grid, modifier);
            }

            if (modifier.Type == ModifierType.Hole)
            {
                Cut(cells);
                continue;
            }

            Shape(modifier, grid.Origin.Y, heights);
            int layer = grid.Head.LayerNames.IndexOf(modifier.Layer);
            if (layer >= 0)
            {
                Paint(modifier, layer, control);
            }
        }
    }

    // How much of a modifier there is so far from where it is flat: all of it there, none at the end of its bank.
    private static float GetStrength(float edge, float bank)
    {
        if (edge <= 0)
        {
            return 1;
        }

        if (edge >= bank)
        {
            return 0;
        }

        float share = edge / bank;
        return 1 - (share * share * (3 - (2 * share)));
    }

    private SampleArea FindSamples(TerrainGrid grid, Vector2 min, Vector2 max)
    {
        SampleArea area = grid.FindSamples(min, max);
        area.FirstX = Math.Max(area.FirstX, _tile.FirstX);
        area.FirstZ = Math.Max(area.FirstZ, _tile.FirstZ);
        area.LastX = Math.Min(area.LastX, _tile.LastX);
        area.LastZ = Math.Min(area.LastZ, _tile.LastZ);
        return area;
    }

    // A row's place in the tile's arrays, from its first sample under the modifier.
    private int GetRow(int z)
    {
        return ((z - _tile.FirstZ) * TerrainGrid.TileSamples) + _under.FirstX - _tile.FirstX;
    }

    private void Clear()
    {
        int width = _under.LastX - _under.FirstX + 1;
        for (int z = _under.FirstZ; z <= _under.LastZ; z++)
        {
            int row = GetRow(z);
            _edges.AsSpan(row, width).Fill(float.MaxValue);
        }
    }

    // Each sample goes by the piece whose flat part is nearest, and wants the height at the nearest place of that piece.
    private void MeasurePath(TerrainGrid grid, Modifier path)
    {
        for (int i = 1; i < path.Points.Length; i++)
        {
            Vector4 from = path.Points[i - 1];
            Vector4 to = path.Points[i];
            MeasurePiece(grid, in from, in to, path.Bank);
        }
    }

    private void MeasureOutline(TerrainGrid grid, Modifier area)
    {
        int width = _under.LastX - _under.FirstX + 1;
        for (int z = _under.FirstZ; z <= _under.LastZ; z++)
        {
            int row = GetRow(z);
            _targets.AsSpan(row, width).Fill(area.Points[0].Y);
            float worldZ = grid.Origin.Z + (z * grid.Cell);
            FlipInside(grid, area.Points, worldZ, _edges.AsSpan(row, width));
        }

        if (area.Bank == 0)
        {
            return;
        }

        Vector4 last = area.Points[area.Points.Length - 1];
        for (int i = 0; i < area.Points.Length; i++)
        {
            Vector4 next = area.Points[i];
            MeasurePiece(grid, in last, in next, area.Bank);
            last = next;
        }
    }

    // A row of samples along x crosses the outline once for every turn between out and in, so each crossing turns the sign of all after it.
    private void FlipInside(TerrainGrid grid, ReadOnlySpan<Vector4> outline, float z, Span<float> edges)
    {
        Vector4 last = outline[outline.Length - 1];
        for (int i = 0; i < outline.Length; i++)
        {
            Vector4 next = outline[i];
            if ((last.Z <= z) != (next.Z <= z))
            {
                float crossing = last.X + ((z - last.Z) * (next.X - last.X) / (next.Z - last.Z));
                float first = MathF.Ceiling((crossing - grid.Origin.X) / grid.Cell) - _under.FirstX;
                for (int x = (int)Math.Clamp(first, 0, edges.Length); x < edges.Length; x++)
                {
                    edges[x] = -edges[x];
                }
            }

            last = next;
        }
    }

    // The metres from the samples round a straight piece to its flat part, kept where no piece before was nearer.
    private void MeasurePiece(TerrainGrid grid, in Vector4 from, in Vector4 to, float bank)
    {
        Vector2 start = new Vector2(from.X, from.Z);
        Vector2 end = new Vector2(to.X, to.Z);
        Vector2 reach = new Vector2(MathF.Max(from.W, to.W) + bank);
        Vector2 least = Vector2.Min(start, end) - reach;
        Vector2 most = Vector2.Max(start, end) + reach;
        SampleArea near = FindSamples(grid, least, most);
        Vector2 way = end - start;
        float squared = way.LengthSquared();
        float inverse = 0;
        if (squared > 0)
        {
            inverse = 1 / squared;
        }

        for (int z = near.FirstZ; z <= near.LastZ; z++)
        {
            int row = ((z - _tile.FirstZ) * TerrainGrid.TileSamples) - _tile.FirstX;
            float offZ = grid.Origin.Z + (z * grid.Cell) - start.Y;
            for (int x = near.FirstX; x <= near.LastX; x++)
            {
                float offX = grid.Origin.X + (x * grid.Cell) - start.X;
                float along = Math.Clamp(((offX * way.X) + (offZ * way.Y)) * inverse, 0, 1);
                float awayX = offX - (way.X * along);
                float awayZ = offZ - (way.Y * along);
                float distance = MathF.Sqrt((awayX * awayX) + (awayZ * awayZ));
                float edge = distance - from.W - ((to.W - from.W) * along);
                if (edge < _edges[row + x])
                {
                    _edges[row + x] = edge;
                    _targets[row + x] = from.Y + ((to.Y - from.Y) * along);
                }
            }
        }
    }

    private void Cut(Span<byte> cells)
    {
        for (int z = _under.FirstZ; z < _under.LastZ; z++)
        {
            int row = GetRow(z);
            int cell = ((z - _tile.FirstZ) * TerrainGrid.TileCells) + _under.FirstX - _tile.FirstX;
            for (int x = 0; x < _under.LastX - _under.FirstX; x++)
            {
                int below = row + x + TerrainGrid.TileSamples;
                if (_edges[row + x] < 0 && _edges[row + x + 1] < 0 && _edges[below] < 0 && _edges[below + 1] < 0)
                {
                    cells[cell + x] |= TerrainGrid.Hole;
                }
            }
        }
    }

    private void Shape(Modifier modifier, float zero, Span<float> heights)
    {
        int width = _under.LastX - _under.FirstX + 1;
        for (int z = _under.FirstZ; z <= _under.LastZ; z++)
        {
            int row = GetRow(z);
            for (int sample = row; sample < row + width; sample++)
            {
                float strength = GetStrength(_edges[sample], modifier.Bank);
                if (strength == 0)
                {
                    continue;
                }

                float height = heights[sample];
                float target = Math.Clamp(_targets[sample] - zero, TerrainGrid.LowestHeight, TerrainGrid.HighestHeight);
                float wanted = target;
                if (strength < 1)
                {
                    wanted = height + ((target - height) * strength);
                }

                if (modifier.Mode == TerrainModifierModeType.Lower)
                {
                    wanted = MathF.Min(wanted, height);
                }
                else if (modifier.Mode == TerrainModifierModeType.Raise)
                {
                    wanted = MathF.Max(wanted, height);
                }

                heights[sample] = wanted;
            }
        }
    }

    private void Paint(Modifier modifier, int layer, Span<uint> control)
    {
        int width = _under.LastX - _under.FirstX + 1;
        for (int z = _under.FirstZ; z <= _under.LastZ; z++)
        {
            int row = GetRow(z);
            for (int sample = row; sample < row + width; sample++)
            {
                float cover = GetStrength(_edges[sample], modifier.Bank / 4);
                if (cover > 0)
                {
                    control[sample] = SampleLayers.Cover(control[sample], layer, cover);
                }
            }
        }
    }
}
