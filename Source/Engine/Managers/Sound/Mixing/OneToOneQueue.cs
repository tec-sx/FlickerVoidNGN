using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Straylight.Engine.Managers.Sound.Mixing;

/// <summary>
/// Items from one thread to one other without a lock: a ring of a fixed size that the producer writes only at its tail and the
/// consumer reads only at its head, the two ends on cache lines of their own.
/// </summary>
internal sealed class OneToOneQueue<T>
    where T : struct
{
    private readonly T[] _items;
    private readonly int _mask;
    private QueueEnds _ends;

    /// <summary>A queue holding at most <paramref name="capacity"/> items, a power of two.</summary>
    public OneToOneQueue(int capacity)
    {
        if (capacity <= 0 || (capacity & (capacity - 1)) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity), "A queue's capacity is a power of two.");
        }

        _items = new T[capacity];
        _mask = capacity - 1;
    }

    public int Capacity
    {
        get
        {
            return _items.Length;
        }
    }

    /// <summary>Adds an item at the tail, from the producing thread only; false when the queue is full.</summary>
    public bool TryAdd(in T item)
    {
        long tail = _ends.Tail;
        long head = Volatile.Read(ref _ends.Head);
        if (tail - head >= _items.Length)
        {
            return false;
        }

        _items[(int)(tail & _mask)] = item;
        Volatile.Write(ref _ends.Tail, tail + 1);
        return true;
    }

    /// <summary>Takes the item at the head, from the consuming thread only; false when the queue is empty.</summary>
    public bool TryTake(out T item)
    {
        long head = _ends.Head;
        long tail = Volatile.Read(ref _ends.Tail);
        if (head == tail)
        {
            item = default;
            return false;
        }

        int index = (int)(head & _mask);
        item = _items[index];
        if (RuntimeHelpers.IsReferenceOrContainsReferences<T>())
        {
            // The ring lets go of what the item named, so a played clip or source is not held by an old copy.
            _items[index] = default;
        }

        Volatile.Write(ref _ends.Head, head + 1);
        return true;
    }
}
