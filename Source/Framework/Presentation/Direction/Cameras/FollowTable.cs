using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Presentation.Direction.Cameras;

/// <summary>
/// Entities following others, a camera most often: each frame a follower's place is its target's with an offset, reached with lag
/// and never further behind than its bound, and it turns toward its target or with it, smoothed. It is put on its place at once the
/// first time, and after <see cref="Snap"/>. A follower whose target has no place stays where it is. Holding fast to a parent is
/// the transforms' own (a parent), not this. Pattern: data-oriented table.
/// </summary>
public sealed class FollowTable
{
    private readonly EntityMap _map = new EntityMap(4);
    private readonly TransformManager _transforms;
    private FollowDescription[] _descriptions;
    private Vector3[] _positions;
    private Quaternion[] _rotations;
    private bool[] _placed;

    public FollowTable(TransformManager transforms)
    {
        _transforms = transforms;
        int capacity = _map.Capacity;
        _descriptions = new FollowDescription[capacity];
        _positions = new Vector3[capacity];
        _rotations = new Quaternion[capacity];
        _placed = new bool[capacity];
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

    /// <summary>Makes the entity a follower, or makes it again; it needs a place, which it moves.</summary>
    public void Add(Entity entity, in FollowDescription description)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            row = _map.Add(entity);
            if (row == _descriptions.Length)
            {
                Grow();
            }
        }

        _descriptions[row] = description;
        _placed[row] = false;
    }

    public bool Has(Entity entity)
    {
        return _map.Has(entity);
    }

    public void Remove(Entity entity)
    {
        int row;
        int moved;
        if (_map.Remove(entity, out row, out moved))
        {
            _descriptions[row] = _descriptions[moved];
            _positions[row] = _positions[moved];
            _rotations[row] = _rotations[moved];
            _placed[row] = _placed[moved];
        }
    }

    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
        }
    }

    public ref readonly FollowDescription GetDescription(Entity entity)
    {
        int row = GetRowOf(entity);
        return ref _descriptions[row];
    }

    public Entity GetTarget(Entity entity)
    {
        int row = GetRowOf(entity);
        return _descriptions[row].Target;
    }

    /// <summary>Follows another target from the next frame, catching up with its lag.</summary>
    public void SetTarget(Entity entity, Entity target)
    {
        int row = GetRowOf(entity);
        _descriptions[row].Target = target;
    }

    /// <summary>Follows from another offset; one that is not a number changes nothing.</summary>
    public void SetOffset(Entity entity, Vector3 offset)
    {
        int row = GetRowOf(entity);
        if (Finite.Is(offset))
        {
            _descriptions[row].Offset = offset;
        }
    }

    /// <summary>Puts the follower on its place at the next frame, as after a travel or a cut.</summary>
    public void Snap(Entity entity)
    {
        int row = GetRowOf(entity);
        _placed[row] = false;
    }

    /// <summary>Once a frame while the game runs, by its seconds: every follower toward its place and its look.</summary>
    internal void Update(float seconds)
    {
        ReadOnlySpan<Entity> entities = _map.Entities;
        for (int row = 0; row < entities.Length; row++)
        {
            ref readonly FollowDescription description = ref _descriptions[row];
            Entity target = description.Target;
            if (target.IsNone || !_transforms.Has(target))
            {
                continue;
            }

            Vector3 targetPosition = _transforms.GetWorldPosition(target);
            Quaternion targetRotation = _transforms.GetWorldRotation(target);
            Vector3 offset = description.Offset;
            if (description.InTargetSpace)
            {
                offset = Vector3.Transform(offset, targetRotation);
            }

            Vector3 goal = targetPosition + offset;
            Vector3 position = goal;
            bool placed = _placed[row];
            if (placed)
            {
                position = Damping.Toward(_positions[row], goal, seconds, description.Settle);
                if (description.MaxLag > 0)
                {
                    Vector3 lag = position - goal;
                    float behind = lag.Length();
                    if (behind > description.MaxLag)
                    {
                        position = goal + (lag * (description.MaxLag / behind));
                    }
                }
            }

            Quaternion rotation = _transforms.GetWorldRotation(entities[row]);
            if (description.Look != FollowLookType.None)
            {
                Quaternion wanted = targetRotation;
                if (description.Look == FollowLookType.AtTarget)
                {
                    Vector3 point = targetPosition + description.LookOffset;
                    Vector3 way = point - position;
                    wanted = Aim.Toward(way, rotation);
                }

                if (placed)
                {
                    rotation = Damping.Toward(_rotations[row], wanted, seconds, description.TurnSettle);
                }
                else
                {
                    rotation = wanted;
                }
            }

            _positions[row] = position;
            _rotations[row] = rotation;
            _placed[row] = true;
            _transforms.SetWorld(entities[row], position, rotation);
        }
    }

    private int GetRowOf(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            throw new InvalidOperationException("The entity follows nothing.");
        }

        return row;
    }

    private void Grow()
    {
        int size = _descriptions.Length * 2;
        Array.Resize(ref _descriptions, size);
        Array.Resize(ref _positions, size);
        Array.Resize(ref _rotations, size);
        Array.Resize(ref _placed, size);
    }
}
