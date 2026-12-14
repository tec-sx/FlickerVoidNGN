using System;

namespace Straylight.Engine.Services.Common;

/// <summary>
/// Gives out and takes back numbered slots, such as places in the GPU's bindless arrays or the rows of a table. Freed slots wait in line
/// and the oldest is given out first, once more of them wait than the allocator was told to keep back, or when no new slot is left.
/// </summary>
public sealed class SlotAllocator
{
    private readonly int _capacity;
    private readonly int _reuseAfter;
    private readonly int[] _free;
    private int _freeHead;
    private int _freeCount;
    private int _next;
    private int _used;

    /// <summary>Slots from <paramref name="first"/> up to, not including, <paramref name="capacity"/>; the ones below are kept, such as for a placeholder.</summary>
    public SlotAllocator(int first, int capacity)
        : this(first, capacity, 0)
    {
    }

    /// <summary>
    /// As the other, but a freed slot is given out again only while more than <paramref name="reuseAfter"/> others wait behind it or no
    /// new slot is left: rows whose handles carry a generation pass <see cref="Handle.ReuseAfter"/>.
    /// </summary>
    public SlotAllocator(int first, int capacity, int reuseAfter)
    {
        _capacity = capacity;
        _reuseAfter = reuseAfter;
        _next = first;
        _free = new int[Math.Max(capacity - first, 1)];
    }

    public int Capacity
    {
        get
        {
            return _capacity;
        }
    }

    /// <summary>Slots given out and not freed.</summary>
    public int Used
    {
        get
        {
            return _used;
        }
    }

    public int Allocate()
    {
        bool noneNew = _next >= _capacity;
        if (_freeCount > 0 && (_freeCount > _reuseAfter || noneNew))
        {
            int freed = _free[_freeHead];
            _freeHead++;
            if (_freeHead == _free.Length)
            {
                _freeHead = 0;
            }

            _freeCount--;
            _used++;
            return freed;
        }

        if (noneNew)
        {
            throw new InvalidOperationException("All " + _capacity + " slots are in use.");
        }

        int slot = _next;
        _next++;
        _used++;
        return slot;
    }

    public void Free(int slot)
    {
        int tail = _freeHead + _freeCount;
        if (tail >= _free.Length)
        {
            tail -= _free.Length;
        }

        _free[tail] = slot;
        _freeCount++;
        _used--;
    }
}
