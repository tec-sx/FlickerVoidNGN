using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Straylight.Framework.Entities;

/// <summary>
/// Where every entity is: its local place, its parent, first and last child and siblings, and its world matrix, one array per field
/// by row (Bitsquid's transform component, Niklas Gray, 2014). Setting a place makes the world matrices of that entity and of
/// everything under it at once, so a world place read is always current. <see cref="UpdateWorld"/> runs once a frame and hands on
/// the list of what moved since the last one.
/// </summary>
public sealed class TransformManager
{
    private const int None = -1;

    private readonly EntityMap _map;
    private Vector3[] _position;
    private Quaternion[] _rotation;
    private Vector3[] _scale;
    private Matrix4x4[] _world;
    private Quaternion[] _worldRotation;
    private int[] _parent;
    private int[] _firstChild;
    private int[] _lastChild;
    private int[] _nextSibling;
    private int[] _previousSibling;
    private int[] _movedStamp;
    private bool[] _changed;
    private bool[] _dying;
    private CarrierReason[] _carries;
    private int _stamp = 1;
    private Entity[] _moving;
    private int _movingCount;
    private Entity[] _movedList;
    private int _movedCount;

    public TransformManager()
        : this(1024)
    {
    }

    public TransformManager(int capacity)
    {
        _map = new EntityMap(capacity);
        int size = _map.Capacity;
        _position = new Vector3[size];
        _rotation = new Quaternion[size];
        _scale = new Vector3[size];
        _world = new Matrix4x4[size];
        _worldRotation = new Quaternion[size];
        _parent = new int[size];
        _firstChild = new int[size];
        _lastChild = new int[size];
        _nextSibling = new int[size];
        _previousSibling = new int[size];
        _movedStamp = new int[size];
        _changed = new bool[size];
        _dying = new bool[size];
        _carries = new CarrierReason[size];
        _moving = new Entity[size];
        _movedList = new Entity[size];
    }

    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    /// <summary>Whose world matrix changed between the last two calls of <see cref="UpdateWorld"/>, each once; it may hold entities since removed.</summary>
    public ReadOnlySpan<Entity> Moved
    {
        get
        {
            return new ReadOnlySpan<Entity>(_movedList, 0, _movedCount);
        }
    }

    /// <summary>Whose world matrix changed since the last call of <see cref="UpdateWorld"/>, each once: what moved after it, for what draws the frame.</summary>
    public ReadOnlySpan<Entity> Moving
    {
        get
        {
            return new ReadOnlySpan<Entity>(_moving, 0, _movingCount);
        }
    }

    /// <summary>The world matrices by row, for readers that walk many.</summary>
    public ReadOnlySpan<Matrix4x4> Worlds
    {
        get
        {
            return new ReadOnlySpan<Matrix4x4>(_world, 0, _map.Count);
        }
    }

    /// <summary>Places the entity under <paramref name="parent"/> (or at the root with <see cref="Entity.None"/>), as its last child.</summary>
    public void Add(Entity entity, in Transform local, Entity parent)
    {
        int parentRow = None;
        if (!parent.IsNone)
        {
            parentRow = RowOf(parent);
        }

        int row = _map.Add(entity);
        if (_position.Length < _map.Capacity)
        {
            Grow(_map.Capacity);
        }

        _position[row] = local.Position;
        _rotation[row] = local.Rotation;
        _scale[row] = local.Scale;
        _parent[row] = None;
        _firstChild[row] = None;
        _lastChild[row] = None;
        _nextSibling[row] = None;
        _previousSibling[row] = None;
        _movedStamp[row] = 0;
        _changed[row] = false;
        _dying[row] = false;
        _carries[row] = CarrierReason.None;
        if (parentRow != None)
        {
            Link(row, parentRow);
        }

        MakeWorld(row);
        MarkMoved(row);
    }

    /// <summary>Removes the entity's place; its children stay where they are in the world, as roots. An entity without a place is skipped.</summary>
    public void Remove(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return;
        }

        int child = _firstChild[row];
        while (child != None)
        {
            int next = _nextSibling[child];
            if (!_dying[child])
            {
                SetLocalFromWorld(child);
                _changed[child] = true;
            }

            _parent[child] = None;
            _nextSibling[child] = None;
            _previousSibling[child] = None;
            if (_carries[row] != CarrierReason.None && !_dying[child])
            {
                MakeWorlds(child);
            }

            child = next;
        }

        _firstChild[row] = None;
        _lastChild[row] = None;
        Unlink(row);
        int gap;
        int last;
        _map.Remove(entity, out gap, out last);
        if (gap != last)
        {
            MoveRow(last, gap);
        }
    }

    /// <summary>
    /// At the frame's end, the places of every entity destroyed in it. The destroyed are marked first, so a child destroyed with its
    /// parent is not first given a place of its own.
    /// </summary>
    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            int row = _map.GetRow(destroyed[i]);
            if (row >= 0)
            {
                _dying[row] = true;
            }
        }

        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
        }
    }

    public bool Has(Entity entity)
    {
        return _map.GetRow(entity) >= 0;
    }

    /// <summary>-1 when the entity has no place.</summary>
    public int GetRow(Entity entity)
    {
        return _map.GetRow(entity);
    }

    /// <summary>Hangs the child under <paramref name="parent"/>, as its last child, keeping its local place; <see cref="Entity.None"/> makes it a root.</summary>
    public void SetParent(Entity child, Entity parent)
    {
        int row = RowOf(child);
        int parentRow = None;
        if (!parent.IsNone)
        {
            parentRow = RowOf(parent);
            int above = parentRow;
            while (above != None)
            {
                if (above == row)
                {
                    throw new ArgumentException("An entity cannot hang under itself or under one of its children.", nameof(parent));
                }

                above = _parent[above];
            }
        }

        Unlink(row);
        if (parentRow != None)
        {
            Link(row, parentRow);
        }

        _changed[row] = true;
        MakeWorlds(row);
    }

    /// <summary>Whether its place or its parent was set since it was added; saves keep only the places that were.</summary>
    public bool WasChanged(Entity entity)
    {
        return _changed[RowOf(entity)];
    }

    public Entity GetParent(Entity entity)
    {
        return EntityAt(_parent[RowOf(entity)]);
    }

    public Entity GetFirstChild(Entity entity)
    {
        return EntityAt(_firstChild[RowOf(entity)]);
    }

    public Entity GetNextSibling(Entity entity)
    {
        return EntityAt(_nextSibling[RowOf(entity)]);
    }

    /// <summary>
    /// Says that the entity moves by itself, for the reason, or no longer does: one that does is a carrier, as a car is, and takes along
    /// what hangs under it. When that changes, it and all under it are listed as moved. An entity without a place is skipped.
    /// </summary>
    public void SetCarrier(Entity entity, CarrierReason reason, bool carries)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return;
        }

        CarrierReason before = _carries[row];
        CarrierReason after = before & ~reason;
        if (carries)
        {
            after = before | reason;
        }

        _carries[row] = after;
        if ((before == CarrierReason.None) != (after == CarrierReason.None))
        {
            MakeWorlds(row);
        }
    }

    /// <summary>What takes the entity along: the nearest at or above it that moves by itself, <see cref="Entity.None"/> for one that stands in the world.</summary>
    public Entity GetCarrier(Entity entity)
    {
        int row = RowOf(entity);
        while (row != None && _carries[row] == CarrierReason.None)
        {
            row = _parent[row];
        }

        return EntityAt(row);
    }

    public Transform GetLocal(Entity entity)
    {
        int row = RowOf(entity);
        Transform local = new Transform();
        local.Position = _position[row];
        local.Rotation = _rotation[row];
        local.Scale = _scale[row];
        return local;
    }

    public void SetLocal(Entity entity, in Transform local)
    {
        int row = RowOf(entity);
        _position[row] = local.Position;
        _rotation[row] = local.Rotation;
        _scale[row] = local.Scale;
        _changed[row] = true;
        MakeWorlds(row);
    }

    public Vector3 GetWorldPosition(Entity entity)
    {
        return _world[RowOf(entity)].Translation;
    }

    public Quaternion GetWorldRotation(Entity entity)
    {
        return _worldRotation[RowOf(entity)];
    }

    /// <summary>Where the entity stands and how it is turned, for one kept over frames that may be gone or have no place; false then.</summary>
    public bool TryGetWorld(Entity entity, out Vector3 position, out Quaternion rotation)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            position = Vector3.Zero;
            rotation = Quaternion.Identity;
            return false;
        }

        position = _world[row].Translation;
        rotation = _worldRotation[row];
        return true;
    }

    public ref readonly Matrix4x4 GetWorld(Entity entity)
    {
        return ref _world[RowOf(entity)];
    }

    /// <summary>Moves the entity to a place in the world, keeping its scale: its local place becomes what puts it there under its parent.</summary>
    public void SetWorld(Entity entity, Vector3 position, Quaternion rotation)
    {
        SetWorldOfRow(RowOf(entity), position, rotation);
    }

    /// <summary>A batch, as physics writes its bodies.</summary>
    public void SetWorld(ReadOnlySpan<Entity> entities, ReadOnlySpan<Vector3> positions, ReadOnlySpan<Quaternion> rotations)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            SetWorldOfRow(RowOf(entities[i]), positions[i], rotations[i]);
        }
    }

    /// <summary>Once a frame, after animation: what moved since the last call becomes the <see cref="Moved"/> list.</summary>
    public void UpdateWorld()
    {
        Entity[] published = _movedList;
        _movedList = _moving;
        _movedCount = _movingCount;
        _moving = published;
        _movingCount = 0;

        // A row is marked as moved by the stamp of the frame it moved in, so a new stamp unmarks every row at once.
        _stamp++;
        if (_stamp == int.MaxValue)
        {
            Array.Clear(_movedStamp);
            _stamp = 1;
        }
    }

    private void SetWorldOfRow(int row, Vector3 position, Quaternion rotation)
    {
        int parent = _parent[row];
        if (parent == None)
        {
            _position[row] = position;
            _rotation[row] = rotation;
        }
        else
        {
            Quaternion fromParent = Quaternion.Inverse(_worldRotation[parent]);
            Matrix4x4 toParent;
            if (Matrix4x4.Invert(_world[parent], out toParent))
            {
                _position[row] = Vector3.Transform(position, toParent);
            }
            else
            {
                // A parent flattened to nothing on an axis: no local place gives the wanted one, so its scale is left out.
                _position[row] = Vector3.Transform(position - _world[parent].Translation, fromParent);
            }

            _rotation[row] = Quaternion.Concatenate(rotation, fromParent);
        }

        _changed[row] = true;
        MakeWorlds(row);
    }

    // The world matrices of a row and of everything under it, parents before children, walking the child and sibling links.
    private void MakeWorlds(int top)
    {
        MakeWorld(top);
        MarkMoved(top);
        int row = _firstChild[top];
        while (row != None)
        {
            MakeWorld(row);
            MarkMoved(row);
            int next = _firstChild[row];
            if (next == None)
            {
                next = _nextSibling[row];
                int up = row;
                while (next == None)
                {
                    up = _parent[up];
                    if (up == top)
                    {
                        break;
                    }

                    next = _nextSibling[up];
                }
            }

            row = next;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void MarkMoved(int row)
    {
        if (_movedStamp[row] == _stamp)
        {
            return;
        }

        _movedStamp[row] = _stamp;
        if (_movingCount == _moving.Length)
        {
            Array.Resize(ref _moving, _moving.Length * 2);
        }

        _moving[_movingCount] = _map.GetEntity(row);
        _movingCount++;
    }

    // Every world matrix is affine, so a child's is three rows of the parent's turned by the child's scaled rotation, and its place.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void MakeWorld(int row)
    {
        Quaternion rotation = _rotation[row];
        Vector3 scale = _scale[row];
        Vector3 position = _position[row];
        Matrix4x4 turn = Matrix4x4.CreateFromQuaternion(rotation);
        Vector4 right = turn.X * scale.X;
        Vector4 up = turn.Y * scale.Y;
        Vector4 forward = turn.Z * scale.Z;
        ref Matrix4x4 world = ref _world[row];
        int parent = _parent[row];
        if (parent == None)
        {
            world.X = right;
            world.Y = up;
            world.Z = forward;
            world.W = new Vector4(position, 1);
            _worldRotation[row] = rotation;
            return;
        }

        ref Matrix4x4 above = ref _world[parent];
        Vector4 aboveRight = above.X;
        Vector4 aboveUp = above.Y;
        Vector4 aboveForward = above.Z;
        world.X = aboveRight * right.X + aboveUp * right.Y + aboveForward * right.Z;
        world.Y = aboveRight * up.X + aboveUp * up.Y + aboveForward * up.Z;
        world.Z = aboveRight * forward.X + aboveUp * forward.Y + aboveForward * forward.Z;
        world.W = aboveRight * position.X + aboveUp * position.Y + aboveForward * position.Z + above.W;
        _worldRotation[row] = Quaternion.Concatenate(rotation, _worldRotation[parent]);
    }

    private void SetLocalFromWorld(int row)
    {
        Matrix4x4 world = _world[row];
        Vector3 scale;
        Quaternion rotation;
        Vector3 position;
        if (Matrix4x4.Decompose(world, out scale, out rotation, out position))
        {
            _scale[row] = scale;
            _rotation[row] = rotation;
            _worldRotation[row] = rotation;
        }
        else
        {
            // Skewed: the turn it had in the world and the length of each axis are as near as a place comes.
            _scale[row] = new Vector3(world.X.Length(), world.Y.Length(), world.Z.Length());
            _rotation[row] = _worldRotation[row];
        }

        _position[row] = world.Translation;
    }

    private void Link(int row, int parent)
    {
        int last = _lastChild[parent];
        _parent[row] = parent;
        _previousSibling[row] = last;
        _nextSibling[row] = None;
        if (last == None)
        {
            _firstChild[parent] = row;
        }
        else
        {
            _nextSibling[last] = row;
        }

        _lastChild[parent] = row;
    }

    private void Unlink(int row)
    {
        int parent = _parent[row];
        if (parent == None)
        {
            return;
        }

        int previous = _previousSibling[row];
        int next = _nextSibling[row];
        if (previous == None)
        {
            _firstChild[parent] = next;
        }
        else
        {
            _nextSibling[previous] = next;
        }

        if (next == None)
        {
            _lastChild[parent] = previous;
        }
        else
        {
            _previousSibling[next] = previous;
        }

        _parent[row] = None;
        _previousSibling[row] = None;
        _nextSibling[row] = None;
    }

    // The map already moved the last row's entity into the gap; the fields follow and whatever pointed at the row is pointed at the gap.
    private void MoveRow(int from, int to)
    {
        _position[to] = _position[from];
        _rotation[to] = _rotation[from];
        _scale[to] = _scale[from];
        _world[to] = _world[from];
        _worldRotation[to] = _worldRotation[from];
        _movedStamp[to] = _movedStamp[from];
        _changed[to] = _changed[from];
        _dying[to] = _dying[from];
        _carries[to] = _carries[from];
        int parent = _parent[from];
        int previous = _previousSibling[from];
        int next = _nextSibling[from];
        int first = _firstChild[from];
        _parent[to] = parent;
        _previousSibling[to] = previous;
        _nextSibling[to] = next;
        _firstChild[to] = first;
        _lastChild[to] = _lastChild[from];
        if (parent != None)
        {
            if (_firstChild[parent] == from)
            {
                _firstChild[parent] = to;
            }

            if (_lastChild[parent] == from)
            {
                _lastChild[parent] = to;
            }
        }

        if (previous != None)
        {
            _nextSibling[previous] = to;
        }

        if (next != None)
        {
            _previousSibling[next] = to;
        }

        int child = first;
        while (child != None)
        {
            _parent[child] = to;
            child = _nextSibling[child];
        }
    }

    private Entity EntityAt(int row)
    {
        if (row == None)
        {
            return Entity.None;
        }

        return _map.GetEntity(row);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int RowOf(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            throw new KeyNotFoundException("The entity has no transform.");
        }

        return row;
    }

    private void Grow(int size)
    {
        Array.Resize(ref _position, size);
        Array.Resize(ref _rotation, size);
        Array.Resize(ref _scale, size);
        Array.Resize(ref _world, size);
        Array.Resize(ref _worldRotation, size);
        Array.Resize(ref _parent, size);
        Array.Resize(ref _firstChild, size);
        Array.Resize(ref _lastChild, size);
        Array.Resize(ref _nextSibling, size);
        Array.Resize(ref _previousSibling, size);
        Array.Resize(ref _movedStamp, size);
        Array.Resize(ref _changed, size);
        Array.Resize(ref _dying, size);
        Array.Resize(ref _carries, size);
    }
}
