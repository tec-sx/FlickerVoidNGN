using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Triggers;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Navigation.Perception;

/// <summary>
/// What is near a point, by kind, without asking physics: tracked entities in square cells over the ground, found by the cells a
/// circle covers. The cells are hashed into a fixed number of buckets, each a chain of entries, so the grid has no edge and no
/// cell is made or freed; an entry moves to another chain only when its entity crossed into another cell. Places are read from the
/// transforms once an update. Not safe to ask from more than one thread. Pattern: Spatial hash (a uniform grid).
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
    private GridEntry[] _entries = new GridEntry[64];
    private int[] _rows = new int[64];
    private Entity[] _found = new Entity[64];

    public ProximityGrid(TransformManager transforms, TagRegistry tags, float cellSize)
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
            _entries[row].Kind = kind;
            return;
        }

        row = _map.Add(entity);
        if (row == _entries.Length)
        {
            Grow();
        }

        Vector3 position = _transforms.GetWorldPosition(entity);
        ref GridEntry entry = ref _entries[row];
        entry.Kind = kind;
        entry.Position = position;
        entry.CellX = CellOf(position.X);
        entry.CellZ = CellOf(position.Z);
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
            _entries[row] = _entries[moved];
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

        return _entries[row].Kind;
    }

    /// <summary>
    /// The tracked entities within the radius of the point across the ground (heights apart), of the kind or under it as a branch,
    /// or of any kind for <see cref="Tag.None"/>; as many as <paramref name="found"/> holds, in no order.
    /// </summary>
    public int FindNear(Vector3 point, float radius, Tag kind, Span<Entity> found)
    {
        ReadOnlySpan<int> rows = FindRows(point, radius, kind, found.Length);
        ReadOnlySpan<Entity> entities = _map.Entities;
        for (int i = 0; i < rows.Length; i++)
        {
            found[i] = entities[rows[i]];
        }

        return rows.Length;
    }

    /// <summary>The nearest tracked entity within the radius of the point across the ground, of the kind as in <see cref="FindNear"/>; none when there is none.</summary>
    public Entity FindNearest(Vector3 point, float radius, Tag kind)
    {
        ReadOnlySpan<int> rows = FindRows(point, radius, kind, int.MaxValue);
        int nearest = Empty;
        float best = float.PositiveInfinity;
        for (int i = 0; i < rows.Length; i++)
        {
            float distance = DistanceSquaredAcross(_entries[rows[i]].Position, point);
            if (distance < best)
            {
                best = distance;
                nearest = rows[i];
            }
        }

        if (nearest == Empty)
        {
            return Entity.None;
        }

        return _map.GetEntity(nearest);
    }

    /// <summary>All of <see cref="FindNear"/>'s, in a list the next search writes over.</summary>
    internal ReadOnlySpan<Entity> FindAllNear(Vector3 point, float radius, Tag kind)
    {
        ReadOnlySpan<int> rows = FindRows(point, radius, kind, int.MaxValue);
        if (_found.Length < rows.Length)
        {
            _found = new Entity[_rows.Length];
        }

        ReadOnlySpan<Entity> entities = _map.Entities;
        for (int i = 0; i < rows.Length; i++)
        {
            _found[i] = entities[rows[i]];
        }

        return new ReadOnlySpan<Entity>(_found, 0, rows.Length);
    }

    // The rows within the circle: by the cells it covers, or by going through them all once it covers more cells than there are buckets.
    private ReadOnlySpan<int> FindRows(Vector3 point, float radius, Tag kind, int most)
    {
        int count = 0;
        float reach = radius * radius;
        if (_rows.Length < _map.Count)
        {
            _rows = new int[_entries.Length];
        }

        int firstX = CellOf(point.X - radius);
        int lastX = CellOf(point.X + radius);
        int firstZ = CellOf(point.Z - radius);
        int lastZ = CellOf(point.Z + radius);
        GridEntry[] entries = _entries;
        int[] rows = _rows;
        if (GridCell.Count(firstX, lastX, firstZ, lastZ) > _heads.Length)
        {
            for (int row = 0; row < _map.Count && count < most; row++)
            {
                if (DistanceSquaredAcross(entries[row].Position, point) <= reach && Matches(entries[row].Kind, kind))
                {
                    rows[count] = row;
                    count++;
                }
            }

            return new ReadOnlySpan<int>(rows, 0, count);
        }

        for (int z = firstZ; z <= lastZ; z++)
        {
            for (int x = firstX; x <= lastX; x++)
            {
                int index = _heads[BucketOf(x, z)];
                while (index != Empty && count < most)
                {
                    ref GridEntry entry = ref entries[index];
                    if (entry.CellX == x && entry.CellZ == z && DistanceSquaredAcross(entry.Position, point) <= reach && Matches(entry.Kind, kind))
                    {
                        rows[count] = index;
                        count++;
                    }

                    index = entry.Next;
                }
            }
        }

        return new ReadOnlySpan<int>(rows, 0, count);
    }

    /// <summary>Where the entity was when the grid last read the transforms.</summary>
    public Vector3 GetPosition(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            throw new ArgumentException("The entity is not tracked.", nameof(entity));
        }

        return _entries[row].Position;
    }

    /// <summary>Reads every tracked entity's place and moves the ones that crossed into another cell; Navigation does it each frame for its own, whoever keeps another before asking it.</summary>
    public void Update()
    {
        ReadOnlySpan<Entity> entities = _map.Entities;
        GridEntry[] entries = _entries;
        for (int row = 0; row < entities.Length; row++)
        {
            Vector3 position = _transforms.GetWorldPosition(entities[row]);
            ref GridEntry entry = ref entries[row];
            entry.Position = position;
            int x = CellOf(position.X);
            int z = CellOf(position.Z);
            if (x == entry.CellX && z == entry.CellZ)
            {
                continue;
            }

            Unlink(row);
            entry.CellX = x;
            entry.CellZ = z;
            Link(row);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool Matches(Tag own, Tag kind)
    {
        if (kind.IsNone)
        {
            return true;
        }

        return own == kind || _tags.IsA(own, kind);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int CellOf(float coordinate)
    {
        return GridCell.Of(coordinate, _cellSize);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int BucketOf(int x, int z)
    {
        uint cell = ((uint)x << 16) | ((uint)z & 0xFFFF);
        return (int)((cell * 2654435769u) >> (32 - BucketBits));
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
        ref GridEntry entry = ref _entries[row];
        int bucket = BucketOf(entry.CellX, entry.CellZ);
        int head = _heads[bucket];
        entry.Next = head;
        entry.Previous = Empty;
        if (head != Empty)
        {
            _entries[head].Previous = row;
        }

        _heads[bucket] = row;
    }

    private void Unlink(int row)
    {
        ref GridEntry entry = ref _entries[row];
        int previous = entry.Previous;
        int next = entry.Next;
        if (previous != Empty)
        {
            _entries[previous].Next = next;
        }
        else
        {
            _heads[BucketOf(entry.CellX, entry.CellZ)] = next;
        }

        if (next != Empty)
        {
            _entries[next].Previous = previous;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Grow()
    {
        Array.Resize(ref _entries, _entries.Length * 2);
    }

    // One tracked entity, all a search reads of it on one cache line.
    private struct GridEntry
    {
        public Vector3 Position;
        public int CellX;
        public int CellZ;
        public int Next;
        public int Previous;
        public Tag Kind;
    }
}
