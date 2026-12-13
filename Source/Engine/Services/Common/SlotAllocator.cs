using System;

namespace Straylight.Engine.Services.Common;

/// <summary>Gives out and takes back numbered slots, such as places in the GPU's bindless arrays; a freed slot is given out first.</summary>
public sealed class SlotAllocator
{
    private readonly int _capacity;
    private readonly int[] _free;
    private int _freeCount;
    private int _next;
    private int _used;

    /// <summary>Slots from <paramref name="first"/> up to, not including, <paramref name="capacity"/>; the ones below are kept, such as for a placeholder.</summary>
    public SlotAllocator(int first, int capacity)
    {
        _capacity = capacity;
        _next = first;
        _free = new int[Math.Max(capacity - first, 1)];
    }

    public int Capacity => _capacity;

    /// <summary>Slots given out and not freed.</summary>
    public int Used => _used;

    public int Allocate()
    {
        _used++;
        if (_freeCount > 0)
        {
            _freeCount--;
            return _free[_freeCount];
        }

        if (_next >= _capacity)
        {
            _used--;
            throw new InvalidOperationException("All " + _capacity + " slots are in use.");
        }

        int slot = _next;
        _next++;
        return slot;
    }

    public void Free(int slot)
    {
        _free[_freeCount] = slot;
        _freeCount++;
        _used--;
    }
}
