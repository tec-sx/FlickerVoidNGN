using System;
using System.Runtime.CompilerServices;

namespace Straylight.Framework.Entities;

/// <summary>
/// The rows of one table: from an entity to its row in one read, from a row to its entity, and the rows packed with no gaps. Each
/// index keeps its row beside the entity that has it, so one eight-byte read finds the row and tells a past life of the index from
/// the present one. Removing a row moves the last row into the gap, and the table's owner moves each of its own arrays the same way
/// (Bitsquid's packed array with an index, Niklas Gray, 2014).
/// </summary>
public sealed class EntityMap
{
    private Slot[] _slots;
    private Entity[] _entities;
    private int _count;

    public EntityMap()
        : this(64)
    {
    }

    public EntityMap(int capacity)
    {
        int size = Math.Max(capacity, 1);
        _slots = new Slot[size];
        Array.Fill(_slots, Slot.Empty);
        _entities = new Entity[size];
    }

    public int Count
    {
        get
        {
            return _count;
        }
    }

    /// <summary>The rows there are room for before the map grows; a table's own arrays follow it.</summary>
    public int Capacity
    {
        get
        {
            return _entities.Length;
        }
    }

    /// <summary>The entity of each row, by row.</summary>
    public ReadOnlySpan<Entity> Entities
    {
        get
        {
            return new ReadOnlySpan<Entity>(_entities, 0, _count);
        }
    }

    /// <summary>The new row, at the end. An entity has one row at most.</summary>
    public int Add(Entity entity)
    {
        if (entity.IsNone)
        {
            throw new ArgumentException("None has no row.", nameof(entity));
        }

        int index = entity.Index;
        if (index >= _slots.Length)
        {
            GrowIndices(index);
        }
        else if (_slots[index].Value == entity.Value)
        {
            throw new InvalidOperationException("The entity already has a row in this table.");
        }

        if (_count == _entities.Length)
        {
            Array.Resize(ref _entities, _entities.Length * 2);
        }

        int row = _count;
        _entities[row] = entity;
        _slots[index] = new Slot(row, entity.Value);
        _count++;
        return row;
    }

    /// <summary>
    /// Takes the entity's row away and moves the last row into it: the owner copies its row <paramref name="movedRow"/> into
    /// <paramref name="row"/> (the same row when the removed one was last). False, with both -1, when the entity had no row.
    /// </summary>
    public bool Remove(Entity entity, out int row, out int movedRow)
    {
        row = GetRow(entity);
        if (row < 0)
        {
            movedRow = -1;
            return false;
        }

        int last = _count - 1;
        Entity moved = _entities[last];
        _entities[row] = moved;
        _slots[moved.Index].Row = row;
        _slots[entity.Index] = Slot.Empty;
        _count = last;
        movedRow = last;
        return true;
    }

    /// <summary>-1 when the entity has no row.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int GetRow(Entity entity)
    {
        int index = entity.Index;
        Slot[] slots = _slots;
        if ((uint)index < (uint)slots.Length)
        {
            ref Slot slot = ref slots[index];
            if (slot.Value == entity.Value)
            {
                return slot.Row;
            }
        }

        return -1;
    }

    public bool Has(Entity entity)
    {
        return GetRow(entity) >= 0;
    }

    public Entity GetEntity(int row)
    {
        return _entities[row];
    }

    public void Reserve(int rows)
    {
        if (rows > _entities.Length)
        {
            Array.Resize(ref _entities, rows);
        }
    }

    /// <summary>Puts the rows in a new order: old row i becomes row <paramref name="newRows"/>[i]. The owner moves its arrays the same way.</summary>
    public void Reorder(ReadOnlySpan<int> newRows)
    {
        for (int row = 0; row < _count; row++)
        {
            _slots[_entities[row].Index].Row = newRows[row];
        }

        for (int row = 0; row < _count; row++)
        {
            int target = _slots[_entities[row].Index].Row;
            while (target != row)
            {
                Entity moved = _entities[target];
                _entities[target] = _entities[row];
                _entities[row] = moved;
                target = _slots[moved.Index].Row;
            }
        }
    }

    private void GrowIndices(int index)
    {
        int size = _slots.Length;
        while (size <= index)
        {
            size *= 2;
        }

        int old = _slots.Length;
        Array.Resize(ref _slots, Math.Min(size, Entity.MaxIndex + 1));
        Array.Fill(_slots, Slot.Empty, old, _slots.Length - old);
    }

    // An index's row and the entity that has it; an index with no row keeps -1 beside the value of none, so asking for none finds no row.
    private struct Slot
    {
        public static readonly Slot Empty = new Slot(-1, 0);

        public int Row;
        public uint Value;

        public Slot(int row, uint value)
        {
            Row = row;
            Value = value;
        }
    }
}
