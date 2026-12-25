using System;
using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Curves;

/// <summary>
/// Rails laid in the world: a <see cref="Rail"/> on an entity, in that entity's space, so a rail moves and turns with its entity.
/// Whatever rides one (a camera, a tram, a patrol) asks for places along it in the world. Pattern: data-oriented table.
/// </summary>
public sealed class RailTable
{
    private readonly EntityMap _map = new EntityMap(8);
    private readonly TransformManager _transforms;
    private Rail?[] _rails;

    public RailTable(TransformManager transforms)
    {
        _transforms = transforms;
        _rails = new Rail?[_map.Capacity];
    }

    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    public ReadOnlySpan<Entity> Entities
    {
        get
        {
            return _map.Entities;
        }
    }

    /// <summary>Lays the rail on the entity, in place of the one it had; the entity needs a place.</summary>
    public void Add(Entity entity, Rail rail)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            row = _map.Add(entity);
            if (row == _rails.Length)
            {
                Grow();
            }
        }

        _rails[row] = rail;
    }

    public bool Has(Entity entity)
    {
        return _map.Has(entity);
    }

    public Rail? Get(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return null;
        }

        return _rails[row];
    }

    public void Remove(Entity entity)
    {
        int row;
        int moved;
        if (_map.Remove(entity, out row, out moved))
        {
            _rails[row] = _rails[moved];
            _rails[moved] = null;
        }
    }

    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
        }
    }

    /// <summary>The place a distance along the entity's rail, in the world.</summary>
    public Vector3 GetWorldPoint(Entity entity, float distance)
    {
        Rail rail = GetRail(entity);
        Vector3 local = rail.GetPoint(distance);
        return Vector3.Transform(local, _transforms.GetWorld(entity));
    }

    /// <summary>The way the entity's rail runs a distance along it, in the world, one unit long.</summary>
    public Vector3 GetWorldDirection(Entity entity, float distance)
    {
        Rail rail = GetRail(entity);
        Vector3 local = rail.GetDirection(distance);
        Vector3 turned = Vector3.TransformNormal(local, _transforms.GetWorld(entity));
        return Vector3.Normalize(turned);
    }

    /// <summary>How far along the entity's rail its place nearest a point of the world lies.</summary>
    public float FindNearest(Entity entity, Vector3 point)
    {
        Rail rail = GetRail(entity);
        Matrix4x4 inverse;
        Matrix4x4.Invert(_transforms.GetWorld(entity), out inverse);
        Vector3 local = Vector3.Transform(point, inverse);
        return rail.FindNearest(local);
    }

    private Rail GetRail(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            throw new InvalidOperationException("The entity has no rail.");
        }

        return _rails[row]!;
    }

    private void Grow()
    {
        int capacity = _rails.Length * 2;
        Array.Resize(ref _rails, capacity);
    }
}
