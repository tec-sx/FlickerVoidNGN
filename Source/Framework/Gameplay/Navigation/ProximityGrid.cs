using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Navigation;

/// <summary>
/// What is near a point, by kind, without asking physics: tracked entities in square cells over the ground, found by the cells a
/// circle covers. The cells are hashed into a fixed number of buckets, each a chain of entries, so the grid has no edge and no
/// cell is made or freed; an entry moves to another chain only when its entity crossed into another cell. Places are read from the
/// transforms once an update. Pattern: Spatial hash (a uniform grid).
/// </summary>
public sealed class ProximityGrid
{
    public const float DefaultCellSize = 4;

    private const int BucketBits = 12;
    private const int BucketMask = (1 << BucketBits) - 1;
    private const int Empty = -1;

    private readonly TransformManager _transforms;
    private readonly TagRegistry _tags;
    private readonly float _cellSize;
    private readonly int[] _heads = new int[1 << BucketBits];
    private readonly EntityMap _map = new EntityMap(64);
    private Tag[] _kinds = new Tag[64];
    private Vector3[] _positions = new Vector3[64];
    private int[] _cellX = new int[64];
    private int[] _cellZ = new int[64];
    private int[] _next = new int[64];
    private int[] _previous = new int[64];

    internal ProximityGrid(TransformManager transforms, TagRegistry tags, float cellSize)
    {
        _transforms = transforms;
        _tags = tags;
        _cellSize = cellSize;
        Array.Fill(_heads, Empty);
    }

    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    /// <summary>Tracks the entity where its transform is, under the kind; tracking it again changes its kind.</summary>
    public void Track(Entity entity, Tag kind)
    {
        int row = _map.GetRow(entity);
        if (row >= 0)
        {
            _kinds[row] = kind;
            return;
        }

        row = _map.Add(entity);
        if (row == _kinds.Length)
        {
            Grow();
        }

        _kinds[row] = kind;
        Vector3 position = _transforms.GetWorldPosition(entity);
        _positions[row] = position;
        _cellX[row] = CellOf(position.X);
        _cellZ[row] = CellOf(position.Z);
        Link(row);
    }

    public bool Untrack(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return false;
        }

        Unlink(row);
        int moved;
        _map.Remove(entity, out row, out moved);
        if (row != moved)
        {
            Unlink(moved);
            _kinds[row] = _kinds[moved];
            _positions[row] = _positions[moved];
            _cellX[row] = _cellX[moved];
            _cellZ[row] = _cellZ[moved];
            Link(row);
        }

        return true;
    }

    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            Untrack(destroyed[i]);
        }
    }

    public bool IsTracked(Entity entity)
    {
        return _map.Has(entity);
    }

    public Tag GetKind(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return Tag.None;
        }

        return _kinds[row];
    }

    /// <summary>
    /// The tracked entities within the radius of the point across the ground (heights apart), of the kind or under it as a branch,
    /// or of any kind for <see cref="Tag.None"/>; as many as <paramref name="found"/> holds, in no order.
    /// </summary>
    public int FindNear(Vector3 point, float radius, Tag kind, Span<Entity> found)
    {
        int count = 0;
        float reach = radius * radius;
        int firstX = CellOf(point.X - radius);
        int lastX = CellOf(point.X + radius);
        int firstZ = CellOf(point.Z - radius);
        int lastZ = CellOf(point.Z + radius);
        ReadOnlySpan<Entity> entities = _map.Entities;
        for (int z = firstZ; z <= lastZ; z++)
        {
            for (int x = firstX; x <= lastX; x++)
            {
                int entry = _heads[BucketOf(x, z)];
                while (entry != Empty)
                {
                    if (_cellX[entry] == x && _cellZ[entry] == z && DistanceSquaredAcross(_positions[entry], point) <= reach && Matches(entry, kind))
                    {
                        if (count == found.Length)
                        {
                            return count;
                        }

                        found[count] = entities[entry];
                        count++;
                    }

                    entry = _next[entry];
                }
            }
        }

        return count;
    }

    /// <summary>The nearest tracked entity within the radius of the point across the ground, of the kind as in <see cref="FindNear"/>; none when there is none.</summary>
    public Entity FindNearest(Vector3 point, float radius, Tag kind)
    {
        Entity nearest = Entity.None;
        float best = radius * radius;
        int firstX = CellOf(point.X - radius);
        int lastX = CellOf(point.X + radius);
        int firstZ = CellOf(point.Z - radius);
        int lastZ = CellOf(point.Z + radius);
        ReadOnlySpan<Entity> entities = _map.Entities;
        for (int z = firstZ; z <= lastZ; z++)
        {
            for (int x = firstX; x <= lastX; x++)
            {
                int entry = _heads[BucketOf(x, z)];
                while (entry != Empty)
                {
                    if (_cellX[entry] == x && _cellZ[entry] == z)
                    {
                        float distance = DistanceSquaredAcross(_positions[entry], point);
                        if (distance <= best && Matches(entry, kind))
                        {
                            best = distance;
                            nearest = entities[entry];
                        }
                    }

                    entry = _next[entry];
                }
            }
        }

        return nearest;
    }

    /// <summary>Where the entity was when the grid last read the transforms.</summary>
    public Vector3 GetPosition(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            throw new ArgumentException("The entity is not tracked.", nameof(entity));
        }

        return _positions[row];
    }

    /// <summary>Reads every tracked entity's place and moves the ones that crossed into another cell.</summary>
    internal void Update()
    {
        ReadOnlySpan<Entity> entities = _map.Entities;
        for (int row = 0; row < entities.Length; row++)
        {
            Vector3 position = _transforms.GetWorldPosition(entities[row]);
            _positions[row] = position;
            int x = CellOf(position.X);
            int z = CellOf(position.Z);
            if (x == _cellX[row] && z == _cellZ[row])
            {
                continue;
            }

            Unlink(row);
            _cellX[row] = x;
            _cellZ[row] = z;
            Link(row);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool Matches(int entry, Tag kind)
    {
        if (kind.IsNone)
        {
            return true;
        }

        Tag own = _kinds[entry];
        return own == kind || _tags.IsA(own, kind);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int CellOf(float coordinate)
    {
        return (int)MathF.Floor(coordinate / _cellSize);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int BucketOf(int x, int z)
    {
        uint hash = (uint)x * 73856093u ^ (uint)z * 19349663u;
        return (int)(hash & BucketMask);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float DistanceSquaredAcross(Vector3 a, Vector3 b)
    {
        float x = a.X - b.X;
        float z = a.Z - b.Z;
        return x * x + z * z;
    }

    private void Link(int row)
    {
        int bucket = BucketOf(_cellX[row], _cellZ[row]);
        int head = _heads[bucket];
        _next[row] = head;
        _previous[row] = Empty;
        if (head != Empty)
        {
            _previous[head] = row;
        }

        _heads[bucket] = row;
    }

    private void Unlink(int row)
    {
        int previous = _previous[row];
        int next = _next[row];
        if (previous != Empty)
        {
            _next[previous] = next;
        }
        else
        {
            _heads[BucketOf(_cellX[row], _cellZ[row])] = next;
        }

        if (next != Empty)
        {
            _previous[next] = previous;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Grow()
    {
        int size = _kinds.Length * 2;
        Array.Resize(ref _kinds, size);
        Array.Resize(ref _positions, size);
        Array.Resize(ref _cellX, size);
        Array.Resize(ref _cellZ, size);
        Array.Resize(ref _next, size);
        Array.Resize(ref _previous, size);
    }
}
