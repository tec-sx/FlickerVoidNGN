using System;
using System.Runtime.CompilerServices;

namespace Straylight.Framework.Events;

/// <summary>
/// What happened since its owner's last turn, as plain structs in a row. The part it happened in adds; whoever cares walks it on its
/// own turn; nothing is called back. It grows to the largest frame and then allocates nothing.
/// </summary>
public sealed class EventList<T> where T : struct
{
    private T[] _items;
    private int _count;

    public EventList()
        : this(16)
    {
    }

    public EventList(int capacity)
    {
        _items = new T[Math.Max(capacity, 1)];
    }

    public int Count
    {
        get
        {
            return _count;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Add(in T item)
    {
        int count = _count;
        if (count == _items.Length)
        {
            Grow();
        }

        _items[count] = item;
        _count = count + 1;
    }

    // Kept out of Add, so Add stays small enough to be inlined and the row is written straight into the array.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Grow()
    {
        Array.Resize(ref _items, _items.Length * 2);
    }

    public ReadOnlySpan<T> AsSpan()
    {
        return new ReadOnlySpan<T>(_items, 0, _count);
    }

    /// <summary>By its owner, when its turn comes round again, so every reader sees each entry once.</summary>
    public void Clear()
    {
        _count = 0;
    }
}
