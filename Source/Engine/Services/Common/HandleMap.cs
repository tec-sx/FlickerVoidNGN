using System;

namespace Straylight.Engine.Services.Common;

/// <summary>
/// Gives out handles for rows a manager keeps side by side in its own arrays, one array per field. Adding puts the new row at the
/// end; removing tells the manager which row moves into the gap, so the live rows stay packed and a sweep over them reads memory in
/// order. A row number is used again only after 1024 others were freed, so its 8-bit generation is far from wrapping round
/// (Bitsquid's entity manager does the same).
/// </summary>
public sealed class HandleMap
{
    private const int MinimumFree = Handle.ReuseAfter;

    private int[] _slotOf;
    private byte[] _generationOf;
    private int[] _indexOf;
    private int[] _free;
    private int _freeHead;
    private int _freeCount;
    private int _count;
    private int _nextIndex;

    public HandleMap(int capacity)
    {
        int size = Math.Max(capacity, 1);
        _slotOf = new int[size];
        _generationOf = new byte[size];
        _indexOf = new int[size];
        _free = new int[MinimumFree * 2];
    }

    /// <summary>Live rows, side by side from 0.</summary>
    public int Count => _count;

    public int Capacity
    {
        get
        {
            return _indexOf.Length;
        }
    }

    /// <summary>A new row at the end, row <see cref="Count"/> minus one; the arrays it names must be at least <see cref="Capacity"/> long.</summary>
    public Handle Add()
    {
        int index;
        if (_freeCount > MinimumFree)
        {
            index = _free[_freeHead];
            _freeHead++;
            if (_freeHead == _free.Length)
            {
                _freeHead = 0;
            }

            _freeCount--;
        }
        else
        {
            if (_nextIndex > Handle.MaxIndex)
            {
                throw new InvalidOperationException("A handle map holds at most 16,777,216 rows.");
            }

            index = _nextIndex;
            _nextIndex++;
            if (index >= _slotOf.Length)
            {
                GrowIndices();
            }

            _generationOf[index] = 1;
        }

        if (_count == _indexOf.Length)
        {
            int size = _indexOf.Length * 2;
            Array.Resize(ref _indexOf, size);
        }

        int slot = _count;
        _slotOf[index] = slot;
        _indexOf[slot] = index;
        _count++;
        return new Handle(index, _generationOf[index]);
    }

    public bool Contains(Handle handle)
    {
        return GetSlot(handle) >= 0;
    }

    /// <summary>The row the handle names, or -1 when its row was removed.</summary>
    public int GetSlot(Handle handle)
    {
        int index = handle.Index;
        if ((uint)index >= (uint)_nextIndex || handle.Generation != _generationOf[index])
        {
            return -1;
        }

        return _slotOf[index];
    }

    /// <summary>The handle of a live row.</summary>
    public Handle GetHandle(int slot)
    {
        if ((uint)slot >= (uint)_count)
        {
            throw new ArgumentOutOfRangeException(nameof(slot));
        }

        int index = _indexOf[slot];
        return new Handle(index, _generationOf[index]);
    }

    /// <summary>
    /// Removes the handle's row. The owner then copies row <paramref name="moved"/> of each of its arrays into row
    /// <paramref name="gap"/>; they are the same row when the removed one was last. False, moving nothing, for a stale handle.
    /// </summary>
    public bool Remove(Handle handle, out int gap, out int moved)
    {
        gap = GetSlot(handle);
        moved = gap;
        if (gap < 0)
        {
            return false;
        }

        int index = handle.Index;
        int last = _count - 1;
        if (gap != last)
        {
            int lastIndex = _indexOf[last];
            _indexOf[gap] = lastIndex;
            _slotOf[lastIndex] = gap;
            moved = last;
        }

        _count--;
        byte generation = _generationOf[index];
        generation++;
        if (generation == 0)
        {
            generation = 1;
        }

        _generationOf[index] = generation;
        _slotOf[index] = -1;
        AddFree(index);
        return true;
    }

    private void AddFree(int index)
    {
        if (_freeCount == _free.Length)
        {
            int[] free = new int[_free.Length * 2];
            for (int position = 0; position < _freeCount; position++)
            {
                int from = _freeHead + position;
                if (from >= _free.Length)
                {
                    from -= _free.Length;
                }

                free[position] = _free[from];
            }

            _free = free;
            _freeHead = 0;
        }

        int tail = _freeHead + _freeCount;
        if (tail >= _free.Length)
        {
            tail -= _free.Length;
        }

        _free[tail] = index;
        _freeCount++;
    }

    private void GrowIndices()
    {
        int size = _slotOf.Length * 2;
        Array.Resize(ref _slotOf, size);
        Array.Resize(ref _generationOf, size);
    }
}
