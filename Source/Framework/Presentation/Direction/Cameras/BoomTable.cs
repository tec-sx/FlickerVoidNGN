using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Physics;

namespace Straylight.Framework.Presentation.Direction.Cameras;

/// <summary>
/// Booms (spring arms, as Unreal's): each arm starts at its entity's place, turned as its entity is, and holds the entity's camera at
/// its end, looking along it, the camera's own turn after; the entity itself never moves, so the editor and the transform tree place
/// the origin (a camera follows something by being its child). The turn code adds (a mouse, a stick, a sequence) is eased and its
/// pitch stays inside its limits. A ball of the boom's radius is cast from the origin along the arm each frame: the arm is pulled in
/// to where it meets a body at once, and eases back out once the way is clear. A turn or length set is saved. Pattern: data-oriented
/// table.
/// </summary>
public sealed class BoomTable
{
    private readonly EntityMap _map = new EntityMap(4);
    private readonly TransformManager _transforms;
    private readonly PhysicsManager _physics;
    private readonly CameraTable _cameras;
    private BoomDescription[] _descriptions;
    private float[] _shownYaws;
    private float[] _shownPitches;
    private float[] _shownLengths;
    private Vector3[] _pivots;
    private Vector3[] _positions;
    private Quaternion[] _rotations;
    private bool[] _placed;
    private bool[] _changed;
    private int _casts;

    public BoomTable(TransformManager transforms, PhysicsManager physics, CameraTable cameras)
    {
        _transforms = transforms;
        _physics = physics;
        _cameras = cameras;
        int capacity = _map.Capacity;
        _descriptions = new BoomDescription[capacity];
        _shownYaws = new float[capacity];
        _shownPitches = new float[capacity];
        _shownLengths = new float[capacity];
        _pivots = new Vector3[capacity];
        _positions = new Vector3[capacity];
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

    /// <summary>The balls cast along arms in the last frame.</summary>
    public int Casts
    {
        get
        {
            return _casts;
        }
    }

    /// <summary>Puts the entity on a boom, or puts it on again; its place is the arm's origin, and its camera, if any, hangs at the end.</summary>
    public void Add(Entity entity, in BoomDescription description)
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
        _descriptions[row].Pitch = Math.Clamp(description.Pitch, description.MinPitch, description.MaxPitch);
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
        _cameras.ClearArmPose(entity);
        if (_map.Remove(entity, out row, out moved))
        {
            _descriptions[row] = _descriptions[moved];
            _shownYaws[row] = _shownYaws[moved];
            _shownPitches[row] = _shownPitches[moved];
            _shownLengths[row] = _shownLengths[moved];
            _pivots[row] = _pivots[moved];
            _positions[row] = _positions[moved];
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

    public ref readonly BoomDescription GetDescription(Entity entity)
    {
        int row = GetRowOf(entity);
        return ref _descriptions[row];
    }

    /// <summary>Where the arm holds its end this frame, the camera's place.</summary>
    public Vector3 GetShownPosition(Entity entity)
    {
        int row = GetRowOf(entity);
        return _positions[row];
    }

    /// <summary>How the arm's end is turned this frame, the camera's own turn included.</summary>
    public Quaternion GetShownRotation(Entity entity)
    {
        int row = GetRowOf(entity);
        return _rotations[row];
    }

    /// <summary>Sets the camera's own turn at the arm's end.</summary>
    public void SetCameraRotation(Entity entity, Quaternion rotation)
    {
        int row = GetRowOf(entity);
        _descriptions[row].CameraRotation = Quaternion.Normalize(rotation);
    }

    /// <summary>The yaw the boom turns to, in degrees.</summary>
    public float GetYaw(Entity entity)
    {
        int row = GetRowOf(entity);
        return _descriptions[row].Yaw;
    }

    public float GetPitch(Entity entity)
    {
        int row = GetRowOf(entity);
        return _descriptions[row].Pitch;
    }

    /// <summary>The arm's length when nothing is in the way.</summary>
    public float GetLength(Entity entity)
    {
        int row = GetRowOf(entity);
        return _descriptions[row].Length;
    }

    /// <summary>The yaw shown this frame, on its way to <see cref="GetYaw"/>.</summary>
    public float GetShownYaw(Entity entity)
    {
        int row = GetRowOf(entity);
        return _shownYaws[row];
    }

    /// <summary>The arm's length this frame, pulled in by what is in the way.</summary>
    public float GetShownLength(Entity entity)
    {
        int row = GetRowOf(entity);
        return _shownLengths[row];
    }

    /// <summary>Turns the boom to the yaw and pitch in degrees, the pitch held inside its limits; eased by its turn settle; a turn that is not a number changes nothing.</summary>
    public void SetTurn(Entity entity, float yaw, float pitch)
    {
        int row = GetRowOf(entity);
        if (!Finite.Is(yaw) || !Finite.Is(pitch))
        {
            return;
        }

        ref BoomDescription description = ref _descriptions[row];
        description.Yaw = yaw;
        description.Pitch = Math.Clamp(pitch, description.MinPitch, description.MaxPitch);
        _changed[row] = true;
    }

    /// <summary>Turns the boom on by the degrees, as a mouse or a stick does.</summary>
    public void Turn(Entity entity, float yaw, float pitch)
    {
        int row = GetRowOf(entity);
        ref BoomDescription description = ref _descriptions[row];
        SetTurn(entity, description.Yaw + yaw, description.Pitch + pitch);
    }

    /// <summary>Gives the arm another length, at least 0; one that is not a number changes nothing.</summary>
    public void SetLength(Entity entity, float length)
    {
        int row = GetRowOf(entity);
        if (!Finite.Is(length))
        {
            return;
        }

        _descriptions[row].Length = MathF.Max(0, length);
        _changed[row] = true;
    }

    /// <summary>Puts the boom on its turn and length at the next frame, with no easing, as after a travel or a cut.</summary>
    public void Snap(Entity entity)
    {
        int row = GetRowOf(entity);
        _placed[row] = false;
    }

    /// <summary>Whether the turn or length was set since the boom was made, so a save keeps them.</summary>
    internal bool WasChanged(Entity entity)
    {
        int row = GetRowOf(entity);
        return _changed[row];
    }

    /// <summary>Once a frame while the game is edited: every boom on its turn and length at once, with no easing, its entity placed.</summary>
    internal void Place()
    {
        for (int row = 0; row < _placed.Length; row++)
        {
            _placed[row] = false;
        }

        Update(0);
    }

    /// <summary>Once a frame while the game runs, by its seconds: origins, turns and arms eased, balls cast, cameras placed.</summary>
    internal void Update(float seconds)
    {
        _casts = 0;
        ReadOnlySpan<Entity> entities = _map.Entities;
        for (int row = 0; row < entities.Length; row++)
        {
            Entity entity = entities[row];
            if (!_transforms.Has(entity))
            {
                continue;
            }

            ref readonly BoomDescription description = ref _descriptions[row];
            Vector3 goal = _transforms.GetWorldPosition(entity);
            Quaternion origin = _transforms.GetWorldRotation(entity);
            bool placed = _placed[row];
            Vector3 pivot = goal;
            float shownYaw = description.Yaw;
            float shownPitch = description.Pitch;
            if (placed)
            {
                pivot = Damping.Toward(_pivots[row], goal, seconds, description.Settle);
                shownYaw = Damping.TowardAngle(_shownYaws[row], description.Yaw, seconds, description.TurnSettle);
                shownPitch = Damping.Toward(_shownPitches[row], description.Pitch, seconds, description.TurnSettle);
            }

            Quaternion added = Aim.FromYawPitch(shownYaw, shownPitch);
            Quaternion arm = Quaternion.Normalize(origin * added);
            Vector3 along = Vector3.Transform(Vector3.UnitZ, arm);
            float free = description.Length;
            if (description.Layers.Bits != 0 && free > 0)
            {
                Ray ray = new Ray(pivot, along);
                RayHit hit;
                _casts++;
                if (_physics.SphereCast(in ray, description.Radius, free, description.Layers, out hit))
                {
                    free = MathF.Max(0, hit.Distance);
                }
            }

            float length = free;
            if (placed && free > _shownLengths[row])
            {
                length = Damping.Toward(_shownLengths[row], free, seconds, description.ReturnSettle);
            }

            _pivots[row] = pivot;
            _shownYaws[row] = shownYaw;
            _shownPitches[row] = shownPitch;
            _shownLengths[row] = length;
            _placed[row] = true;
            Vector3 position = pivot + (along * length);
            Quaternion rotation = Quaternion.Normalize(arm * description.CameraRotation);
            _positions[row] = position;
            _rotations[row] = rotation;
            _cameras.SetArmPose(entity, position, rotation);
        }
    }

    private int GetRowOf(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            throw new InvalidOperationException("The entity is on no boom.");
        }

        return row;
    }

    private void Grow()
    {
        int size = _descriptions.Length * 2;
        Array.Resize(ref _descriptions, size);
        Array.Resize(ref _shownYaws, size);
        Array.Resize(ref _shownPitches, size);
        Array.Resize(ref _shownLengths, size);
        Array.Resize(ref _pivots, size);
        Array.Resize(ref _positions, size);
        Array.Resize(ref _rotations, size);
        Array.Resize(ref _placed, size);
        Array.Resize(ref _changed, size);
    }
}
