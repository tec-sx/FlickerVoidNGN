using System;
using System.Numerics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Graphics.Touches;

/// <summary>
/// The entities that part the grass and ring the water, each a ball about its place: a frame writes where each is and how fast it came
/// there into the world's render scene. Pattern: data-oriented table.
/// </summary>
public sealed class TouchTable
{
    private readonly TransformManager _transforms;
    private readonly EntityManager _entities;
    private readonly EntityMap _rows = new EntityMap(16);
    private float[] _radius = new float[16];
    private Vector3[] _last = new Vector3[16];

    // Whether the row's last place is one: not on the frame it came, nor on the one it is active again.
    private bool[] _follows = new bool[16];

    internal TouchTable(TransformManager transforms, EntityManager entities)
    {
        _transforms = transforms;
        _entities = entities;
    }

    public int Count
    {
        get
        {
            return _rows.Count;
        }
    }

    /// <summary>The entity touches what is within so many metres of it; a second time only the radius changes.</summary>
    public void Add(Entity entity, float radius)
    {
        if (!_transforms.Has(entity))
        {
            throw new ArgumentException("What touches has a transform.", nameof(entity));
        }

        int row = _rows.GetRow(entity);
        if (row < 0)
        {
            row = _rows.Add(entity);
            if (row == _radius.Length)
            {
                Array.Resize(ref _radius, _rows.Capacity);
                Array.Resize(ref _last, _rows.Capacity);
                Array.Resize(ref _follows, _rows.Capacity);
            }

            _follows[row] = false;
        }

        _radius[row] = radius;
    }

    public bool Remove(Entity entity)
    {
        int row;
        int moved;
        if (!_rows.Remove(entity, out row, out moved))
        {
            return false;
        }

        _radius[row] = _radius[moved];
        _last[row] = _last[moved];
        _follows[row] = _follows[moved];
        return true;
    }

    public bool Has(Entity entity)
    {
        return _rows.Has(entity);
    }

    public float GetRadius(Entity entity)
    {
        int row = _rows.GetRow(entity);
        if (row < 0)
        {
            throw new ArgumentException("The entity touches nothing.", nameof(entity));
        }

        return _radius[row];
    }

    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
        }
    }

    /// <summary>Adds the frame's touches to those other systems left there.</summary>
    internal void Write(TouchPoints touches, float seconds)
    {
        ReadOnlySpan<Entity> entities = _rows.Entities;
        for (int row = 0; row < entities.Length; row++)
        {
            Entity entity = entities[row];
            if (!_entities.IsActive(entity))
            {
                _follows[row] = false;
                continue;
            }

            Vector3 place = _transforms.GetWorldPosition(entity);
            Vector3 velocity = Vector3.Zero;
            if (_follows[row] && seconds > 0)
            {
                velocity = (place - _last[row]) / seconds;
            }

            touches.Add(place, _radius[row], velocity);
            _last[row] = place;
            _follows[row] = true;
        }
    }
}
