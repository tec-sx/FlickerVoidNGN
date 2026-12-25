using System;

namespace Straylight.Extensions.Boids;

/// <summary>
/// A flock's boids sorted by the cell they are in, over the box the flock fills now: a cell is no smaller than a boid's sight, so all a
/// boid can see are in the cells round its own, and cells side by side are one row of boids side by side in memory.
/// </summary>
internal sealed class FlockGrid
{
    /// <summary>The rows round a cell: three up by three deep.</summary>
    public const int MostRows = 9;

    private const int MostCells = 16;

    private readonly int[] _cells;
    private readonly int[] _starts = new int[(MostCells * MostCells * MostCells) + 1];
    private int _across;
    private int _up;
    private int _deep;
    private float _left;
    private float _bottom;
    private float _front;
    private float _acrossPerMetre;
    private float _upPerMetre;
    private float _deepPerMetre;

    public FlockGrid(int boids)
    {
        _cells = new int[boids];
    }

    /// <summary>The boids of <paramref name="from"/> written to <paramref name="to"/>, those of a cell together.</summary>
    public void Sort(BoidRows from, BoidRows to, float sight)
    {
        int count = from.Count;
        Measure(new ReadOnlySpan<float>(from.X, 0, count), sight, out _left, out _across, out _acrossPerMetre);
        Measure(new ReadOnlySpan<float>(from.Y, 0, count), sight, out _bottom, out _up, out _upPerMetre);
        Measure(new ReadOnlySpan<float>(from.Z, 0, count), sight, out _front, out _deep, out _deepPerMetre);
        Span<int> starts = new Span<int>(_starts, 0, (_across * _up * _deep) + 1);
        starts.Clear();
        for (int i = 0; i < count; i++)
        {
            int across = CellOf(from.X[i], _left, _acrossPerMetre, _across);
            int up = CellOf(from.Y[i], _bottom, _upPerMetre, _up);
            int deep = CellOf(from.Z[i], _front, _deepPerMetre, _deep);
            int cell = (((deep * _up) + up) * _across) + across;
            _cells[i] = cell;
            starts[cell + 1]++;
        }

        for (int cell = 1; cell < starts.Length; cell++)
        {
            starts[cell] += starts[cell - 1];
        }

        // Filled from the back, each cell's end moves down to its start, and the boids of a cell keep their order.
        for (int i = count - 1; i >= 0; i--)
        {
            int row = --starts[_cells[i] + 1];
            to.X[row] = from.X[i];
            to.Y[row] = from.Y[i];
            to.Z[row] = from.Z[i];
            to.VelocityX[row] = from.VelocityX[i];
            to.VelocityY[row] = from.VelocityY[i];
            to.VelocityZ[row] = from.VelocityZ[i];
            to.Scale[row] = from.Scale[i];
        }

        // Each cell's start stands one place late now, and the last place holds the last cell's: move them back.
        starts.Slice(1).CopyTo(starts);
        starts[starts.Length - 1] = count;
    }

    /// <summary>The rows of sorted boids in the cells round a place, <see cref="MostRows"/> at most; gives how many.</summary>
    public int FindRows(float x, float y, float z, Span<Row> rows)
    {
        int across = CellOf(x, _left, _acrossPerMetre, _across);
        int up = CellOf(y, _bottom, _upPerMetre, _up);
        int deep = CellOf(z, _front, _deepPerMetre, _deep);
        int first = Math.Max(across - 1, 0);
        int last = Math.Min(across + 1, _across - 1);
        int count = 0;
        for (int k = Math.Max(deep - 1, 0); k <= Math.Min(deep + 1, _deep - 1); k++)
        {
            for (int j = Math.Max(up - 1, 0); j <= Math.Min(up + 1, _up - 1); j++)
            {
                int line = ((k * _up) + j) * _across;
                int start = _starts[line + first];
                int end = _starts[line + last + 1];
                if (start < end)
                {
                    rows[count] = new Row(start, end);
                    count++;
                }
            }
        }

        return count;
    }

    private static void Measure(ReadOnlySpan<float> places, float sight, out float least, out int cells, out float perMetre)
    {
        least = float.MaxValue;
        float most = float.MinValue;
        for (int i = 0; i < places.Length; i++)
        {
            least = MathF.Min(least, places[i]);
            most = MathF.Max(most, places[i]);
        }

        float extent = most - least;
        cells = (int)Math.Clamp(extent / sight, 1, MostCells);
        perMetre = 0;
        if (extent > 0)
        {
            perMetre = cells / extent;
        }
    }

    private static int CellOf(float place, float least, float perMetre, int cells)
    {
        int cell = (int)((place - least) * perMetre);
        return Math.Clamp(cell, 0, cells - 1);
    }

    /// <summary>Sorted boids side by side, from the first up to the end.</summary>
    internal readonly struct Row
    {
        public readonly int First;
        public readonly int End;

        public Row(int first, int end)
        {
            First = first;
            End = end;
        }
    }
}
