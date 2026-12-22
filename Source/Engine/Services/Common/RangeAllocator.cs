using System;
using System.Collections.Generic;

namespace Straylight.Engine.Services.Common;

/// <summary>
/// Cuts ranges out of a length, such as a block of GPU memory or a buffer many meshes share: each from the smallest free range it
/// fits in, and joined with its free neighbours as it is given back. Who takes a range keeps its start and its length.
/// </summary>
public sealed class RangeAllocator
{
    // The free ranges, by where they start.
    private readonly List<FreeRange> _ranges = new List<FreeRange>();
    private readonly long _length;
    private long _free;

    public RangeAllocator(long length)
    {
        _length = length;
        _free = length;
        _ranges.Add(new FreeRange(0, length));
    }

    /// <summary>What is not taken, in however many pieces.</summary>
    public long Free => _free;

    public bool IsEmpty
    {
        get
        {
            return _free == _length;
        }
    }

    /// <summary>Takes a range whose start is a multiple of <paramref name="alignment"/>; false when no free range has room for it.</summary>
    public bool TryTake(long length, long alignment, out long start)
    {
        int best = -1;
        long bestLength = long.MaxValue;
        start = 0;
        for (int index = 0; index < _ranges.Count; index++)
        {
            FreeRange range = _ranges[index];
            if (range.Length < length || range.Length >= bestLength)
            {
                continue;
            }

            long aligned = Align(range.Start, alignment);
            if (aligned + length <= range.End)
            {
                best = index;
                bestLength = range.Length;
                start = aligned;
            }
        }

        if (best < 0)
        {
            return false;
        }

        FreeRange from = _ranges[best];
        FreeRange before = new FreeRange(from.Start, start - from.Start);
        FreeRange after = new FreeRange(start + length, from.End - start - length);
        if (before.Length > 0 && after.Length > 0)
        {
            _ranges[best] = before;
            _ranges.Insert(best + 1, after);
        }
        else if (before.Length > 0)
        {
            _ranges[best] = before;
        }
        else if (after.Length > 0)
        {
            _ranges[best] = after;
        }
        else
        {
            _ranges.RemoveAt(best);
        }

        _free -= length;
        return true;
    }

    /// <summary>Gives a taken range back, with the start and the length it was taken with.</summary>
    public void Give(long start, long length)
    {
        int next = FindNext(start);
        long end = start + length;
        bool joinsNext = next < _ranges.Count && _ranges[next].Start == end;
        bool joinsPrevious = next > 0 && _ranges[next - 1].End == start;
        if ((next < _ranges.Count && _ranges[next].Start < end) || (next > 0 && _ranges[next - 1].End > start))
        {
            throw new InvalidOperationException("The range is free already.");
        }

        if (joinsNext)
        {
            end = _ranges[next].End;
            _ranges.RemoveAt(next);
        }

        if (joinsPrevious)
        {
            long first = _ranges[next - 1].Start;
            _ranges[next - 1] = new FreeRange(first, end - first);
        }
        else
        {
            _ranges.Insert(next, new FreeRange(start, end - start));
        }

        _free += length;
    }

    private static long Align(long value, long alignment)
    {
        long over = value % alignment;
        if (over == 0)
        {
            return value;
        }

        return value + alignment - over;
    }

    // The first free range starting after a place, by halving.
    private int FindNext(long start)
    {
        int low = 0;
        int high = _ranges.Count;
        while (low < high)
        {
            int middle = (low + high) / 2;
            if (_ranges[middle].Start <= start)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    private readonly struct FreeRange
    {
        public readonly long Start;
        public readonly long Length;

        public FreeRange(long start, long length)
        {
            Start = start;
            Length = length;
        }

        public long End
        {
            get
            {
                return Start + Length;
            }
        }
    }
}
