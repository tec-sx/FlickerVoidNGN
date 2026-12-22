using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Physics;

/// <summary>
/// Areas that notice what enters and leaves them. An area carries a tag saying what it is for (a camera cue, a music area, an
/// indoor volume), and whoever cares about that tag reads <see cref="Entered"/> and <see cref="Left"/>. An area noticing only some
/// entities names a tag they carry. A body is in an area while its place is: after each step the bodies that moved are looked up
/// in a grid of the areas and tested against the few found, so what rests or sleeps inside stays inside at no cost. Areas are
/// boxes, spheres and upright capsules that stay where they were made; after a save is laid back, they tell what is in them again.
/// </summary>
public sealed class TriggerTable
{
    /// <summary>The grid's cells are this many metres across, on the ground plane.</summary>
    public const float CellSize = 8;

    private const int MostAtOnce = 16;

    private readonly PhysicsManager _physics;
    private readonly TransformManager _transforms;
    private readonly TagRegistry _tags;
    private readonly TagTable _entityTags;
    private readonly EntityMap _map = new EntityMap(64);
    private readonly int[] _firstInside;
    private readonly Dictionary<long, int> _cells = new Dictionary<long, int>();
    private ShapeHandle[] _shapes;
    private ShapeKindType[] _forms;
    private Tag[] _kinds;
    private Tag[] _activatedBy;
    private Vector3[] _centers;
    private Quaternion[] _inverseTurns;
    private bool[] _turned;
    private Vector3[] _sizes;
    private Vector3[] _reaches;
    private int[] _cellStarts = new int[64];
    private int[] _cellCounts = new int[64];
    private int[] _cellAreas = new int[64];
    private Inside[] _inside = new Inside[64];
    private int _insideUsed;
    private int _free = -1;
    private int _members;
    private long _number = 1;
    private TriggerEvent[] _entered = new TriggerEvent[32];
    private int _enteredCount;
    private TriggerEvent[] _left = new TriggerEvent[32];
    private int _leftCount;
    private TriggerEvent[] _goneLeft = new TriggerEvent[32];
    private int _goneLeftCount;
    private bool _gridDirty;
    private bool _checkAll;

    internal TriggerTable(PhysicsManager physics, TransformManager transforms, TagRegistry tags, TagTable entityTags)
    {
        _physics = physics;
        _transforms = transforms;
        _tags = tags;
        _entityTags = entityTags;
        _firstInside = new int[PhysicsManager.MaxBodies];
        Array.Fill(_firstInside, -1);
        int size = _map.Capacity;
        _shapes = new ShapeHandle[size];
        _forms = new ShapeKindType[size];
        _kinds = new Tag[size];
        _activatedBy = new Tag[size];
        _centers = new Vector3[size];
        _inverseTurns = new Quaternion[size];
        _turned = new bool[size];
        _sizes = new Vector3[size];
        _reaches = new Vector3[size];
    }

    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    /// <summary>Who came into an area in the last step, with the area's kind.</summary>
    public ReadOnlySpan<TriggerEvent> Entered
    {
        get
        {
            return new ReadOnlySpan<TriggerEvent>(_entered, 0, _enteredCount);
        }
    }

    /// <summary>Who went out of an area in the last step, the removed and destroyed among them.</summary>
    public ReadOnlySpan<TriggerEvent> Left
    {
        get
        {
            return new ReadOnlySpan<TriggerEvent>(_left, 0, _leftCount);
        }
    }

    /// <summary>
    /// Moves whenever who is inside the areas may have changed, and is never 0: what acts on who is inside keeps the number it last
    /// saw and looks again when it moved, as a frame's <see cref="Entered"/> and <see cref="Left"/> are gone in the next one.
    /// </summary>
    public long Changes
    {
        get
        {
            return _number;
        }
    }

    /// <summary>False from when an area came until the next step has looked at every body: who is in it is not known before.</summary>
    public bool IsKnown
    {
        get
        {
            return !_checkAll;
        }
    }

    /// <summary>How many slots <see cref="TryGetMember"/> has to be asked for to hear of everyone inside an area.</summary>
    public int MemberSlots
    {
        get
        {
            return _insideUsed;
        }
    }

    /// <summary>Who is inside which area, and the area's kind; false for a slot nobody holds.</summary>
    public bool TryGetMember(int slot, out TriggerEvent member)
    {
        ref readonly Inside inside = ref _inside[slot];
        member = new TriggerEvent(inside.Trigger, inside.Other, inside.Kind);
        return inside.Live;
    }

    /// <summary>
    /// An area of the shape (a box, a sphere or a capsule) at the entity's place in the world, of the kind, noticing bodies on the
    /// Moving and Character layers that carry <paramref name="activatedBy"/> (any of them when it is none). Bodies already in it
    /// enter it in the next step.
    /// </summary>
    public void Add(Entity entity, ShapeHandle shape, Tag kind, Tag activatedBy)
    {
        if (_map.Has(entity))
        {
            throw new InvalidOperationException("The entity already is an area.");
        }

        ShapeKindType form = _physics.Shapes.GetKind(shape);
        if (form != ShapeKindType.Box && form != ShapeKindType.Sphere && form != ShapeKindType.Capsule)
        {
            throw new ArgumentException("An area is a box, a sphere or a capsule.", nameof(shape));
        }

        Vector3 size = _physics.Shapes.GetSize(shape);
        Quaternion turn = _transforms.GetWorldRotation(entity);
        int row = _map.Add(entity);
        if (_shapes.Length < _map.Capacity)
        {
            Grow(_map.Capacity);
        }

        _shapes[row] = shape;
        _forms[row] = form;
        _kinds[row] = kind;
        _activatedBy[row] = activatedBy;
        _centers[row] = _transforms.GetWorldPosition(entity);
        _inverseTurns[row] = Quaternion.Conjugate(turn);
        _turned[row] = turn != Quaternion.Identity;
        _sizes[row] = LocalSize(form, size);
        _reaches[row] = Reach(form, _sizes[row], turn);
        _gridDirty = true;
        _checkAll = true;
    }

    /// <summary>Takes the area away; who was in it leaves it in the next step.</summary>
    public void Remove(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return;
        }

        LeaveArea(entity);
        _map.Remove(entity, out int gap, out int moved);
        if (gap != moved)
        {
            _shapes[gap] = _shapes[moved];
            _forms[gap] = _forms[moved];
            _kinds[gap] = _kinds[moved];
            _activatedBy[gap] = _activatedBy[moved];
            _centers[gap] = _centers[moved];
            _inverseTurns[gap] = _inverseTurns[moved];
            _turned[gap] = _turned[moved];
            _sizes[gap] = _sizes[moved];
            _reaches[gap] = _reaches[moved];
        }

        _gridDirty = true;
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

    public Tag GetKind(Entity trigger)
    {
        return _kinds[RowOf(trigger)];
    }

    public Tag GetActivatedBy(Entity trigger)
    {
        return _activatedBy[RowOf(trigger)];
    }

    public ShapeHandle GetShape(Entity trigger)
    {
        return _shapes[RowOf(trigger)];
    }

    public bool IsInside(Entity trigger, Entity other)
    {
        int index = _physics.IndexOf(other);
        if (index < 0)
        {
            return false;
        }

        for (int entry = _firstInside[index]; entry >= 0; entry = _inside[entry].Next)
        {
            if (_inside[entry].Trigger == trigger)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Who is in the area, as many as <paramref name="found"/> holds.</summary>
    public int GetInside(Entity trigger, Span<Entity> found)
    {
        int count = 0;
        for (int entry = 0; entry < _insideUsed && count < found.Length; entry++)
        {
            if (_inside[entry].Live && _inside[entry].Trigger == trigger)
            {
                found[count] = _inside[entry].Other;
                count++;
            }
        }

        return count;
    }

    /// <summary>An area of the kind, or under it, that the point is in; none when there is none.</summary>
    public Entity FindAt(Vector3 point, Tag kind)
    {
        BuildGrid();
        if (!_cells.TryGetValue(CellOf(point), out int cell))
        {
            return Entity.None;
        }

        int start = _cellStarts[cell];
        int end = start + _cellCounts[cell];
        for (int i = start; i < end; i++)
        {
            int row = _cellAreas[i];
            if (Contains(row, point) && _tags.IsA(_kinds[row], kind))
            {
                return _map.GetEntity(row);
            }
        }

        return Entity.None;
    }

    /// <summary>At the start of a step's frame: the last frame's lists emptied, and those who left with a removal told.</summary>
    internal void BeginFrame()
    {
        _enteredCount = 0;
        _leftCount = 0;
        for (int i = 0; i < _goneLeftCount; i++)
        {
            Add(ref _left, ref _leftCount, in _goneLeft[i]);
        }

        _goneLeftCount = 0;
    }

    /// <summary>No areas and nobody in one: the bodies that moved need not be looked at.</summary>
    internal bool IsEmpty
    {
        get
        {
            return _map.Count == 0 && _members == 0;
        }
    }

    internal void CheckedEveryBody()
    {
        _checkAll = false;
        _number++;
    }

    /// <summary>A body moved, or was looked at once: the areas its place is in now, against those it was in.</summary>
    internal void Check(int index, Entity other, Vector3 place)
    {
        if (_map.Count == 0 && _firstInside[index] < 0)
        {
            return;
        }

        BuildGrid();
        Span<int> now = stackalloc int[MostAtOnce];
        int count = 0;
        if (_cells.TryGetValue(CellOf(place), out int cell))
        {
            int start = _cellStarts[cell];
            int end = start + _cellCounts[cell];
            for (int i = start; i < end && count < MostAtOnce; i++)
            {
                int row = _cellAreas[i];
                if (Contains(row, place) && Notices(row, other))
                {
                    now[count] = row;
                    count++;
                }
            }
        }

        int previous = -1;
        int entry = _firstInside[index];
        while (entry >= 0)
        {
            int next = _inside[entry].Next;
            int row = _map.GetRow(_inside[entry].Trigger);
            int found = IndexOf(now, count, row);
            if (found >= 0)
            {
                count--;
                now[found] = now[count];
                previous = entry;
            }
            else
            {
                Add(ref _left, ref _leftCount, new TriggerEvent(_inside[entry].Trigger, other, _inside[entry].Kind));
                Unlink(index, previous, entry);
            }

            entry = next;
        }

        for (int i = 0; i < count; i++)
        {
            int row = now[i];
            Entity trigger = _map.GetEntity(row);
            Link(index, trigger, other, _kinds[row]);
            Add(ref _entered, ref _enteredCount, new TriggerEvent(trigger, other, _kinds[row]));
        }
    }

    /// <summary>A body goes: it leaves every area it was in, told in the next step.</summary>
    internal void LeaveAll(int index)
    {
        int entry = _firstInside[index];
        while (entry >= 0)
        {
            int next = _inside[entry].Next;
            Add(ref _goneLeft, ref _goneLeftCount, new TriggerEvent(_inside[entry].Trigger, _inside[entry].Other, _inside[entry].Kind));
            Free(entry);
            entry = next;
        }

        _firstInside[index] = -1;
    }

    private void LeaveArea(Entity trigger)
    {
        if (_members == 0)
        {
            return;
        }

        for (int entry = 0; entry < _insideUsed; entry++)
        {
            if (!_inside[entry].Live || _inside[entry].Trigger != trigger)
            {
                continue;
            }

            int index = _inside[entry].Index;
            Add(ref _goneLeft, ref _goneLeftCount, new TriggerEvent(trigger, _inside[entry].Other, _inside[entry].Kind));
            int previous = -1;
            for (int walk = _firstInside[index]; walk != entry; walk = _inside[walk].Next)
            {
                previous = walk;
            }

            Unlink(index, previous, entry);
        }
    }

    private bool Contains(int row, Vector3 point)
    {
        Vector3 local = point - _centers[row];
        if (_turned[row])
        {
            local = Vector3.Transform(local, _inverseTurns[row]);
        }

        Vector3 size = _sizes[row];
        switch (_forms[row])
        {
            case ShapeKindType.Box:
                return MathF.Abs(local.X) <= size.X && MathF.Abs(local.Y) <= size.Y && MathF.Abs(local.Z) <= size.Z;
            case ShapeKindType.Sphere:
                return local.LengthSquared() <= size.X * size.X;
            default:
                local.Y -= Math.Clamp(local.Y, -size.Y, size.Y);
                return local.LengthSquared() <= size.X * size.X;
        }
    }

    private bool Notices(int row, Entity other)
    {
        Tag activatedBy = _activatedBy[row];
        return activatedBy.IsNone || _entityTags.Has(other, activatedBy);
    }

    // A box keeps its half sizes, a sphere its radius in X, a capsule its radius in X and the half of its middle in Y.
    private static Vector3 LocalSize(ShapeKindType form, Vector3 size)
    {
        if (form == ShapeKindType.Capsule)
        {
            return new Vector3(size.X, MathF.Max(0, size.Y * 0.5f - size.X), 0);
        }

        return size;
    }

    // How far the area reaches from its centre along the world's axes.
    private static Vector3 Reach(ShapeKindType form, Vector3 size, Quaternion turn)
    {
        if (form == ShapeKindType.Sphere)
        {
            return new Vector3(size.X);
        }

        if (form == ShapeKindType.Capsule)
        {
            return new Vector3(size.X + size.Y);
        }

        Matrix4x4 rotation = Matrix4x4.CreateFromQuaternion(turn);
        float x = MathF.Abs(rotation.M11) * size.X + MathF.Abs(rotation.M21) * size.Y + MathF.Abs(rotation.M31) * size.Z;
        float y = MathF.Abs(rotation.M12) * size.X + MathF.Abs(rotation.M22) * size.Y + MathF.Abs(rotation.M32) * size.Z;
        float z = MathF.Abs(rotation.M13) * size.X + MathF.Abs(rotation.M23) * size.Y + MathF.Abs(rotation.M33) * size.Z;
        return new Vector3(x, y, z);
    }

    // The grid is made again only after areas came or went: each cell lists the areas that reach into it, laid out end to end.
    private void BuildGrid()
    {
        if (!_gridDirty)
        {
            return;
        }

        _gridDirty = false;
        _cells.Clear();
        int slots = 0;
        int total = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            for (int row = 0; row < _map.Count; row++)
            {
                Vector3 low = _centers[row] - _reaches[row];
                Vector3 high = _centers[row] + _reaches[row];
                int lowX = (int)MathF.Floor(low.X / CellSize);
                int lowZ = (int)MathF.Floor(low.Z / CellSize);
                int highX = (int)MathF.Floor(high.X / CellSize);
                int highZ = (int)MathF.Floor(high.Z / CellSize);
                for (int x = lowX; x <= highX; x++)
                {
                    for (int z = lowZ; z <= highZ; z++)
                    {
                        long key = CellKey(x, z);
                        if (pass == 0)
                        {
                            if (!_cells.TryGetValue(key, out int slot))
                            {
                                slot = slots;
                                slots++;
                                _cells[key] = slot;
                                if (slot == _cellCounts.Length)
                                {
                                    Array.Resize(ref _cellCounts, slot * 2);
                                    Array.Resize(ref _cellStarts, slot * 2);
                                }

                                _cellCounts[slot] = 0;
                            }

                            _cellCounts[slot]++;
                            total++;
                            continue;
                        }

                        int cell = _cells[key];
                        _cellAreas[_cellStarts[cell] + _cellCounts[cell]] = row;
                        _cellCounts[cell]++;
                    }
                }
            }

            if (pass == 0)
            {
                if (_cellAreas.Length < total)
                {
                    _cellAreas = new int[total];
                }

                int start = 0;
                for (int slot = 0; slot < slots; slot++)
                {
                    _cellStarts[slot] = start;
                    start += _cellCounts[slot];
                    _cellCounts[slot] = 0;
                }
            }
        }
    }

    private static long CellOf(Vector3 point)
    {
        int x = (int)MathF.Floor(point.X / CellSize);
        int z = (int)MathF.Floor(point.Z / CellSize);
        return CellKey(x, z);
    }

    private static long CellKey(int x, int z)
    {
        return ((long)x << 32) | (uint)z;
    }

    private static int IndexOf(Span<int> rows, int count, int row)
    {
        for (int i = 0; i < count; i++)
        {
            if (rows[i] == row)
            {
                return i;
            }
        }

        return -1;
    }

    private void Link(int index, Entity trigger, Entity other, Tag kind)
    {
        int entry = _free;
        if (entry >= 0)
        {
            _free = _inside[entry].Next;
        }
        else
        {
            if (_insideUsed == _inside.Length)
            {
                Array.Resize(ref _inside, _inside.Length * 2);
            }

            entry = _insideUsed;
            _insideUsed++;
        }

        Inside inside = new Inside();
        inside.Trigger = trigger;
        inside.Other = other;
        inside.Kind = kind;
        inside.Index = index;
        inside.Live = true;
        inside.Next = _firstInside[index];
        _inside[entry] = inside;
        _firstInside[index] = entry;
        _members++;
        _number++;
    }

    private void Unlink(int index, int previous, int entry)
    {
        int next = _inside[entry].Next;
        if (previous < 0)
        {
            _firstInside[index] = next;
        }
        else
        {
            _inside[previous].Next = next;
        }

        Free(entry);
    }

    private void Free(int entry)
    {
        _inside[entry].Live = false;
        _inside[entry].Next = _free;
        _free = entry;
        _members--;
        _number++;
    }

    private static void Add(ref TriggerEvent[] events, ref int count, in TriggerEvent happened)
    {
        if (count == events.Length)
        {
            Array.Resize(ref events, events.Length * 2);
        }

        events[count] = happened;
        count++;
    }

    private int RowOf(Entity trigger)
    {
        int row = _map.GetRow(trigger);
        if (row < 0)
        {
            throw new KeyNotFoundException("The entity is no area.");
        }

        return row;
    }

    private void Grow(int size)
    {
        Array.Resize(ref _shapes, size);
        Array.Resize(ref _forms, size);
        Array.Resize(ref _kinds, size);
        Array.Resize(ref _activatedBy, size);
        Array.Resize(ref _centers, size);
        Array.Resize(ref _inverseTurns, size);
        Array.Resize(ref _turned, size);
        Array.Resize(ref _sizes, size);
        Array.Resize(ref _reaches, size);
    }

    // One body in one area, in a list per body that starts at _firstInside[its index].
    private struct Inside
    {
        public Entity Trigger;
        public Entity Other;
        public Tag Kind;
        public int Index;
        public int Next;
        public bool Live;
    }
}
