using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Engine.Graphics.Rendering.Decals;

/// <summary>
/// The boxes round the frame's decals, to ask of every draw whether one meets it. Those near each other lie together, eight to a
/// block with a box round all eight, so that most of a thousand are passed over by sixteen tests of eight blocks each.
/// </summary>
internal sealed class DecalBoxes
{
    private const int Width = 8;

    // How wide the strips are, in metres, along x and along z in each, that the boxes are laid out by.
    private const float Strip = 4;

    // A box's corners and carrier by its place, then the box round each block of eight; both filled up to whole eights with boxes nothing meets.
    private readonly Corners _boxes = new Corners();
    private readonly Corners _blocks = new Corners();
    private int[] _carriers = Array.Empty<int>();
    private uint[] _strips = Array.Empty<uint>();
    private int[] _order = Array.Empty<int>();
    private int _blockCount;

    /// <summary>Takes the boxes of a frame, in place of those before.</summary>
    public void Fill(ReadOnlySpan<Bounds> boxes, ReadOnlySpan<int> carriers)
    {
        int count = boxes.Length;
        _blockCount = (count + Width - 1) / Width;
        if (count == 0)
        {
            return;
        }

        int places = _blockCount * Width;
        if (_order.Length < places)
        {
            int capacity = TableArrays.Grown(_order.Length, places);
            Array.Resize(ref _order, capacity);
            Array.Resize(ref _strips, capacity);
            Array.Resize(ref _carriers, capacity);
        }

        for (int i = 0; i < count; i++)
        {
            Vector3 middle = boxes[i].Center;
            _strips[i] = (StripOf(middle.X) << 16) | StripOf(middle.Z);
            _order[i] = i;
        }

        Array.Sort(_strips, _order, 0, count);
        int blockPlaces = ((_blockCount + Width - 1) / Width) * Width;
        _boxes.Ensure(places);
        _blocks.Ensure(blockPlaces);
        for (int block = 0; block < _blockCount; block++)
        {
            Bounds round = Bounds.Empty;
            for (int place = block * Width; place < (block + 1) * Width; place++)
            {
                Bounds box = Bounds.Empty;
                _carriers[place] = 0;
                if (place < count)
                {
                    int index = _order[place];
                    box = boxes[index];
                    _carriers[place] = carriers[index];
                }

                _boxes.Set(place, in box);
                round = round.Include(in box);
            }

            _blocks.Set(block, in round);
        }

        for (int block = _blockCount; block < blockPlaces; block++)
        {
            Bounds none = Bounds.Empty;
            _blocks.Set(block, in none);
        }
    }

    /// <summary>Whether a decal of the carrier meets the box.</summary>
    public bool Meets(in Bounds box, int carrier)
    {
        Vector256<float> minX = Vector256.Create(box.Min.X);
        Vector256<float> minY = Vector256.Create(box.Min.Y);
        Vector256<float> minZ = Vector256.Create(box.Min.Z);
        Vector256<float> maxX = Vector256.Create(box.Max.X);
        Vector256<float> maxY = Vector256.Create(box.Max.Y);
        Vector256<float> maxZ = Vector256.Create(box.Max.Z);
        Vector256<int> wanted = Vector256.Create(carrier);
        for (int first = 0; first < _blockCount; first += Width)
        {
            uint reached = _blocks.Meet(first, minX, minY, minZ, maxX, maxY, maxZ).ExtractMostSignificantBits();
            while (reached != 0)
            {
                int place = (first + BitOperations.TrailingZeroCount(reached)) * Width;
                reached &= reached - 1;
                Vector256<int> carriers = Vector256.LoadUnsafe(ref _carriers[place]);
                Vector256<int> alike = Vector256.Equals(carriers, wanted);
                Vector256<int> met = _boxes.Meet(place, minX, minY, minZ, maxX, maxY, maxZ) & alike;
                if (met != Vector256<int>.Zero)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static uint StripOf(float along)
    {
        return (uint)(int)MathF.Floor(along / Strip) & 0xFFFF;
    }

    /// <summary>Boxes by their corners, one array a coordinate.</summary>
    private sealed class Corners
    {
        private float[] _minX = Array.Empty<float>();
        private float[] _minY = Array.Empty<float>();
        private float[] _minZ = Array.Empty<float>();
        private float[] _maxX = Array.Empty<float>();
        private float[] _maxY = Array.Empty<float>();
        private float[] _maxZ = Array.Empty<float>();

        public void Ensure(int count)
        {
            if (_minX.Length >= count)
            {
                return;
            }

            int capacity = TableArrays.Grown(_minX.Length, count);
            Array.Resize(ref _minX, capacity);
            Array.Resize(ref _minY, capacity);
            Array.Resize(ref _minZ, capacity);
            Array.Resize(ref _maxX, capacity);
            Array.Resize(ref _maxY, capacity);
            Array.Resize(ref _maxZ, capacity);
        }

        public void Set(int place, in Bounds box)
        {
            _minX[place] = box.Min.X;
            _minY[place] = box.Min.Y;
            _minZ[place] = box.Min.Z;
            _maxX[place] = box.Max.X;
            _maxY[place] = box.Max.Y;
            _maxZ[place] = box.Max.Z;
        }

        // Which of the eight from the place on meet a box, all bits set in the lane of each that does.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector256<int> Meet(int place, Vector256<float> minX, Vector256<float> minY, Vector256<float> minZ, Vector256<float> maxX, Vector256<float> maxY, Vector256<float> maxZ)
        {
            Vector256<float> met = Vector256.LessThanOrEqual(Vector256.LoadUnsafe(ref _minX[place]), maxX);
            met &= Vector256.GreaterThanOrEqual(Vector256.LoadUnsafe(ref _maxX[place]), minX);
            met &= Vector256.LessThanOrEqual(Vector256.LoadUnsafe(ref _minY[place]), maxY);
            met &= Vector256.GreaterThanOrEqual(Vector256.LoadUnsafe(ref _maxY[place]), minY);
            met &= Vector256.LessThanOrEqual(Vector256.LoadUnsafe(ref _minZ[place]), maxZ);
            met &= Vector256.GreaterThanOrEqual(Vector256.LoadUnsafe(ref _maxZ[place]), minZ);
            return met.AsInt32();
        }
    }
}
