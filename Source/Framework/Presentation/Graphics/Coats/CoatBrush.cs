using System;
using System.Numerics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Framework.Graphics.Coats;

/// <summary>
/// What a hand paints coats with, a stamp at a time: lays a layer, takes it away or evens it out where a surface passes under the stamp.
/// What lies at a corner of the cells hangs on its place alone, never on the brick or the side it is kept for, so paint runs on over
/// both. It goes a share of the way for its seconds, so many short stamps come to what one long one does. The main thread's; it
/// allocates nothing once its scratch has grown.
/// </summary>
public sealed class CoatBrush
{
    // How fast each eases to its end at full strength in the brush's middle, in shares a second.
    private const float PaintRate = 10;
    private const float SmoothRate = 16;

    private const float Whole = 255;

    // What is taken away to less than this is gone.
    private const float Least = 3;

    // A wide brush reaches this deep, in cells.
    private const float Deepest = 5;

    // A brush narrower than this would fall between the corners.
    internal const float Narrowest = 1;

    // A brick's corners with one more all round.
    private const int Across = Coat.CornersAcross + 2;
    private const int Deep = Coat.CornersDeep + 2;
    private const int Missing = -1;

    private readonly short[] _around = new short[Across * Across * Deep];
    private byte[] _amounts = Array.Empty<byte>();
    private bool[] _written = Array.Empty<bool>();

    /// <summary>How deep under a surface a brush of so many cells reaches, in cells.</summary>
    public static float GetDepth(float radius)
    {
        return MathF.Min(MathF.Max(radius, Narrowest), Deepest) + 1;
    }

    /// <summary>Lays a layer, by its number, or takes it away; tells how many bricks had no room for it, as four others lie in them.</summary>
    public int Paint(Coat coat, CoatSurface surface, in CoatStamp stamp, int layer)
    {
        return Apply(coat, surface, in stamp, layer, false);
    }

    /// <summary>Evens out a layer: each corner goes to the mean of those beside it.</summary>
    public void Smooth(Coat coat, CoatSurface surface, in CoatStamp stamp, int layer)
    {
        Apply(coat, surface, in stamp, layer, true);
    }

    // All bricks are worked out before the first is written, as each reads what its neighbours hold.
    private int Apply(Coat coat, CoatSurface surface, in CoatStamp stamp, int layer, bool smooths)
    {
        ReadOnlySpan<uint> keys = surface.FindBricks(in stamp);
        if (keys.Length > _written.Length)
        {
            _written = new bool[keys.Length * 2];
            _amounts = new byte[_written.Length * Coat.BrickCorners];
        }

        for (int index = 0; index < keys.Length; index++)
        {
            bool wasThere = Gather(coat, keys[index], layer);
            _written[index] = (wasThere || !stamp.IsInverted) && Work(keys[index], in stamp, surface.StampReach, smooths, GetAmounts(index));
        }

        int refused = 0;
        for (int index = 0; index < keys.Length; index++)
        {
            if (!_written[index])
            {
                continue;
            }

            int brick = coat.Add(keys[index]);
            if (brick < 0 || coat.AddLayer(brick, layer) < 0)
            {
                _written[index] = false;
                refused++;
            }
        }

        for (int index = 0; index < keys.Length; index++)
        {
            if (_written[index])
            {
                Spread(coat, keys[index], layer, GetAmounts(index));
            }
        }

        for (int index = 0; index < keys.Length; index++)
        {
            int brick = coat.Find(keys[index]);
            if (_written[index] && brick >= 0)
            {
                coat.Trim(brick);
            }
        }

        return refused;
    }

    private Span<byte> GetAmounts(int index)
    {
        return new Span<byte>(_amounts, index * Coat.BrickCorners, Coat.BrickCorners);
    }

    // How much of the layer lies at a brick's corners and at those one beyond, from whichever brick has them; false when it has none of
    // the layer itself.
    private bool Gather(Coat coat, uint key, int layer)
    {
        Array.Fill(_around, (short)Missing);
        int side;
        int across;
        int up;
        int deep;
        Coat.ReadKey(key, out side, out across, out up, out deep);
        bool has = false;
        for (int z = -1; z <= 1; z++)
        {
            for (int y = -1; y <= 1; y++)
            {
                for (int x = -1; x <= 1; x++)
                {
                    int brick = coat.Find(Coat.KeyOf(side, across + x, up + y, deep + z));
                    int channel = brick < 0 ? -1 : coat.FindChannel(brick, layer);
                    if (channel < 0)
                    {
                        continue;
                    }

                    has = has || (x == 0 && y == 0 && z == 0);
                    Overlap overlap = new Overlap(x, y, z, 1);
                    ReadOnlySpan<byte> samples = coat.GetSamples(brick);
                    for (int cornerZ = overlap.FirstZ; cornerZ <= overlap.LastZ; cornerZ++)
                    {
                        for (int cornerY = overlap.FirstY; cornerY <= overlap.LastY; cornerY++)
                        {
                            for (int cornerX = overlap.FirstX; cornerX <= overlap.LastX; cornerX++)
                            {
                                int from = (overlap.GetCorner(cornerX, cornerY, cornerZ) * Coat.BrickLayers) + channel;
                                _around[PlaceOf(cornerX, cornerY, cornerZ)] = samples[from];
                            }
                        }
                    }
                }
            }
        }

        return has;
    }

    // What a stamp makes of the brick gathered last; false when it changes nothing there.
    private bool Work(uint key, in CoatStamp stamp, CoatReach reach, bool smooths, Span<byte> amounts)
    {
        int side;
        int across;
        int up;
        int deep;
        Coat.ReadKey(key, out side, out across, out up, out deep);
        Vector3 first = new Vector3(across * Coat.CellsAcross, up * Coat.CellsAcross, deep * Coat.CellsDeep);
        float radius = MathF.Max(stamp.Radius, Narrowest);
        float flatter = radius / MathF.Min(radius, Deepest);
        float rate = (smooths ? SmoothRate : PaintRate) * stamp.Strength * stamp.Seconds;
        bool changes = false;
        int corner = 0;
        for (int z = 0; z < Coat.CornersDeep; z++)
        {
            for (int y = 0; y < Coat.CornersAcross; y++)
            {
                for (int x = 0; x < Coat.CornersAcross; x++)
                {
                    int at = PlaceOf(x, y, z);
                    int before = Math.Max((int)_around[at], 0);
                    int after = before;
                    Vector3 place = Coat.Turn(side, first + new Vector3(x, y, z));
                    float weight = GetWeight(place, in stamp, reach, radius, flatter);
                    if (weight > 0)
                    {
                        float target = stamp.IsInverted ? 0 : Whole;
                        if (smooths)
                        {
                            target = GetMean(at, before);
                        }

                        float share = 1 - MathF.Exp(-rate * weight);
                        float amount = before + ((target - before) * share);
                        after = (int)(amount + GetChance(place, stamp.Number));
                        if (stamp.IsInverted && amount < Least)
                        {
                            after = 0;
                        }
                    }

                    amounts[corner] = (byte)after;
                    changes = changes || after != _around[at] && (after != 0 || _around[at] != Missing);
                    corner++;
                }
            }
        }

        return changes;
    }

    // Lays a brick's amounts into every brick that has some of its corners and the layer, itself among them.
    private static void Spread(Coat coat, uint key, int layer, ReadOnlySpan<byte> amounts)
    {
        int side;
        int across;
        int up;
        int deep;
        Coat.ReadKey(key, out side, out across, out up, out deep);
        for (int z = -1; z <= 1; z++)
        {
            for (int y = -1; y <= 1; y++)
            {
                for (int x = -1; x <= 1; x++)
                {
                    int brick = coat.Find(Coat.KeyOf(side, across + x, up + y, deep + z));
                    int channel = brick < 0 ? -1 : coat.FindChannel(brick, layer);
                    if (channel < 0)
                    {
                        continue;
                    }

                    Overlap overlap = new Overlap(x, y, z, 0);
                    Span<byte> samples = coat.GetSamples(brick);
                    int different = 0;
                    for (int cornerZ = overlap.FirstZ; cornerZ <= overlap.LastZ; cornerZ++)
                    {
                        for (int cornerY = overlap.FirstY; cornerY <= overlap.LastY; cornerY++)
                        {
                            for (int cornerX = overlap.FirstX; cornerX <= overlap.LastX; cornerX++)
                            {
                                int from = (((cornerZ * Coat.CornersAcross) + cornerY) * Coat.CornersAcross) + cornerX;
                                ref byte sample = ref samples[(overlap.GetCorner(cornerX, cornerY, cornerZ) * Coat.BrickLayers) + channel];
                                different |= sample ^ amounts[from];
                                sample = amounts[from];
                            }
                        }
                    }

                    if (different != 0)
                    {
                        coat.MarkChanged(brick);
                    }
                }
            }
        }
    }

    // A corner stands for the surface up to a cell off it, so a narrow brush lays as much as a wide one; past that, depth counts more
    // than what lies across, by as much as the brush is wider than it reaches deep. What lies behind something is as far off as the way
    // round it is long.
    private static float GetWeight(Vector3 place, in CoatStamp stamp, CoatReach reach, float radius, float flatter)
    {
        Vector3 away = place - stamp.Centre;
        float deep = Vector3.Dot(away, stamp.Normal);
        float across = MathF.Max(away.LengthSquared() - (deep * deep), 0);
        float counted = MathF.Max(MathF.Abs(deep) - 1, 0) * flatter;
        float distance = MathF.Sqrt(across + (counted * counted));
        if (distance < radius)
        {
            distance += reach.GetDetour(place);
        }

        return Falloff.GetWeight(distance, radius, stamp.Falloff);
    }

    // The mean of what lies beside a corner, of as many of the six as there are.
    private float GetMean(int at, float own)
    {
        int sum = 0;
        int count = 0;
        Count(at - 1, ref sum, ref count);
        Count(at + 1, ref sum, ref count);
        Count(at - Across, ref sum, ref count);
        Count(at + Across, ref sum, ref count);
        Count(at - (Across * Across), ref sum, ref count);
        Count(at + (Across * Across), ref sum, ref count);
        return count == 0 ? own : (float)sum / count;
    }

    private void Count(int at, ref int sum, ref int count)
    {
        int amount = _around[at];
        if (amount != Missing)
        {
            sum += amount;
            count++;
        }
    }

    // A chance from 0 to just under 1, the same for a place in all bricks that hold it.
    private static float GetChance(Vector3 place, uint number)
    {
        ulong across = (ushort)(int)place.X;
        ulong up = (ushort)(int)place.Y;
        ulong deep = (ushort)(int)place.Z;
        SeededRandom random = new SeededRandom((across << 48) | (up << 32) | (deep << 16) | (number & 0xFFFF));
        return random.NextSingle();
    }

    private static int PlaceOf(int x, int y, int z)
    {
        return ((((z + 1) * Across) + y + 1) * Across) + x + 1;
    }

    /// <summary>The corners of a brick, counted from its own first, that a brick beside it has too: with a rim, also those so many beyond its own.</summary>
    private readonly struct Overlap
    {
        public readonly int FirstX;
        public readonly int FirstY;
        public readonly int FirstZ;
        public readonly int LastX;
        public readonly int LastY;
        public readonly int LastZ;

        private readonly int _first;

        public Overlap(int x, int y, int z, int rim)
        {
            int startX = x * Coat.CellsAcross;
            int startY = y * Coat.CellsAcross;
            int startZ = z * Coat.CellsDeep;
            FirstX = Math.Max(startX, -rim);
            FirstY = Math.Max(startY, -rim);
            FirstZ = Math.Max(startZ, -rim);
            LastX = Math.Min(startX, rim) + Coat.CellsAcross;
            LastY = Math.Min(startY, rim) + Coat.CellsAcross;
            LastZ = Math.Min(startZ, rim) + Coat.CellsDeep;
            _first = (((startZ * Coat.CornersAcross) + startY) * Coat.CornersAcross) + startX;
        }

        /// <summary>Which of the other brick's corners that is.</summary>
        public int GetCorner(int x, int y, int z)
        {
            return (((z * Coat.CornersAcross) + y) * Coat.CornersAcross) + x - _first;
        }
    }
}
