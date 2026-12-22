using System;
using System.Collections.Generic;

namespace Straylight.Framework.Entities;

/// <summary>
/// The three names of an entity kept apart: its runtime <see cref="Entity"/>, its <see cref="EntityId"/> in files and saves, and the
/// name tools and logs show, which is never identity.
/// </summary>
public sealed class EntityNames
{
    private readonly EntityManager _entities;
    private readonly EntityMap _map;
    private readonly Dictionary<EntityId, Entity> _byId;
    private EntityId[] _ids;
    private string?[] _names;

    public EntityNames(EntityManager entities)
        : this(entities, 256)
    {
    }

    public EntityNames(EntityManager entities, int capacity)
    {
        _entities = entities;
        _map = new EntityMap(capacity);
        _byId = new Dictionary<EntityId, Entity>(capacity);
        _ids = new EntityId[_map.Capacity];
        _names = new string?[_map.Capacity];
    }

    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    /// <summary>Gives the entity its file id and its name for tools, in place of any it had. An id names one entity, and is free as soon as its entity is destroyed.</summary>
    public void Set(Entity entity, EntityId id, string? name)
    {
        Entity named = Find(id);
        if (!named.IsNone && named != entity)
        {
            throw new InvalidOperationException("Two entities cannot share one id.");
        }

        int row = _map.GetRow(entity);
        if (row < 0)
        {
            row = _map.Add(entity);
            if (_ids.Length < _map.Capacity)
            {
                Array.Resize(ref _ids, _map.Capacity);
                Array.Resize(ref _names, _map.Capacity);
            }
        }
        else
        {
            FreeId(entity, _ids[row]);
        }

        _ids[row] = id;
        _names[row] = name;
        _byId[id] = entity;
    }

    public void Remove(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return;
        }

        FreeId(entity, _ids[row]);
        int gap;
        int last;
        _map.Remove(entity, out gap, out last);
        _ids[gap] = _ids[last];
        _names[gap] = _names[last];
        _names[last] = null;
    }

    /// <summary>At the frame's end, the names of every entity destroyed in it.</summary>
    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
        }
    }

    /// <summary><see cref="EntityId.None"/> when the entity has no id.</summary>
    public EntityId GetId(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return EntityId.None;
        }

        return _ids[row];
    }

    /// <summary><see cref="Entity.None"/> when no living entity has the id.</summary>
    public Entity Find(EntityId id)
    {
        Entity entity;
        if (_byId.TryGetValue(id, out entity) && _entities.IsAlive(entity))
        {
            return entity;
        }

        return Entity.None;
    }

    /// <summary>For tools and logs; empty when the entity has no name.</summary>
    public string GetName(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return string.Empty;
        }

        string? name = _names[row];
        if (name == null)
        {
            return string.Empty;
        }

        return name;
    }

    // The id names the entity no more, unless another took it since this one was destroyed.
    private void FreeId(Entity entity, EntityId id)
    {
        Entity named;
        if (_byId.TryGetValue(id, out named) && named == entity)
        {
            _byId.Remove(id);
        }
    }
}
