using System;
using Straylight.Engine.Threads;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Batches;

namespace Straylight.Extensions.Boids;

/// <summary>
/// The flocks, each on an entity whose instance batch it flies: the batch says what a boid looks like, the flock where its copies are.
/// Pattern: data-oriented table.
/// </summary>
public sealed class FlockTable
{
    private readonly EntityManager _entities;
    private readonly EntityNames _names;
    private readonly EntityMap _map = new EntityMap(4);
    private Flock[] _flocks;

    internal FlockTable(EntityManager entities, EntityNames names)
    {
        _entities = entities;
        _names = names;
        _flocks = new Flock[_map.Capacity];
    }

    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    /// <summary>A flock on the entity in place of any it had, its boids spread through its home; the same entity's start the same every time.</summary>
    public void Add(Entity entity, in FlockDescription description)
    {
        EntityId id = _names.GetId(entity);
        int row = _map.Add(entity);
        if (row == _flocks.Length)
        {
            Array.Resize(ref _flocks, _map.Capacity);
        }

        _flocks[row] = new Flock(in description, id.Value);
    }

    public bool Has(Entity entity)
    {
        return _map.Has(entity);
    }

    public ref readonly FlockDescription Get(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            throw new ArgumentException("The entity has no flock.", nameof(entity));
        }

        return ref _flocks[row].Description;
    }

    public bool Remove(Entity entity)
    {
        int row;
        int moved;
        if (!_map.Remove(entity, out row, out moved))
        {
            return false;
        }

        _flocks[row] = _flocks[moved];
        _flocks[moved] = null!;
        return true;
    }

    /// <summary>
    /// Flies every flock on by the seconds, none for those that stand still, and gives each batch its copies where they changed or the
    /// batch is a new one. A flock without a batch, or on an inactive entity, waits.
    /// </summary>
    internal void Update(float seconds, InstanceBatchTable batches, ThreadManager threads)
    {
        for (int row = 0; row < _map.Count; row++)
        {
            Entity entity = _map.GetEntity(row);
            BatchHandle batch = batches.Get(entity);
            if (batch.IsNone || !_entities.IsActive(entity))
            {
                continue;
            }

            Flock flock = _flocks[row];
            bool isNew = flock.Shown.Value != batch.Value;
            if (seconds == 0 && !isNew)
            {
                continue;
            }

            if (seconds > 0)
            {
                flock.Step(seconds, threads);
            }

            batches.Update(batch, flock.Copies);
            flock.Shown = batch;
        }
    }
}
