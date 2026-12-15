using System;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Presentation.Audio;

/// <summary>
/// How rooms ring, by entity: the room itself is a physics area of a kind under <c>Room</c> on the same entity, and the area the
/// ears are in is the room heard. An area under <c>Room</c> with no row here is indoors and dry. Pattern: data-oriented table.
/// </summary>
public sealed class RoomTable
{
    private readonly EntityMap _map = new EntityMap(16);
    private AudioRoom[] _rooms;

    internal RoomTable()
    {
        _rooms = new AudioRoom[_map.Capacity];
    }

    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    /// <summary>Gives the entity's room how it rings, in place of what it had.</summary>
    public void Set(Entity entity, in AudioRoom room)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            row = _map.Add(entity);
            if (row == _rooms.Length)
            {
                Array.Resize(ref _rooms, _rooms.Length * 2);
            }
        }

        _rooms[row] = room;
    }

    public bool Remove(Entity entity)
    {
        int row;
        int moved;
        if (!_map.Remove(entity, out row, out moved))
        {
            return false;
        }

        _rooms[row] = _rooms[moved];
        return true;
    }

    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
        }
    }

    public bool Has(Entity entity)
    {
        return _map.Has(entity);
    }

    /// <summary>False, with <paramref name="room"/> left as it was, when the entity has no row.</summary>
    public bool TryGet(Entity entity, ref AudioRoom room)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return false;
        }

        room = _rooms[row];
        return true;
    }
}
