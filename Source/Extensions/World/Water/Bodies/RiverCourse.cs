using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Curves;

namespace Straylight.Extensions.Water.Bodies;

/// <summary>
/// The course of a river in the world, cut into sections a step apart along the curve through its points: where the middle of the
/// surface is, which way it runs, how wide, deep and fast. It never climbs; where it falls the water runs faster. It never changes
/// once made, so any thread may read it.
/// </summary>
internal sealed class RiverCourse
{
    public const int MostSections = 2048;

    /// <summary>How far past the banks the surface is drawn, as a share of the half width, so the ground hides its edge.</summary>
    public const float Overlap = 1.35f;

    private const float LeastStep = 0.25f;
    private const float MostStep = 0.75f;
    private const float FinderCell = 1;
    private const int MostFinderCells = 1024;
    private const float FinderMargin = 4;
    private const float LeastRadius = 0.92f;
    private const short NoSection = -1;

    public readonly int Count;

    /// <summary>Metres between two sections along the curve.</summary>
    public readonly float Step;

    public readonly Vector3[] Middles;

    /// <summary>The way down the course seen from above, a unit on x and z.</summary>
    public readonly Vector2[] Downs;

    /// <summary>How much the surface climbs a metre down the course seen from above: below 0 where it falls.</summary>
    public readonly float[] Climbs;

    public readonly float[] HalfWidths;
    public readonly float[] Depths;
    public readonly float[] Speeds;

    // How sharply it turns, in radians a metre, above 0 to the right.
    private readonly float[] _turns;
    private readonly short[] _finder;
    private readonly float _finderX;
    private readonly float _finderZ;
    private readonly float _finderCell;
    private readonly int _finderWidth;
    private readonly int _finderDepth;

    public RiverCourse(ReadOnlySpan<RiverPoint> points, in Matrix4x4 place)
    {
        Vector3[] places = new Vector3[points.Length];
        float narrowest = float.MaxValue;
        for (int i = 0; i < points.Length; i++)
        {
            places[i] = Vector3.Transform(points[i].Position, place);
            narrowest = MathF.Min(narrowest, points[i].Width);
        }

        Rail rail = new Rail(places, false);
        float step = Math.Clamp(narrowest / 10, LeastStep, MostStep);
        Count = Math.Clamp((int)MathF.Ceiling(rail.Length / step) + 1, 2, MostSections);
        Step = rail.Length / (Count - 1);
        Middles = new Vector3[Count];
        Downs = new Vector2[Count];
        Climbs = new float[Count];
        HalfWidths = new float[Count];
        Depths = new float[Count];
        Speeds = new float[Count];
        _turns = new float[Count];
        Lay(points, places, rail);
        Turn();
        Box = MakeBox();
        _finderCell = MathF.Max(FinderCell, MathF.Max(Box.Max.X - Box.Min.X, Box.Max.Z - Box.Min.Z) / MostFinderCells);
        _finderX = Box.Min.X;
        _finderZ = Box.Min.Z;
        _finderWidth = (int)((Box.Max.X - Box.Min.X) / _finderCell) + 1;
        _finderDepth = (int)((Box.Max.Z - Box.Min.Z) / _finderCell) + 1;
        _finder = new short[_finderWidth * _finderDepth];
        FillFinder();
    }

    /// <summary>The box round its water and some metres of its banks.</summary>
    public Bounds Box { get; }

    public float Length
    {
        get
        {
            return (Count - 1) * Step;
        }
    }

    /// <summary>
    /// Metres to the right of the middle of a share across a section, -1 the left bank and 1 the right; inside a bend sharper than the
    /// river is wide the shares crowd before the point the bend turns round, so no two sections cross.
    /// </summary>
    public float GetAcross(int section, float share)
    {
        float across = share * HalfWidths[section];
        float turn = _turns[section];
        if (turn * across <= 0)
        {
            return across;
        }

        float most = LeastRadius / MathF.Abs(turn);
        return MathF.CopySign(MathF.Min(MathF.Abs(across), most), across);
    }

    /// <summary>The surface at a share across a section.</summary>
    public Vector3 GetPlace(int section, float share)
    {
        float across = GetAcross(section, share);
        Vector2 down = Downs[section];
        Vector3 middle = Middles[section];
        return new Vector3(middle.X - (down.Y * across), middle.Y, middle.Z + (down.X * across));
    }

    /// <summary>
    /// The place of a point over the course seen from above: its section, with the part of the way to the next, and the metres to the
    /// right of the middle; false far from its banks.
    /// </summary>
    public bool Find(float x, float z, out float section, out float across)
    {
        section = 0;
        across = 0;
        int column = (int)MathF.Floor((x - _finderX) / _finderCell);
        int row = (int)MathF.Floor((z - _finderZ) / _finderCell);
        if (column < 0 || row < 0 || column >= _finderWidth || row >= _finderDepth)
        {
            return false;
        }

        int found = _finder[(row * _finderWidth) + column];
        if (found == NoSection)
        {
            return false;
        }

        // From the section of the cell to the one the point is beside.
        float along = 0;
        for (int tries = 0; tries < 16; tries++)
        {
            along = AlongFrom(found, x, z);
            int next = found;
            if (along > 0.5f && found < Count - 1)
            {
                next = found + 1;
            }
            else if (along < -0.5f && found > 0)
            {
                next = found - 1;
            }

            if (next == found)
            {
                break;
            }

            found = next;
        }

        if ((found == 0 && along < -1) || (found == Count - 1 && along > 1))
        {
            return false;
        }

        Vector2 down = Downs[found];
        Vector3 middle = Middles[found];
        section = Math.Clamp(found + along, 0, Count - 1);
        across = ((z - middle.Z) * down.X) - ((x - middle.X) * down.Y);
        return true;
    }

    // How far down the course a point is from a section, in the sections' own distance there.
    private float AlongFrom(int section, float x, float z)
    {
        Vector3 middle = Middles[section];
        Vector2 down = Downs[section];
        int next = Math.Min(section + 1, Count - 1);
        int before = next - 1;
        float apart = (Flat(Middles[next]) - Flat(Middles[before])).Length();
        float along = ((x - middle.X) * down.X) + ((z - middle.Z) * down.Y);
        return along / MathF.Max(apart, 0.02f);
    }

    private void Lay(ReadOnlySpan<RiverPoint> points, Vector3[] places, Rail rail)
    {
        int next = 1;
        float top = places[0].Y;
        for (int i = 0; i < Count; i++)
        {
            float along = i * Step;
            while (next < points.Length - 1 && rail.GetPointDistance(next) < along)
            {
                next++;
            }

            float from = rail.GetPointDistance(next - 1);
            float apart = rail.GetPointDistance(next) - from;
            float share = 0;
            if (apart > 0)
            {
                share = Math.Clamp((along - from) / apart, 0, 1);
            }

            share = share * share * (3 - (2 * share));
            RiverPoint before = points[next - 1];
            RiverPoint after = points[next];
            // The curve swings past its points where they step down; water does not.
            Vector3 middle = rail.GetPoint(along);
            float lowest = MathF.Min(places[next - 1].Y, places[next].Y);
            top = MathF.Min(top, MathF.Max(middle.Y, lowest));
            middle.Y = top;
            Middles[i] = middle;
            HalfWidths[i] = float.Lerp(before.Width, after.Width, share) / 2;
            Depths[i] = float.Lerp(before.Depth, after.Depth, share);
            Speeds[i] = float.Lerp(before.Speed, after.Speed, share);
        }
    }

    // Which way each section faces, taken over a metre or so to both sides so that a fall, which hardly moves on, faces as the river does.
    private void Turn()
    {
        int reach = Math.Max(1, (int)MathF.Round(1 / Step));
        Vector2 last = new Vector2(0, -1);
        for (int i = 0; i < Count; i++)
        {
            Vector2 way = Flat(Middles[Math.Min(i + reach, Count - 1)]) - Flat(Middles[Math.Max(i - reach, 0)]);
            float length = way.Length();
            if (length > 1e-3f)
            {
                last = way / length;
            }

            Downs[i] = last;
            Vector3 fall = Middles[Math.Min(i + 1, Count - 1)] - Middles[Math.Max(i - 1, 0)];
            Climbs[i] = MathF.Max(fall.Y / MathF.Max(Flat(fall).Length(), 1e-3f), -6);
        }

        for (int i = 0; i < Count; i++)
        {
            int before = Math.Max(i - 1, 0);
            int after = Math.Min(i + 1, Count - 1);
            float turned = (Downs[before].X * Downs[after].Y) - (Downs[before].Y * Downs[after].X);
            float apart = (Flat(Middles[after]) - Flat(Middles[before])).Length();
            _turns[i] = MathF.Asin(Math.Clamp(turned, -1, 1)) / MathF.Max(apart, 0.05f);
            Speeds[i] *= 1 + MathF.Min(-Climbs[i] * 1.5f, 2);
        }
    }

    private Bounds MakeBox()
    {
        Vector3 low = new Vector3(float.MaxValue);
        Vector3 high = new Vector3(float.MinValue);
        for (int i = 0; i < Count; i++)
        {
            Vector3 reach = new Vector3((HalfWidths[i] * Overlap) + FinderMargin, 0.5f, (HalfWidths[i] * Overlap) + FinderMargin);
            low = Vector3.Min(low, Middles[i] - reach);
            high = Vector3.Max(high, Middles[i] + reach);
        }

        return new Bounds(low, high);
    }

    // Each cell keeps the section nearest of those whose water or bank lies over it.
    private void FillFinder()
    {
        Array.Fill(_finder, NoSection);
        float[] nearest = new float[_finder.Length];
        Array.Fill(nearest, float.MaxValue);
        for (int i = 0; i < Count; i++)
        {
            Vector3 middle = Middles[i];
            float reach = (HalfWidths[i] * Overlap) + FinderMargin - _finderCell;
            int firstX = Math.Max((int)((middle.X - reach - _finderX) / _finderCell), 0);
            int lastX = Math.Min((int)((middle.X + reach - _finderX) / _finderCell), _finderWidth - 1);
            int firstZ = Math.Max((int)((middle.Z - reach - _finderZ) / _finderCell), 0);
            int lastZ = Math.Min((int)((middle.Z + reach - _finderZ) / _finderCell), _finderDepth - 1);
            for (int z = firstZ; z <= lastZ; z++)
            {
                float awayZ = _finderZ + ((z + 0.5f) * _finderCell) - middle.Z;
                for (int x = firstX; x <= lastX; x++)
                {
                    float awayX = _finderX + ((x + 0.5f) * _finderCell) - middle.X;
                    float away = (awayX * awayX) + (awayZ * awayZ);
                    int cell = (z * _finderWidth) + x;
                    if (away < nearest[cell] && away <= reach * reach)
                    {
                        nearest[cell] = away;
                        _finder[cell] = (short)i;
                    }
                }
            }
        }
    }

    private static Vector2 Flat(Vector3 place)
    {
        return new Vector2(place.X, place.Z);
    }
}
