using System;
using System.Collections.Generic;

namespace Straylight.Engine.Services.Common;

/// <summary>Keeps items by handle, packed side by side so they can be walked in one sweep; for items whose fields are read together.</summary>
public sealed class HandleTable<T>
    where T : struct
{
    private readonly HandleMap _map;
    private T[] _items;

    public HandleTable(int capacity)
    {
        _map = new HandleMap(capacity);
        _items = new T[Math.Max(capacity, 1)];
    }

    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    /// <summary>Every live item, in a row.</summary>
    public Span<T> Items
    {
        get
        {
            return new Span<T>(_items, 0, _map.Count);
        }
    }

    public Handle Add(in T item)
    {
        Handle handle = _map.Add();
        if (_items.Length < _map.Capacity)
        {
            Array.Resize(ref _items, _map.Capacity);
        }

        _items[_map.Count - 1] = item;
        return handle;
    }

    /// <summary>The item itself, not a copy; throws for a handle whose item was removed.</summary>
    public ref T Get(Handle handle)
    {
        int slot = _map.GetSlot(handle);
        if (slot < 0)
        {
            throw new KeyNotFoundException("The handle's item was removed.");
        }

        return ref _items[slot];
    }

    public bool Contains(Handle handle)
    {
        return _map.Contains(handle);
    }

    public Handle GetHandle(int slot)
    {
        return _map.GetHandle(slot);
    }

    /// <summary>Removes the item; the last item moves into its place.</summary>
    public bool Remove(Handle handle)
    {
        int gap;
        int moved;
        if (!_map.Remove(handle, out gap, out moved))
        {
            return false;
        }

        _items[gap] = _items[moved];
        _items[moved] = default;
        return true;
    }
}
