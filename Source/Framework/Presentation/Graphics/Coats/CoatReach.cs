using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;

namespace Straylight.Framework.Graphics.Coats;

/// <summary>
/// How a brush gets to the corners of a coat's cells through the air: never through a wall, but round its end and through an opening,
/// and what it goes round for counts as farther off. So painting one side of a wall leaves the other, and the room there, clean. It is
/// told the triangles near the brush, whichever way they face. It allocates nothing once its scratch has grown.
/// </summary>
public sealed class CoatReach
{
    // A row of corners is the bits of a number, so there are at most so many: a brush wider than 3 m on cells of 10 cm looks at every second
    // one, or at fewer, and reaches up so many steps to come down again as far as its rim.
    private const int MostAcross = 64;
    private const int StepsUp = 4;

    // What passes this near a corner, or this far beside a triangle, in steps, still meets it, so nothing slips through where two meet.
    private const float Gap = 0.02f;

    // A triangle that covers less than this of what lies across an axis lies along it.
    private const float Edge = 1e-7f;

    // The brush sets out from a corner it sees from so far off the surface, in steps.
    private const float Off = 0.5f;
    private const int Starts = 8;
    private const int AllStarts = (1 << Starts) - 1;

    // The bits of the axes, x lowest.
    private const uint AxisX = 1;
    private const uint AxisY = 2;
    private const uint AxisZ = 4;
    private const uint AllAxes = AxisX | AxisY | AxisZ;

    private Row[] _rows = Array.Empty<Row>();
    private Vector3 _first;
    private Vector3 _last;
    private Vector3 _normal;
    private float _step;
    private float _perStep;
    private int _countX;
    private int _countY;
    private int _countZ;

    // Where it looks from, in steps from the first corner, the lowest of the eight corners about that, and those something stands before.
    private Vector3 _from;
    private Vector3 _lowest;
    private int _struck;

    // The corners it gets to, a bit each, first those with no step back toward where it set out, then those with one at most and so on.
    private ulong[] _near = Array.Empty<ulong>();
    private int _count;
    private int _most;

    /// <summary>How far about its middle a brush of so many cells looks for its way: all triangles within that are to be added.</summary>
    public static float GetRange(float radius)
    {
        float step;
        float wide;
        float tall;
        Measure(radius, out step, out wide, out tall);
        return MathF.Max(wide, tall);
    }

    /// <summary>Starts anew for a brush held to a normal of length 1, all in the coat's cells.</summary>
    public void Begin(Vector3 centre, Vector3 normal, float radius)
    {
        float wide;
        float tall;
        Measure(radius, out _step, out wide, out tall);
        _perStep = 1 / _step;
        Vector3 share = normal * normal;
        Vector3 half = Vector3.SquareRoot(((Vector3.One - share) * wide * wide) + (share * tall * tall));
        Vector3 least = (centre - half) * _perStep;
        Vector3 most = (centre + half) * _perStep;
        Vector3 first = new Vector3(MathF.Floor(least.X), MathF.Floor(least.Y), MathF.Floor(least.Z));
        _first = first * _step;
        _normal = normal;
        _countX = Math.Clamp((int)(MathF.Ceiling(most.X) - first.X) + 1, 2, MostAcross);
        _countY = Math.Clamp((int)(MathF.Ceiling(most.Y) - first.Y) + 1, 2, MostAcross);
        _countZ = Math.Clamp((int)(MathF.Ceiling(most.Z) - first.Z) + 1, 2, MostAcross);

        // A step back makes the way two steps longer, and one longer than the brush is wide leads nowhere.
        _most = Math.Max((int)MathF.Ceiling(radius / (_step * 2)), 1);
        int rows = _countY * _countZ;
        if (_rows.Length < rows)
        {
            _rows = new Row[rows];
        }

        if (_near.Length < rows * _most)
        {
            _near = new ulong[rows * _most];
        }

        _from = ((centre - _first) * _perStep) + (normal * Off);
        _lowest = new Vector3(MathF.Floor(_from.X), MathF.Floor(_from.Y), MathF.Floor(_from.Z));
        _last = new Vector3(_countX - 1, _countY - 1, _countZ - 1);
        _struck = 0;
        _count = 0;

        // Each row's corners inside the ball: x² a + 2 x b + c <= 0, with x from its middle.
        float flat = 1 / (wide * wide);
        float more = (1 / (tall * tall)) - flat;
        float a = flat + (share.X * more);
        float perA = 1 / a;
        for (int z = 0; z < _countZ; z++)
        {
            for (int y = 0; y < _countY; y++)
            {
                Vector3 at = _first + (new Vector3(0, y, z) * _step) - centre;
                float along = (at.Y * normal.Y) + (at.Z * normal.Z);
                float b = along * normal.X * more;
                float c = (((at.Y * at.Y) + (at.Z * at.Z)) * flat) + (along * along * more) - 1;
                float under = (b * b) - (a * c);
                Row row = new Row();
                if (under > 0)
                {
                    float root = MathF.Sqrt(under);
                    int from = (int)MathF.Ceiling((((-b - root) * perA) - at.X) * _perStep);
                    int to = (int)MathF.Floor((((-b + root) * perA) - at.X) * _perStep);
                    row.Inside = GetBits(Math.Max(from, 0), Math.Min(to, _countX - 1));
                }

                _rows[(z * _countY) + y] = row;
            }
        }
    }

    public void Add(in Vector3 cornerA, in Vector3 cornerB, in Vector3 cornerC)
    {
        Vector3 a = (cornerA - _first) * _perStep;
        Vector3 b = (cornerB - _first) * _perStep;
        Vector3 c = (cornerC - _first) * _perStep;
        Vector3 gap = new Vector3(Gap);
        Vector3 min = Vector3.Min(Vector3.Min(a, b), c) - gap;
        Vector3 max = Vector3.Max(Vector3.Max(a, b), c) + gap;
        Vector128<float> least = min.AsVector128();
        Vector128<float> most = max.AsVector128();
        Vector128<float> lowest = _lowest.AsVector128();
        Vector128<float> about = Vector128.LessThanOrEqual(least, lowest + Vector128<float>.One) & Vector128.GreaterThanOrEqual(most, lowest);
        if ((about.ExtractMostSignificantBits() & AllAxes) == AllAxes)
        {
            Strike(a, b, c);
        }

        // Each axis has its steps shut on the lines along it that go through the triangle. Most triangles of a fine mesh lie between the
        // lines: only what reaches over a whole number on both other axes can meet one.
        Vector128<int> first = Vector128.ConvertToInt32Native(Vector128.Ceiling(Vector128.Max(least, Vector128<float>.Zero)));
        Vector128<int> last = Vector128.ConvertToInt32Native(Vector128.Floor(Vector128.Min(most, _last.AsVector128())));
        uint over = Vector128.LessThanOrEqual(first, last).ExtractMostSignificantBits();
        if ((over & (AxisY | AxisZ)) == (AxisY | AxisZ))
        {
            Shut(0, a, b, c, first.GetElement(1), last.GetElement(1), first.GetElement(2), last.GetElement(2));
        }

        if ((over & (AxisZ | AxisX)) == (AxisZ | AxisX))
        {
            Shut(1, a, b, c, first.GetElement(2), last.GetElement(2), first.GetElement(0), last.GetElement(0));
        }

        if ((over & (AxisX | AxisY)) == (AxisX | AxisY))
        {
            Shut(2, a, b, c, first.GetElement(0), last.GetElement(0), first.GetElement(1), last.GetElement(1));
        }
    }

    /// <summary>To be called when all triangles are added, before the first corner is asked about.</summary>
    public void Finish()
    {
        if (_struck == AllStarts)
        {
            return;
        }

        // Of the corners it sees it sets out from the one highest over the surface.
        Vector3 best = Vector3.Zero;
        float highest = float.NegativeInfinity;
        for (int start = 0; start < Starts; start++)
        {
            Vector3 corner = GetStart(start);
            float height = Vector3.Dot(corner, _normal);
            if ((_struck & (1 << start)) == 0 && height > highest)
            {
                best = corner;
                highest = height;
            }
        }

        int x = (int)best.X;
        int y = (int)best.Y;
        int z = (int)best.Z;
        ref Row row = ref _rows[(z * _countY) + y];
        row.Open = GoAlong(in row, x, 1UL << x);
        Spread(x, y, z);
        Widen();
        while (_count < _most && Spread(x, y, z))
        {
            Widen();
        }
    }

    /// <summary>
    /// How much longer the way to a corner of the cells is, or to the corner nearest to a place, than with nothing to go round, in cells;
    /// without end where the brush doesn't get to. One held in where it can't set out from gets everywhere.
    /// </summary>
    public float GetDetour(Vector3 place)
    {
        if (_struck == AllStarts)
        {
            return 0;
        }

        Vector3 at = (place - _first) * _perStep;
        int x = (int)MathF.Round(at.X);
        int y = (int)MathF.Round(at.Y);
        int z = (int)MathF.Round(at.Z);
        if (x >= 0 && x < _countX && y >= 0 && y < _countY && z >= 0 && z < _countZ)
        {
            int row = (z * _countY) + y;
            for (int back = 0; back < _count; back++)
            {
                if (((_near[row] >> x) & 1) != 0)
                {
                    return back * 2 * _step;
                }

                row += _countY * _countZ;
            }
        }

        return float.PositiveInfinity;
    }

    // It looks about in a ball pressed flat along its normal: a corner stands for what lies up to a cell from it, and the air over that is
    // a step farther.
    private static void Measure(float radius, out float step, out float wide, out float tall)
    {
        float whole = MathF.Max(radius, CoatBrush.Narrowest) + 1;
        step = MathF.Max(MathF.Ceiling(whole * 2 / (MostAcross - 5)), 1);
        wide = whole + step;
        tall = MathF.Max(CoatBrush.GetDepth(radius) + 1 + step, step * StepsUp);
    }

    private static ulong GetBits(int first, int last)
    {
        return first > last ? 0 : (ulong.MaxValue << first) & (ulong.MaxValue >> (MostAcross - 1 - last));
    }

    private Vector3 GetStart(int start)
    {
        return _lowest + new Vector3(start & 1, (start >> 1) & 1, start >> 2);
    }

    // Shuts the steps along an axis on the lines that go through a triangle, or within the gap of it. The two axes after it, in turn, lie across.
    private void Shut(int axis, Vector3 a, Vector3 b, Vector3 c, int firstAcross, int lastAcross, int firstUp, int lastUp)
    {
        a = Turn(axis, a);
        Vector3 toB = Turn(axis, b) - a;
        Vector3 toC = Turn(axis, c) - a;
        float area = (toB.X * toC.Y) - (toB.Y * toC.X);
        if (!(MathF.Abs(area) > Edge))
        {
            return;
        }

        // A place's share of a corner, times the area and by the length of the edge opposite, is how far it lies within that edge.
        float share = 1 / area;
        float gap = Gap * Gap * share * share;
        float gapOfA = gap * GetSquare(toC - toB);
        float gapOfB = gap * GetSquare(toC);
        float gapOfC = gap * GetSquare(toB);
        float least = MathF.Min(MathF.Min(toB.Z, toC.Z), 0);
        float most = MathF.Max(MathF.Max(toB.Z, toC.Z), 0);
        for (int up = firstUp; up <= lastUp; up++)
        {
            float y = up - a.Y;
            for (int across = firstAcross; across <= lastAcross; across++)
            {
                float x = across - a.X;
                float ofB = ((x * toC.Y) - (y * toC.X)) * share;
                float ofC = ((toB.X * y) - (toB.Y * x)) * share;
                float ofA = 1 - ofB - ofC;
                if ((ofA < 0 && ofA * ofA > gapOfA) || (ofB < 0 && ofB * ofB > gapOfB) || (ofC < 0 && ofC * ofC > gapOfC))
                {
                    continue;
                }

                // One that goes through a corner shuts the steps on both sides of it.
                float met = a.Z + Math.Clamp((toB.Z * ofB) + (toC.Z * ofC), least, most);
                int before = (int)MathF.Floor(met - Gap);
                int after = (int)MathF.Floor(met + Gap);
                ShutStep(axis, across, up, before);
                if (after != before)
                {
                    ShutStep(axis, across, up, after);
                }
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ShutStep(int axis, int across, int up, int step)
    {
        if (axis == 0 && (uint)step < (uint)(_countX - 1))
        {
            _rows[(up * _countY) + across].ShutX |= 1UL << step;
        }
        else if (axis == 1 && (uint)step < (uint)(_countY - 1))
        {
            _rows[(across * _countY) + step].ShutY |= 1UL << up;
        }
        else if (axis == 2 && (uint)step < (uint)(_countZ - 1))
        {
            _rows[(step * _countY) + up].ShutZ |= 1UL << across;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector3 Turn(int axis, Vector3 place)
    {
        if (axis == 0)
        {
            return new Vector3(place.Y, place.Z, place.X);
        }

        return axis == 1 ? new Vector3(place.Z, place.X, place.Y) : place;
    }

    private static float GetSquare(Vector3 across)
    {
        return (across.X * across.X) + (across.Y * across.Y);
    }

    // Strikes out the corners a triangle stands before: Möller and Trumbore's test of the way to each.
    private void Strike(Vector3 a, Vector3 b, Vector3 c)
    {
        const float Slack = 0.001f;
        Vector3 toB = b - a;
        Vector3 toC = c - a;
        Vector3 from = _from - a;
        Vector3 along = Vector3.Cross(from, toB);
        for (int start = 0; start < Starts; start++)
        {
            Vector3 way = GetStart(start) - _from;
            Vector3 across = Vector3.Cross(way, toC);
            float share = 1 / Vector3.Dot(toB, across);
            float ofB = Vector3.Dot(from, across) * share;
            float ofC = Vector3.Dot(way, along) * share;
            float met = Vector3.Dot(toC, along) * share;
            if (ofB >= -Slack && ofC >= -Slack && ofB + ofC <= 1 + Slack && met >= 0 && met <= 1 + Slack)
            {
                _struck |= 1 << start;
            }
        }
    }

    // Goes a step back toward the start from all that is open, and on from there away from it as far as it gets; false when that opens
    // nothing. The rows are taken away from the start too, so one pass over them is enough.
    private bool Spread(int x, int y, int z)
    {
        bool opens = false;
        for (int slice = z; slice < _countZ; slice++)
        {
            opens |= SpreadSlice(x, y, slice);
        }

        for (int slice = z - 1; slice >= 0; slice--)
        {
            opens |= SpreadSlice(x, y, slice);
        }

        return opens;
    }

    private bool SpreadSlice(int x, int y, int slice)
    {
        bool opens = false;
        for (int row = y; row < _countY; row++)
        {
            opens |= SpreadRow(x, row, slice);
        }

        for (int row = y - 1; row >= 0; row--)
        {
            opens |= SpreadRow(x, row, slice);
        }

        return opens;
    }

    private bool SpreadRow(int x, int y, int z)
    {
        int index = (z * _countY) + y;
        ref Row row = ref _rows[index];
        if (row.Inside == 0)
        {
            return false;
        }

        ulong after = (ulong.MaxValue << x) << 1;
        ulong open = row.Open;
        open |= ((row.Open & after) >> 1) & ~row.ShutX;
        open |= ((row.Open & ~after) << 1) & ~(row.ShutX << 1) & ~after;
        if (y > 0)
        {
            open |= _rows[index - 1].Open & ~_rows[index - 1].ShutY;
        }

        if (y < _countY - 1)
        {
            open |= _rows[index + 1].Open & ~row.ShutY;
        }

        if (z > 0)
        {
            open |= _rows[index - _countY].Open & ~_rows[index - _countY].ShutZ;
        }

        if (z < _countZ - 1)
        {
            open |= _rows[index + _countY].Open & ~row.ShutZ;
        }

        open &= row.Inside;
        if (open == row.Open)
        {
            return false;
        }

        row.Open = GoAlong(in row, x, open);
        return true;
    }

    // Opens what is reached along a row away from the start, by 1, 2, 4 and so on to 32 steps at once.
    private static ulong GoAlong(in Row row, int x, ulong open)
    {
        ulong from = ulong.MaxValue << x;
        ulong pass = row.Inside & ~(row.ShutX << 1) & (from << 1);
        for (int steps = 1; steps < MostAcross; steps *= 2)
        {
            open |= pass & (open << steps);
            pass &= pass << steps;
        }

        pass = row.Inside & ~row.ShutX & ~from;
        for (int steps = 1; steps < MostAcross; steps *= 2)
        {
            open |= pass & (open >> steps);
            pass &= pass >> steps;
        }

        return open;
    }

    // Keeps what is open now, and the corners beside it, as they stand for the surface between the two.
    private void Widen()
    {
        for (int z = 0; z < _countZ; z++)
        {
            ulong before = 0;
            ulong own = WidenRow(z * _countY);
            for (int y = 0; y < _countY; y++)
            {
                int index = (z * _countY) + y;
                ulong after = y < _countY - 1 ? WidenRow(index + 1) : 0;
                _rows[index].Wide = before | own | after;
                before = own;
                own = after;
            }
        }

        int rows = _countY * _countZ;
        Span<ulong> near = new Span<ulong>(_near, _count * rows, rows);
        for (int index = 0; index < rows; index++)
        {
            ulong before = index >= _countY ? _rows[index - _countY].Wide : 0;
            ulong after = index < rows - _countY ? _rows[index + _countY].Wide : 0;
            near[index] = before | _rows[index].Wide | after;
        }

        _count++;
    }

    private ulong WidenRow(int index)
    {
        ulong open = _rows[index].Open;
        return open | (open << 1) | (open >> 1);
    }

    /// <summary>The corners along x at one y and z, a bit each.</summary>
    private struct Row
    {
        /// <summary>Those the brush is about.</summary>
        public ulong Inside;

        /// <summary>Those it got to.</summary>
        public ulong Open;

        /// <summary>Those and the ones beside them along x and y.</summary>
        public ulong Wide;

        /// <summary>Those with something in the way to the next along x, y and z.</summary>
        public ulong ShutX;
        public ulong ShutY;
        public ulong ShutZ;
    }
}
