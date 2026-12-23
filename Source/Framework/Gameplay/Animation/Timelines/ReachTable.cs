using System;
using System.Numerics;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Animation.Timelines;

/// <summary>
/// Where things are reached from, by entity: the point a timeline's <c>Reach</c> place stands for and the named places on it, in the
/// thing's own space, turned into the world as the thing stands when asked. A thing without a row is reached at its origin.
/// Pattern: data-oriented table.
/// </summary>
public sealed class ReachTable
{
    private readonly EntityMap _map = new EntityMap(64);
    private readonly TransformManager _transforms;
    private ReachPoint[] _points;
    private ReachPlace[][] _places;
    private bool[] _owned;

    public ReachTable(TransformManager transforms)
    {
        _transforms = transforms;
        _points = new ReachPoint[_map.Capacity];
        _places = new ReachPlace[_map.Capacity][];
        _owned = new bool[_map.Capacity];
    }

    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    /// <summary>Gives the entity its reach point and named places, in place of any it had.</summary>
    public void Add(Entity entity, in ReachPoint point, ReachPlace[] places)
    {
        Add(entity, in point, places, false);
    }

    /// <summary>As <see cref="Add"/>, for another table that makes the row and takes it away, so the entity's <c>reach</c> is not written with its scene.</summary>
    public void AddOwned(Entity entity, in ReachPoint point, ReachPlace[] places)
    {
        Add(entity, in point, places, true);
    }

    /// <summary>Whether another table made the row with <see cref="AddOwned"/>.</summary>
    public bool IsOwned(Entity entity)
    {
        int row = _map.GetRow(entity);
        return row >= 0 && _owned[row];
    }

    public bool Remove(Entity entity)
    {
        int gap;
        int last;
        if (!_map.Remove(entity, out gap, out last))
        {
            return false;
        }

        _points[gap] = _points[last];
        _places[gap] = _places[last];
        _owned[gap] = _owned[last];
        _places[last] = Array.Empty<ReachPlace>();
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

    public bool TryGet(Entity entity, out ReachPoint point)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            point = default;
            return false;
        }

        point = _points[row];
        return true;
    }

    public ReadOnlySpan<ReachPlace> GetPlaces(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return ReadOnlySpan<ReachPlace>.Empty;
        }

        return _places[row];
    }

    /// <summary>The thing's reach point in the world; its origin when it has none.</summary>
    public Vector3 GetPoint(Entity entity)
    {
        ref readonly Matrix4x4 world = ref _transforms.GetWorld(entity);
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return world.Translation;
        }

        return Vector3.Transform(_points[row].Point, world);
    }

    /// <summary>The named place on the thing, in the world; false when it has none of the name.</summary>
    public bool TryGetPlace(Entity entity, string name, out Vector3 position, out Quaternion rotation)
    {
        ReadOnlySpan<ReachPlace> places = GetPlaces(entity);
        for (int i = 0; i < places.Length; i++)
        {
            if (string.Equals(places[i].Name, name, StringComparison.Ordinal))
            {
                ref readonly Matrix4x4 world = ref _transforms.GetWorld(entity);
                position = Vector3.Transform(places[i].Position, world);
                Quaternion turn = _transforms.GetWorldRotation(entity);
                rotation = Quaternion.Normalize(turn * places[i].Rotation);
                return true;
            }
        }

        position = default;
        rotation = Quaternion.Identity;
        return false;
    }

    /// <summary>What a stance reads of the thing reached at <paramref name="point"/>, its face, stand and sweep turned into the world.</summary>
    public StanceTarget GetStanceTarget(Entity entity, Vector3 point)
    {
        StanceTarget found = new StanceTarget();
        found.Reach = point;
        int row = _map.GetRow(entity);
        if (row < 0 || !_transforms.Has(entity))
        {
            return found;
        }

        ReachPoint reach = _points[row];
        ref readonly Matrix4x4 world = ref _transforms.GetWorld(entity);
        Quaternion rotation = _transforms.GetWorldRotation(entity);
        Vector3 scale = _transforms.GetLocal(entity).Scale;
        Vector3 face = Vector3.Transform(reach.Face, rotation);
        face.Y = 0;
        found.Span = reach.Span * scale.Y;
        found.Face = face;
        found.TwoSided = reach.TwoSided;
        if (reach.HasStand)
        {
            found.HasStand = true;
            found.Stand = Vector3.Transform(reach.Stand, world);
        }

        if (reach.HasSweep)
        {
            found.HasSweep = true;
            found.Pivot = Vector3.Transform(reach.Pivot, world);
            found.Radius = reach.Radius * MathF.Max(scale.X, scale.Z);
            found.SweepsFront = reach.SweepsFront;
        }

        return found;
    }

    private void Add(Entity entity, in ReachPoint point, ReachPlace[] places, bool owned)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            row = _map.Add(entity);
            if (_points.Length < _map.Capacity)
            {
                Array.Resize(ref _points, _map.Capacity);
                Array.Resize(ref _places, _map.Capacity);
                Array.Resize(ref _owned, _map.Capacity);
            }
        }

        _points[row] = point;
        _places[row] = places;
        _owned[row] = owned;
    }
}
