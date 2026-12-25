using System;
using System.Collections.Generic;

namespace Straylight.Framework.Entities;

/// <summary>
/// The volumes of the loaded entities: one shape each, which the other rows of the entity give a meaning (fog, an indoor room,
/// probes, a decal, a trigger and what listens to it), so one box can be several things at once. Read before every row that uses it.
/// </summary>
public sealed class VolumeShapes
{
    private readonly Dictionary<Entity, VolumeShape> _shapes = new Dictionary<Entity, VolumeShape>();

    public int Count
    {
        get
        {
            return _shapes.Count;
        }
    }

    public void Set(Entity entity, in VolumeShape shape)
    {
        _shapes[entity] = shape;
    }

    public bool Has(Entity entity)
    {
        return _shapes.ContainsKey(entity);
    }

    /// <summary>The entity's volume; false when it has none.</summary>
    public bool TryGet(Entity entity, out VolumeShape shape)
    {
        return _shapes.TryGetValue(entity, out shape);
    }

    public void Remove(Entity entity)
    {
        _shapes.Remove(entity);
    }

    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        if (_shapes.Count == 0)
        {
            return;
        }

        for (int i = 0; i < destroyed.Length; i++)
        {
            _shapes.Remove(destroyed[i]);
        }
    }
}
