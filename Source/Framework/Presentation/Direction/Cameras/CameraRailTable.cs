using System;
using System.Numerics;
using Straylight.Framework.Curves;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Presentation.Direction.Cameras;

/// <summary>
/// Riders of rails, a camera on a dolly track most often: each frame a rider goes toward the point of its rail nearest its target
/// (and as far ahead as asked) or to the distance set, eased, the short way round a closed rail, and looks at its target or along the
/// rail. A distance set is saved. Rails are the root's, laid on entities, so a rider follows its rail's entity. Pattern: data-oriented
/// table.
/// </summary>
public sealed class CameraRailTable
{
    private readonly EntityMap _map = new EntityMap(4);
    private readonly TransformManager _transforms;
    private readonly RailTable _rails;
    private CameraRailDescription[] _descriptions;
    private float[] _distances;
    private Quaternion[] _rotations;
    private bool[] _placed;
    private bool[] _changed;

    public CameraRailTable(TransformManager transforms, RailTable rails)
    {
        _transforms = transforms;
        _rails = rails;
        int capacity = _map.Capacity;
        _descriptions = new CameraRailDescription[capacity];
        _distances = new float[capacity];
        _rotations = new Quaternion[capacity];
        _placed = new bool[capacity];
        _changed = new bool[capacity];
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

    /// <summary>Puts the entity on a rail, or puts it on again; it needs a place, which the rail moves.</summary>
    public void Add(Entity entity, in CameraRailDescription description)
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
        _distances[row] = description.Distance;
        _placed[row] = false;
        _changed[row] = false;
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
            _distances[row] = _distances[moved];
            _rotations[row] = _rotations[moved];
            _placed[row] = _placed[moved];
            _changed[row] = _changed[moved];
        }
    }

    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
        }
    }

    public ref readonly CameraRailDescription GetDescription(Entity entity)
    {
        int row = GetRowOf(entity);
        return ref _descriptions[row];
    }

    public void SetTarget(Entity entity, Entity target)
    {
        int row = GetRowOf(entity);
        _descriptions[row].Target = target;
    }

    public void SetAhead(Entity entity, float ahead)
    {
        int row = GetRowOf(entity);
        _descriptions[row].Ahead = ahead;
    }

    /// <summary>The distance it is driven to; driving it by distance from now on.</summary>
    public void SetDistance(Entity entity, float distance)
    {
        int row = GetRowOf(entity);
        _descriptions[row].Distance = distance;
        _descriptions[row].Drive = CameraRailDriveType.Distance;
        _changed[row] = true;
    }

    /// <summary>The distance it is driven to by distance.</summary>
    public float GetDistance(Entity entity)
    {
        int row = GetRowOf(entity);
        return _descriptions[row].Distance;
    }

    /// <summary>Where along its rail it is this frame.</summary>
    public float GetShownDistance(Entity entity)
    {
        int row = GetRowOf(entity);
        return _distances[row];
    }

    /// <summary>Puts the rider where it is driven at the next frame, with no easing.</summary>
    public void Snap(Entity entity)
    {
        int row = GetRowOf(entity);
        _placed[row] = false;
    }

    internal bool WasChanged(Entity entity)
    {
        int row = GetRowOf(entity);
        return _changed[row];
    }

    /// <summary>Once a frame while the game runs, by its seconds: every rider along its rail and turned.</summary>
    internal void Update(float seconds)
    {
        ReadOnlySpan<Entity> entities = _map.Entities;
        for (int row = 0; row < entities.Length; row++)
        {
            ref readonly CameraRailDescription description = ref _descriptions[row];
            Rail? rail = _rails.Get(description.Rail);
            if (rail is null)
            {
                continue;
            }

            Entity target = description.Target;
            bool hasTarget = !target.IsNone && _transforms.Has(target);
            Vector3 targetPosition = Vector3.Zero;
            if (hasTarget)
            {
                targetPosition = _transforms.GetWorldPosition(target);
            }

            float goal = _distances[row];
            if (description.Drive == CameraRailDriveType.Distance)
            {
                goal = description.Distance;
            }
            else if (hasTarget)
            {
                float nearest = _rails.FindNearest(description.Rail, targetPosition);
                goal = nearest + description.Ahead;
            }

            goal = Fold(rail, goal);
            bool placed = _placed[row];
            float distance = goal;
            if (placed)
            {
                float from = _distances[row];
                float along = goal - from;
                if (rail.IsClosed && rail.Length > 0)
                {
                    float half = rail.Length * 0.5f;
                    if (along > half)
                    {
                        along -= rail.Length;
                    }
                    else if (along < -half)
                    {
                        along += rail.Length;
                    }
                }

                float share = Damping.Factor(seconds, description.Settle);
                distance = Fold(rail, from + (along * share));
            }

            Vector3 position = _rails.GetWorldPoint(description.Rail, distance);
            Quaternion rotation = _transforms.GetWorldRotation(entities[row]);
            if (description.Look != CameraRailLookType.None && (description.Look == CameraRailLookType.Along || hasTarget))
            {
                Vector3 way = _rails.GetWorldDirection(description.Rail, distance);
                if (description.Look == CameraRailLookType.Target)
                {
                    Vector3 point = targetPosition + description.LookOffset;
                    way = point - position;
                }

                Quaternion wanted = Aim.Toward(way, rotation);
                rotation = wanted;
                if (placed)
                {
                    rotation = Damping.Toward(_rotations[row], wanted, seconds, description.TurnSettle);
                }
            }

            _distances[row] = distance;
            _rotations[row] = rotation;
            _placed[row] = true;
            _transforms.SetWorld(entities[row], position, rotation);
        }
    }

    // Along an open rail a distance stays between its ends; round a closed one it goes on round.
    private static float Fold(Rail rail, float distance)
    {
        float length = rail.Length;
        if (length <= 0)
        {
            return 0;
        }

        if (rail.IsClosed)
        {
            float folded = distance - (length * MathF.Floor(distance / length));
            return folded;
        }

        return Math.Clamp(distance, 0, length);
    }

    private int GetRowOf(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            throw new InvalidOperationException("The entity rides no rail.");
        }

        return row;
    }

    private void Grow()
    {
        int size = _descriptions.Length * 2;
        Array.Resize(ref _descriptions, size);
        Array.Resize(ref _distances, size);
        Array.Resize(ref _rotations, size);
        Array.Resize(ref _placed, size);
        Array.Resize(ref _changed, size);
    }
}
