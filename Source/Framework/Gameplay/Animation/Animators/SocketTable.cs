using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Gameplay.Animation.Animators;

/// <summary>
/// Things hung on a character's joint, by entity: a sword in a hand, a hat on a head. Each frame the character is posed, the thing
/// is put where the joint is, moved by an offset in the joint's frame and turned after. The carrier is the entity named, else the
/// thing's parent. Pattern: data-oriented table.
/// </summary>
public sealed class SocketTable
{
    private readonly EntityMap _map = new EntityMap(16);
    private readonly TransformManager _transforms;
    private Entity[] _carriers;
    private string[] _joints;
    private Vector3[] _offsets;
    private Quaternion[] _turns;
    private CharacterSetup?[] _foundIn;
    private int[] _foundJoints;

    public SocketTable(TransformManager transforms)
    {
        _transforms = transforms;
        int capacity = _map.Capacity;
        _carriers = new Entity[capacity];
        _joints = new string[capacity];
        _offsets = new Vector3[capacity];
        _turns = new Quaternion[capacity];
        _foundIn = new CharacterSetup?[capacity];
        _foundJoints = new int[capacity];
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

    /// <summary>
    /// Hangs the entity on the joint of the carrier's character (<see cref="Entity.None"/> for its parent's), in place of any socket
    /// it had.
    /// </summary>
    public void Add(Entity entity, Entity carrier, string joint, Vector3 offset, Quaternion turn)
    {
        if (!_transforms.Has(entity))
        {
            throw new ArgumentException("A socket's entity has a transform.", nameof(entity));
        }

        int row = _map.GetRow(entity);
        if (row < 0)
        {
            row = _map.Add(entity);
            if (row == _carriers.Length)
            {
                Grow();
            }
        }

        _carriers[row] = carrier;
        _joints[row] = joint;
        _offsets[row] = offset;
        _turns[row] = turn;
        _foundIn[row] = null;
        _foundJoints[row] = -1;
    }

    public bool Remove(Entity entity)
    {
        int row;
        int moved;
        if (!_map.Remove(entity, out row, out moved))
        {
            return false;
        }

        if (row != moved)
        {
            _carriers[row] = _carriers[moved];
            _joints[row] = _joints[moved];
            _offsets[row] = _offsets[moved];
            _turns[row] = _turns[moved];
            _foundIn[row] = _foundIn[moved];
            _foundJoints[row] = _foundJoints[moved];
        }

        _joints[moved] = null!;
        _foundIn[moved] = null;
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

    /// <summary>The carrier as given; <see cref="Entity.None"/> hangs it on its parent.</summary>
    public Entity GetCarrier(Entity entity)
    {
        return _carriers[RowOf(entity)];
    }

    public string GetJoint(Entity entity)
    {
        return _joints[RowOf(entity)];
    }

    public Vector3 GetOffset(Entity entity)
    {
        return _offsets[RowOf(entity)];
    }

    public Quaternion GetTurn(Entity entity)
    {
        return _turns[RowOf(entity)];
    }

    /// <summary>The carrier of the row this frame: the one named, else the parent.</summary>
    internal Entity FindCarrierAt(int row, Entity entity)
    {
        Entity carrier = _carriers[row];
        if (carrier.IsNone)
        {
            carrier = _transforms.GetParent(entity);
        }

        return carrier;
    }

    /// <summary>The row's joint in the setup's skeleton, looked up again only when the carrier plays another setup; -1 for none.</summary>
    internal int FindJointAt(int row, CharacterSetup setup)
    {
        if (!ReferenceEquals(_foundIn[row], setup))
        {
            _foundIn[row] = setup;
            _foundJoints[row] = setup.Binding.Skeleton.Find(_joints[row]);
        }

        return _foundJoints[row];
    }

    internal Vector3 GetOffsetAt(int row)
    {
        return _offsets[row];
    }

    internal Quaternion GetTurnAt(int row)
    {
        return _turns[row];
    }

    private int RowOf(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            throw new ArgumentException("The entity hangs on no socket.", nameof(entity));
        }

        return row;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Grow()
    {
        int size = _carriers.Length * 2;
        Array.Resize(ref _carriers, size);
        Array.Resize(ref _joints, size);
        Array.Resize(ref _offsets, size);
        Array.Resize(ref _turns, size);
        Array.Resize(ref _foundIn, size);
        Array.Resize(ref _foundJoints, size);
    }
}
