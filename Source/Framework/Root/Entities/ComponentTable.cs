using System;
using System.Collections.Generic;

namespace Straylight.Framework.Entities;

/// <summary>
/// A ready-made table of structs over an <see cref="EntityMap"/>, for a component that is small and not walked by thousands every
/// frame. Managers with hot data keep their own arrays, one per field.
/// </summary>
public sealed class ComponentTable<T> where T : struct
{
    private readonly EntityMap _map;
    private T[] _rows;

    public ComponentTable()
        : this(16)
    {
    }

    public ComponentTable(int capacity)
    {
        _map = new EntityMap(capacity);
        _rows = new T[_map.Capacity];
    }

    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    public Span<T> Rows
    {
        get
        {
            return new Span<T>(_rows, 0, _map.Count);
        }
    }

    /// <summary>The entity of each row, by row.</summary>
    public ReadOnlySpan<Entity> Entities
    {
        get
        {
            return _map.Entities;
        }
    }

    /// <summary>The entity's new row, empty, to fill in.</summary>
    public ref T Add(Entity entity)
    {
        int row = _map.Add(entity);
        if (_rows.Length < _map.Capacity)
        {
            Array.Resize(ref _rows, _map.Capacity);
        }

        _rows[row] = default;
        return ref _rows[row];
    }

    public bool Remove(Entity entity)
    {
        int row;
        int movedRow;
        if (!_map.Remove(entity, out row, out movedRow))
        {
            return false;
        }

        _rows[row] = _rows[movedRow];
        _rows[movedRow] = default;
        return true;
    }

    public bool Has(Entity entity)
    {
        return _map.GetRow(entity) >= 0;
    }

    /// <summary>The entity's row itself, to read or change; throws when the entity has none.</summary>
    public ref T Get(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            throw new KeyNotFoundException("The entity has no row in this table.");
        }

        return ref _rows[row];
    }

    /// <summary>The entity's row, or -1 and false when it has none.</summary>
    public bool TryGetRow(Entity entity, out int row)
    {
        row = _map.GetRow(entity);
        return row >= 0;
    }
}
