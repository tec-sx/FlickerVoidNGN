using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Ground;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Bodies;

namespace Straylight.Framework.Navigation.Movers;

/// <summary>
/// Everything that walks. Being told where to go is a plain call that takes effect at the next update; having arrived, faced or
/// been blocked is a row in a list until the update after. A mover keeps its own place and moves it a step along its path each
/// update, through its kinematic body when it has one (so it pushes what it walks into and areas notice it), else by setting its
/// transform; a place set from outside (a teleport, a load, a parent that moved) is followed. A path is found again when the ground
/// under it is built again. A path over a link is walked to the link's start; its owner moves the mover off the ground from there and
/// puts it down where it walks on. Pattern: Data-oriented table.
/// </summary>
public sealed class MoverTable
{
    private const float FollowDistance = 0.01f;
    private const float ReplanDistance = 0.5f;
    private const float Arrival = 0.001f;
    private const float LiftSpeed = 1.5f;

    private readonly TransformManager _transforms;
    private readonly PhysicsManager _physics;
    private readonly PathFinder _paths;
    private readonly NavigationOptions _options;
    private readonly EntityMap _map = new EntityMap(64);
    private MoverDescription[] _descriptions = new MoverDescription[64];
    private MoverStateType[] _states = new MoverStateType[64];
    private bool[] _running = new bool[64];
    private bool[] _planned = new bool[64];
    private Vector3[] _destinations = new Vector3[64];
    private float[] _nears = new float[64];
    private Vector3[] _facePoints = new Vector3[64];
    private Vector2[] _steers = new Vector2[64];
    private Vector3[] _positions = new Vector3[64];
    private Vector3[] _written = new Vector3[64];
    private Vector3[] _before = new Vector3[64];
    private int[] _writeSteps = new int[64];
    private float[] _yaws = new float[64];
    private Vector3[] _velocities = new Vector3[64];
    private Vector3[][] _pathPoints = new Vector3[64][];
    private int[] _pathCounts = new int[64];
    private int[] _pathNext = new int[64];
    private float[] _remaining = new float[64];
    private PathArea[] _areas = new PathArea[64];
    private int[] _polygons = new int[64];
    private int[] _polygonStamps = new int[64];
    private float[] _speedScales = new float[64];
    private float[] _burdens = new float[64];
    private float[] _lifts = new float[64];
    private float[] _liftsWanted = new float[64];
    private float[] _rootSteps = new float[64];
    private float[] _rootTurns = new float[64];
    private int[] _crossings = new int[64];
    private Vector3[] _offPoints = new Vector3[64];
    private MoverStateType[] _orders = new MoverStateType[64];
    private bool[] _reached = new bool[64];
    private MoverEvent[] _arrived = new MoverEvent[16];
    private int _arrivedCount;
    private MoverEvent[] _faced = new MoverEvent[16];
    private int _facedCount;
    private MoverEvent[] _blocked = new MoverEvent[16];
    private int _blockedCount;
    private MoverEvent[] _linked = new MoverEvent[4];
    private int _linkedCount;
    private MoverEvent[] _pendingBlocked = new MoverEvent[4];
    private int _pendingBlockedCount;
    private Entity[] _writeEntities = new Entity[64];
    private Vector3[] _writePositions = new Vector3[64];
    private Quaternion[] _writeRotations = new Quaternion[64];
    private int _moving;
    private int _ways;
    private int _waiting;
    private int _first;

    internal MoverTable(TransformManager transforms, PhysicsManager physics, PathFinder paths, NavigationOptions options)
    {
        _transforms = transforms;
        _physics = physics;
        _paths = paths;
        _options = options;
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

    /// <summary>The movers that walked, were steered or turned in the last update.</summary>
    public int Moving
    {
        get
        {
            return _moving;
        }
    }

    /// <summary>The movers that stand and wait for their way, as one update finds only so many (<see cref="NavigationOptions.WaysPerFrame"/>).</summary>
    public int Waiting
    {
        get
        {
            return _waiting;
        }
    }

    /// <summary>The movers that came to the end of their way in the last update, where they stand.</summary>
    public ReadOnlySpan<MoverEvent> Arrived
    {
        get
        {
            return new ReadOnlySpan<MoverEvent>(_arrived, 0, _arrivedCount);
        }
    }

    /// <summary>The movers that finished turning to a point in the last update.</summary>
    public ReadOnlySpan<MoverEvent> Faced
    {
        get
        {
            return new ReadOnlySpan<MoverEvent>(_faced, 0, _facedCount);
        }
    }

    /// <summary>The movers that found no way in the last update, with the point they were going to.</summary>
    public ReadOnlySpan<MoverEvent> Blocked
    {
        get
        {
            return new ReadOnlySpan<MoverEvent>(_blocked, 0, _blockedCount);
        }
    }

    /// <summary>The movers whose way came to a link's start in the last update, where they stand and wait.</summary>
    public ReadOnlySpan<MoverEvent> Linked
    {
        get
        {
            return new ReadOnlySpan<MoverEvent>(_linked, 0, _linkedCount);
        }
    }

    /// <summary>A mover standing where its transform is, facing as it faces, its speeds more than 0. A body it has is kinematic.</summary>
    public void Add(Entity entity, in MoverDescription description)
    {
        if (!_transforms.Has(entity))
        {
            throw new ArgumentException("A mover has a transform.", nameof(entity));
        }

        if (_physics.HasBody(entity) && _physics.GetKind(entity) != BodyKindType.Kinematic)
        {
            throw new ArgumentException("A mover's body is kinematic.", nameof(entity));
        }

        if (!(description.Speed > 0) || !(description.RunSpeed > 0) || !(description.TurnSpeed >= 0) || !Finite.Is(description.Speed + description.RunSpeed + description.TurnSpeed + description.GroundOffset))
        {
            throw new ArgumentException("A mover walks and runs at more than 0 metres a second and turns at 0 (at once) or more.", nameof(description));
        }

        int row = _map.Add(entity);
        if (row == _descriptions.Length)
        {
            Grow();
        }

        _descriptions[row] = description;
        _states[row] = MoverStateType.Idle;
        _running[row] = false;
        _planned[row] = false;
        _nears[row] = 0;
        _steers[row] = Vector2.Zero;
        _velocities[row] = Vector3.Zero;
        if (_pathPoints[row] is null)
        {
            _pathPoints[row] = Array.Empty<Vector3>();
        }

        _pathCounts[row] = 0;
        _polygons[row] = PathFinder.None;
        _speedScales[row] = 1;
        _burdens[row] = 1;
        _rootSteps[row] = 0;
        _rootTurns[row] = 0;
        _crossings[row] = PathFinder.None;
        _transforms.SetCarrier(entity, CarrierReason.Mover, true);
        TakePlace(row);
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
            // The row left keeps the array of the one that went, for the next mover to write its way into.
            Vector3[] spare = _pathPoints[row];
            MoveRow(moved, row);
            _pathPoints[moved] = spare;
        }

        _transforms.SetCarrier(entity, CarrierReason.Mover, false);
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

    public MoverDescription GetDescription(Entity entity)
    {
        return _descriptions[RowOf(entity)];
    }

    /// <summary>The kinds of ground it never enters from now on, bit k for kind k; its way is found again.</summary>
    public void SetRefusedKinds(Entity entity, uint kinds)
    {
        int row = RowOf(entity);
        if (_descriptions[row].RefusedKinds == kinds)
        {
            return;
        }

        _descriptions[row].RefusedKinds = kinds;
        _planned[row] = _states[row] == MoverStateType.Walking;
    }

    /// <summary>
    /// What the mover moves through: its speeds are scaled (0.05 to 1), and its place is lifted over the ground (0 to 100 m), at 1.5 m
    /// a second so that it never jumps.
    /// </summary>
    public void SetMedium(Entity entity, float speedScale, float lift)
    {
        int row = RowOf(entity);
        if (!Finite.Is(speedScale) || !Finite.Is(lift))
        {
            return;
        }

        _speedScales[row] = Math.Clamp(speedScale, 0.05f, 1);
        _liftsWanted[row] = Math.Clamp(lift, 0, 100);
    }

    /// <summary>What the mover carries or pulls: its speeds are scaled by it too (0.05 to 1), whatever it moves through.</summary>
    public void SetBurden(Entity entity, float speedScale)
    {
        int row = RowOf(entity);
        if (Finite.Is(speedScale))
        {
            _burdens[row] = Math.Clamp(speedScale, 0.05f, 1);
        }
    }

    /// <summary>Lifts it by so much where it is, at once: its place stays and its feet are that much lower, as for one put down afloat.</summary>
    public void PutLifted(Entity entity, float lift)
    {
        int row = RowOf(entity);
        Follow(row);
        _positions[row].Y += _lifts[row] - lift;
        _lifts[row] = lift;
        _liftsWanted[row] = lift;
        _polygons[row] = PathFinder.None;
    }

    /// <summary>How far its place is lifted over where it would stand on the ground.</summary>
    public float GetLift(Entity entity)
    {
        return _lifts[RowOf(entity)];
    }

    /// <summary>Its feet on the ground, or under what lifts it.</summary>
    public Vector3 GetGround(Entity entity)
    {
        return _positions[RowOf(entity)];
    }

    /// <summary>How far an entity's origin is over its feet; 0 for one that has no mover, whose origin is at them.</summary>
    public float GetGroundOffset(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return 0;
        }

        return _descriptions[row].GroundOffset;
    }

    /// <summary>Walks to the point, or to the nearest point that can be reached; the way is found at the next update.</summary>
    public void MoveTo(Entity entity, Vector3 point, bool run)
    {
        MoveTo(entity, point, run, 0);
    }

    /// <summary>Walks toward the point and arrives once the way left to it is no longer than <paramref name="near"/>.</summary>
    public void MoveTo(Entity entity, Vector3 point, bool run, float near)
    {
        int row = RowOf(entity);
        Follow(row);
        Order(row, MoverStateType.Walking);
        _destinations[row] = point;
        _nears[row] = MathF.Max(near, 0);
        _running[row] = run;
        _planned[row] = true;
        _pathCounts[row] = 0;
    }

    /// <summary>Walks the way the direction points on the ground (x along x, y along z), at its length times the speed, up to 1, until told otherwise; a zero direction stops it.</summary>
    public void Steer(Entity entity, Vector2 direction, bool run)
    {
        int row = RowOf(entity);
        float length = direction.Length();
        if (!Finite.Is(length) || length < 1e-4f)
        {
            Stop(entity);
            return;
        }

        if (length > 1)
        {
            direction /= length;
        }

        Follow(row);
        Order(row, MoverStateType.Steered);
        _steers[row] = direction;
        _running[row] = run;
        _pathCounts[row] = 0;
    }

    /// <summary>Stands still and turns to face the point at its turn speed.</summary>
    public void Face(Entity entity, Vector3 point)
    {
        int row = RowOf(entity);
        if (!Finite.Is(point))
        {
            Block(entity, point);
            return;
        }

        if (_states[row] == MoverStateType.Off)
        {
            return;
        }

        Follow(row);
        _states[row] = MoverStateType.Turning;
        _facePoints[row] = point;
        _pathCounts[row] = 0;
    }

    public void Stop(Entity entity)
    {
        int row = RowOf(entity);
        Order(row, MoverStateType.Idle);
        _pathCounts[row] = 0;
        _velocities[row] = Vector3.Zero;
    }

    /// <summary>Whether it is on its way somewhere: walking, waiting at a link or carried over one.</summary>
    public bool IsUnderway(Entity entity)
    {
        MoverStateType state = _states[RowOf(entity)];
        return state == MoverStateType.Walking || state == MoverStateType.AtLink || state == MoverStateType.Off;
    }

    /// <summary>
    /// The number of the link it waits at (<see cref="NavigationLinks"/>), and whether it comes from the link's far end; false when it
    /// waits at none, as once it was told something else.
    /// </summary>
    public bool TryGetLink(Entity entity, out int link, out bool back)
    {
        int row = RowOf(entity);
        link = NavigationLinks.LinkOf(_crossings[row]);
        back = NavigationLinks.IsBack(_crossings[row]);
        return _states[row] == MoverStateType.AtLink;
    }

    /// <summary>
    /// Takes the mover off the ground: it walks straight to the point, whatever is there, and then turns to the one it faces. What it
    /// was told before, or is told meanwhile, waits until <see cref="PutDown"/>.
    /// </summary>
    public void MoveOff(Entity entity, Vector3 point, Vector3 facing)
    {
        int row = RowOf(entity);
        Follow(row);
        MoverStateType state = _states[row];
        if (state == MoverStateType.AtLink)
        {
            state = MoverStateType.Walking;
        }

        if (state == MoverStateType.Walking || state == MoverStateType.Steered)
        {
            _orders[row] = state;
        }
        else if (state != MoverStateType.Off)
        {
            _orders[row] = MoverStateType.Idle;
        }

        _states[row] = MoverStateType.Off;
        _facePoints[row] = facing;
        _offPoints[row] = point;
        _reached[row] = false;
        _pathCounts[row] = 0;
    }

    /// <summary>Whether a mover off the ground stands where it was sent.</summary>
    public bool HasReached(Entity entity)
    {
        int row = RowOf(entity);
        return _states[row] == MoverStateType.Off && _reached[row];
    }

    /// <summary>Whether it was told where to go, for a mover off the ground: what it does once it is put down.</summary>
    public bool IsBound(Entity entity)
    {
        return _orders[RowOf(entity)] == MoverStateType.Walking;
    }

    /// <summary>Whether a mover off the ground was told to go on, by a place or a direction, and waits to be put down.</summary>
    public bool WantsOn(Entity entity)
    {
        int row = RowOf(entity);
        return _states[row] == MoverStateType.Off && (_orders[row] == MoverStateType.Walking || _orders[row] == MoverStateType.Steered);
    }

    /// <summary>The feet of a mover off the ground are at the height from now on, with the next step of its body, as on a floor that rises under it.</summary>
    public void Carry(Entity entity, float height)
    {
        int row = RowOf(entity);
        if (_states[row] == MoverStateType.Off)
        {
            Follow(row);
            _positions[row].Y = height;
            _offPoints[row].Y = height;
            WritePlace(row, entity);
        }
    }

    /// <summary>The feet of a mover off the ground are at the place from now on and it looks the way of the angle, in radians about the vertical, as of somebody who sits down.</summary>
    public void Carry(Entity entity, Vector3 feet, float yaw)
    {
        int row = RowOf(entity);
        if (_states[row] != MoverStateType.Off)
        {
            return;
        }

        Follow(row);
        if (_positions[row] == feet && _yaws[row] == yaw)
        {
            return;
        }

        _positions[row] = feet;
        _offPoints[row] = feet;
        _yaws[row] = yaw;
        _facePoints[row] = feet + new Vector3(MathF.Sin(yaw), 0, MathF.Cos(yaw));
        WritePlace(row, entity);
    }

    private void WritePlace(int row, Entity entity)
    {
        Vector3 place = _positions[row];
        place.Y += _descriptions[row].GroundOffset + _lifts[row];
        Quaternion rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, _yaws[row]);
        if (!WriteBody(row, entity, place, rotation))
        {
            _transforms.SetWorld(entity, place, rotation);
        }
    }

    /// <summary>The mover stands on the ground again where it is, and does what it was told last: a way to somewhere is found from here.</summary>
    public void PutDown(Entity entity)
    {
        int row = RowOf(entity);
        if (_states[row] != MoverStateType.Off)
        {
            return;
        }

        _states[row] = _orders[row];
        _planned[row] = _states[row] == MoverStateType.Walking;
        _polygons[row] = PathFinder.None;
        _velocities[row] = Vector3.Zero;
    }

    /// <summary>Stops the mover as blocked, listing it in <see cref="Blocked"/> at the next update, as a task does that has nowhere to send it.</summary>
    internal void Block(Entity entity, Vector3 point)
    {
        int row = RowOf(entity);
        Order(row, MoverStateType.Blocked);
        _pathCounts[row] = 0;
        _velocities[row] = Vector3.Zero;
        Append(ref _pendingBlocked, ref _pendingBlockedCount, new MoverEvent(entity, point));
    }

    /// <summary>From Animation, for movers its clips drive: how far the clip moved it this frame and how far it turned it, used at the next update.</summary>
    public void ApplyRootMotion(Entity entity, Vector3 step, float turn)
    {
        int row = RowOf(entity);
        float length = MathF.Sqrt(step.X * step.X + step.Z * step.Z);
        if (!Finite.Is(length) || !Finite.Is(turn))
        {
            length = 0;
            turn = 0;
        }

        _rootSteps[row] = length;
        _rootTurns[row] = turn;
    }

    /// <summary>Metres a second over the last update.</summary>
    public Vector3 GetVelocity(Entity entity)
    {
        return _velocities[RowOf(entity)];
    }

    /// <summary>Metres a second across the ground over the last update.</summary>
    public float GetSpeed(Entity entity)
    {
        Vector3 velocity = _velocities[RowOf(entity)];
        return MathF.Sqrt(velocity.X * velocity.X + velocity.Z * velocity.Z);
    }

    public MoverStateType GetState(Entity entity)
    {
        return _states[RowOf(entity)];
    }

    /// <summary>Where it walks to, while walking.</summary>
    public Vector3 GetDestination(Entity entity)
    {
        return _destinations[RowOf(entity)];
    }

    /// <summary>The points of its way still ahead of it, the next first; empty unless walking.</summary>
    public ReadOnlySpan<Vector3> GetPath(Entity entity)
    {
        int row = RowOf(entity);
        int next = _pathNext[row];
        int count = _pathCounts[row];
        if (_states[row] != MoverStateType.Walking || next >= count)
        {
            return ReadOnlySpan<Vector3>.Empty;
        }

        return new ReadOnlySpan<Vector3>(_pathPoints[row], next, count - next);
    }

    internal void Update(float seconds)
    {
        _arrivedCount = 0;
        _linkedCount = 0;
        _facedCount = 0;
        _blockedCount = 0;
        _moving = 0;
        _ways = 0;
        _waiting = 0;
        for (int i = 0; i < _pendingBlockedCount; i++)
        {
            Append(ref _blocked, ref _blockedCount, _pendingBlocked[i]);
        }

        _pendingBlockedCount = 0;
        int writes = 0;
        ReadOnlySpan<int> changed = _paths.ChangedSlots;
        int count = _map.Count;
        ReadOnlySpan<Entity> entities = _map.Entities;
        int first = _first;
        if (first >= count)
        {
            first = 0;
        }

        for (int i = 0; i < count; i++)
        {
            int row = first + i;
            if (row >= count)
            {
                row -= count;
            }

            MoverStateType state = _states[row];
            bool rests = _lifts[row] == _liftsWanted[row];
            if (state == MoverStateType.Idle && _rootTurns[row] == 0 && rests)
            {
                _rootSteps[row] = 0;
                continue;
            }

            if ((state == MoverStateType.Blocked || (state == MoverStateType.AtLink && Waits(row))) && rests)
            {
                continue;
            }

            state = _states[row];

            Follow(row);
            Vector3 start = _positions[row];
            float startYaw = _yaws[row];
            float most = LiftSpeed * seconds;
            float left = _liftsWanted[row] - _lifts[row];
            _lifts[row] = MathF.Abs(left) <= most ? _liftsWanted[row] : _lifts[row] + MathF.CopySign(most, left);
            if (state == MoverStateType.Walking)
            {
                Walk(row, entities[row], seconds, changed);
            }
            else if (state == MoverStateType.Off)
            {
                WalkOff(row, seconds);
            }
            else if (state == MoverStateType.Steered)
            {
                SteerOn(row, entities[row], seconds);
            }
            else if (state == MoverStateType.Turning)
            {
                Vector3 toward = _facePoints[row] - start;
                if (TurnToward(row, toward, seconds))
                {
                    _states[row] = MoverStateType.Idle;
                    Append(ref _faced, ref _facedCount, new MoverEvent(entities[row], start));
                }
            }
            else
            {
                _yaws[row] = Wrap(_yaws[row] + _rootTurns[row]);
            }

            _rootSteps[row] = 0;
            _rootTurns[row] = 0;
            Vector3 end = _positions[row];
            if (seconds > 0)
            {
                _velocities[row] = (end - start) / seconds;
            }

            if (end == start && _yaws[row] == startYaw && rests)
            {
                continue;
            }

            _moving++;
            Entity entity = entities[row];
            Vector3 place = end;
            place.Y += _descriptions[row].GroundOffset + _lifts[row];
            Quaternion rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, _yaws[row]);
            if (WriteBody(row, entity, place, rotation))
            {
                continue;
            }

            if (writes == _writeEntities.Length)
            {
                GrowWrites();
            }

            _writeEntities[writes] = entity;
            _writePositions[writes] = place;
            _writeRotations[writes] = rotation;
            writes++;
        }

        if (writes > 0)
        {
            ReadOnlySpan<Entity> written = new ReadOnlySpan<Entity>(_writeEntities, 0, writes);
            ReadOnlySpan<Vector3> positions = new ReadOnlySpan<Vector3>(_writePositions, 0, writes);
            ReadOnlySpan<Quaternion> rotations = new ReadOnlySpan<Quaternion>(_writeRotations, 0, writes);
            _transforms.SetWorld(written, positions, rotations);
        }
    }

    // Sends the mover's body to the place, there after the next step; false for one without a body, whose transform is written.
    private bool WriteBody(int row, Entity entity, Vector3 place, Quaternion rotation)
    {
        if (!_physics.HasBody(entity))
        {
            _written[row] = place;
            return false;
        }

        int step = _physics.StepCount;
        if (_writeSteps[row] != step)
        {
            _before[row] = _written[row];
            _writeSteps[row] = step;
        }

        _written[row] = place;
        _physics.MoveKinematic(entity, place, rotation);
        return true;
    }

    // What the mover is told: done at once, or once it is put down when it is off the ground.
    private void Order(int row, MoverStateType state)
    {
        if (_states[row] == MoverStateType.Off)
        {
            _orders[row] = state;
            return;
        }

        _states[row] = state;
    }

    // One waiting at a link goes on waiting while its owner may still come; else it looks for another way.
    private bool Waits(int row)
    {
        Follow(row);
        int link = NavigationLinks.LinkOf(_crossings[row]);
        if (_states[row] == MoverStateType.AtLink && _paths.Links.IsOpen(link))
        {
            return true;
        }

        _states[row] = MoverStateType.Walking;
        _planned[row] = true;
        return false;
    }

    private void WalkOff(int row, float seconds)
    {
        Vector3 position = _positions[row];
        Vector3 target = _offPoints[row];
        float distance = DistanceAcross(position, target);
        float step = GetStep(row, seconds);
        if (distance > step)
        {
            _positions[row] = Vector3.Lerp(position, target, step / distance);
            TurnToward(row, target - position, seconds);
            return;
        }

        _positions[row] = target;
        Vector3 facing = _facePoints[row] - target;
        _reached[row] = TurnToward(row, facing, seconds);
    }

    // The saved state of a mover: what it was doing and where to, laid back by Load.
    internal void Save(Entity entity, out MoverStateType state, out bool running, out Vector3 destination, out float near, out Vector3 facePoint, out Vector2 steer)
    {
        int row = RowOf(entity);
        state = _states[row];
        if (state == MoverStateType.AtLink)
        {
            state = MoverStateType.Walking;
        }
        else if (state == MoverStateType.Off)
        {
            state = _orders[row];
        }

        running = _running[row];
        destination = _destinations[row];
        near = _nears[row];
        facePoint = _facePoints[row];
        steer = _steers[row];
    }

    /// <summary>Stands the mover where its transform is, idle, as a load leaves it before its saved state is laid back.</summary>
    internal void Reset(Entity entity)
    {
        int row = RowOf(entity);
        TakePlace(row);
        _states[row] = MoverStateType.Idle;
        _pathCounts[row] = 0;
        _velocities[row] = Vector3.Zero;
    }

    internal void Restore(Entity entity, MoverStateType state, bool running, Vector3 destination, float near, Vector3 facePoint, Vector2 steer)
    {
        int row = RowOf(entity);
        _states[row] = state;
        _running[row] = running;
        _destinations[row] = destination;
        _nears[row] = near;
        _facePoints[row] = facePoint;
        _steers[row] = steer;
        _planned[row] = state == MoverStateType.Walking;
        _pathCounts[row] = 0;
        _polygons[row] = PathFinder.None;
    }

    private void Walk(int row, Entity entity, float seconds, ReadOnlySpan<int> changed)
    {
        if (!_planned[row] && changed.Length > 0 && Crosses(row, changed))
        {
            _planned[row] = true;
        }

        if (_planned[row] && (_ways >= _options.WaysPerFrame || !_paths.IsReady))
        {
            if (_waiting == 0)
            {
                _first = row;
            }

            // One that still has its old way walks on along it; one that has none stands until its turn.
            _waiting++;
            if (_pathCounts[row] == 0)
            {
                return;
            }
        }
        else if (_planned[row])
        {
            _planned[row] = false;
            _ways++;
            if (!Plan(row))
            {
                _states[row] = MoverStateType.Blocked;
                _velocities[row] = Vector3.Zero;
                Append(ref _blocked, ref _blockedCount, new MoverEvent(entity, _destinations[row]));
                return;
            }
        }

        float step = GetStep(row, seconds);
        Vector3[] points = _pathPoints[row];
        int count = _pathCounts[row];
        int next = _pathNext[row];
        Vector3 position = _positions[row];
        Vector3 heading = Vector3.Zero;
        float moved = 0;
        while (step > 0 && next < count)
        {
            Vector3 target = points[next];
            float distance = DistanceAcross(position, target);
            if (distance <= step)
            {
                heading += target - position;
                position = target;
                step -= distance;
                moved += distance;
                next++;
                continue;
            }

            Vector3 reached = Vector3.Lerp(position, target, step / distance);
            heading += reached - position;
            position = reached;
            moved += step;
            step = 0;
        }

        _positions[row] = position;
        _pathNext[row] = next;
        _remaining[row] -= moved;
        TurnToward(row, heading, seconds);
        if (_crossings[row] != PathFinder.None)
        {
            if (next >= count)
            {
                _states[row] = MoverStateType.AtLink;
                _pathCounts[row] = 0;
                Append(ref _linked, ref _linkedCount, new MoverEvent(entity, position));
            }

            return;
        }

        if (next >= count || _remaining[row] <= _nears[row] + Arrival)
        {
            _states[row] = MoverStateType.Idle;
            _pathCounts[row] = 0;
            Append(ref _arrived, ref _arrivedCount, new MoverEvent(entity, position));
        }
    }

    private bool Plan(int row)
    {
        ReadOnlySpan<Vector3> way = _paths.FindWay(_positions[row], _destinations[row], _descriptions[row].RefusedKinds);
        int count = way.Length;
        if (count == 0)
        {
            return false;
        }

        // The way to the first link is walked; where its owner puts the mover down, a way is found from there.
        ReadOnlySpan<int> crossings = _paths.WayCrossings;
        _crossings[row] = PathFinder.None;
        for (int i = 0; i < count; i++)
        {
            if (crossings[i] != PathFinder.None)
            {
                _crossings[row] = crossings[i];
                count = i + 1;
            }
        }

        way = way.Slice(0, count);
        Vector3[] points = _pathPoints[row];
        if (points.Length < count)
        {
            points = new Vector3[Math.Max(16, count * 2)];
            _pathPoints[row] = points;
        }

        way.CopyTo(points);
        float length = 0;
        float minX = points[0].X;
        float maxX = minX;
        float minZ = points[0].Z;
        float maxZ = minZ;
        for (int i = 1; i < count; i++)
        {
            Vector3 point = points[i];
            length += DistanceAcross(points[i - 1], point);
            minX = MathF.Min(minX, point.X);
            maxX = MathF.Max(maxX, point.X);
            minZ = MathF.Min(minZ, point.Z);
            maxZ = MathF.Max(maxZ, point.Z);
        }

        _pathCounts[row] = count;
        _pathNext[row] = 1;
        _remaining[row] = length;
        PathArea area;
        area.MinX = _paths.TileOf(minX);
        area.MaxX = _paths.TileOf(maxX);
        area.MinZ = _paths.TileOf(minZ);
        area.MaxZ = _paths.TileOf(maxZ);
        _areas[row] = area;
        _positions[row] = points[0];
        return true;
    }

    private bool Crosses(int row, ReadOnlySpan<int> changed)
    {
        PathArea area = _areas[row];
        for (int i = 0; i < changed.Length; i++)
        {
            int x;
            int z;
            _paths.GetTile(changed[i], out x, out z);
            if (x >= area.MinX && x <= area.MaxX && z >= area.MinZ && z <= area.MaxZ)
            {
                return true;
            }
        }

        return false;
    }

    private void SteerOn(int row, Entity entity, float seconds)
    {
        Vector3 position = _positions[row];
        int polygon = _polygons[row];
        if (polygon == PathFinder.None || _paths.GetStamp(polygon) != _polygonStamps[row])
        {
            Vector3 nearest;
            if (!_paths.FindPolygon(position, _options.SearchRange, out polygon, out nearest))
            {
                if (!_paths.IsReady)
                {
                    return;
                }

                _states[row] = MoverStateType.Blocked;
                _polygons[row] = PathFinder.None;
                _velocities[row] = Vector3.Zero;
                Append(ref _blocked, ref _blockedCount, new MoverEvent(entity, position));
                return;
            }

            position = nearest;
        }

        Vector2 direction = _steers[row];
        float step = GetStep(row, seconds) * direction.Length();
        Vector3 heading = new Vector3(direction.X, 0, direction.Y);
        float length = heading.Length();
        Vector3 target = position + heading * (step / length);
        int reached;
        Vector3 moved = _paths.MoveAlong(polygon, position, target, _descriptions[row].RefusedKinds, out reached);
        _positions[row] = moved;
        _polygons[row] = reached;
        _polygonStamps[row] = _paths.GetStamp(reached);
        TurnToward(row, heading, seconds);
    }

    private float GetStep(int row, float seconds)
    {
        ref MoverDescription description = ref _descriptions[row];
        if (description.UsesRootMotion)
        {
            return _rootSteps[row] * _speedScales[row] * _burdens[row];
        }

        float speed = description.Speed;
        if (_running[row])
        {
            speed = description.RunSpeed;
        }

        return speed * _speedScales[row] * _burdens[row] * seconds;
    }

    // Turns toward the heading on the ground at the mover's turn speed; true once it faces it, or when there is no heading.
    private bool TurnToward(int row, Vector3 heading, float seconds)
    {
        if (heading.X * heading.X + heading.Z * heading.Z < 1e-10f)
        {
            return true;
        }

        float wanted = MathF.Atan2(heading.X, heading.Z);
        float yaw = _yaws[row];
        float turn = Wrap(wanted - yaw);
        float turnSpeed = _descriptions[row].TurnSpeed;
        float most = turnSpeed * seconds;
        if (turnSpeed <= 0 || MathF.Abs(turn) <= most)
        {
            _yaws[row] = wanted;
            return true;
        }

        _yaws[row] = Wrap(yaw + MathF.CopySign(most, turn));
        return false;
    }

    // A place set from outside since the mover last moved itself is taken; a jump far off finds its way again. Its transform is
    // where it put it last, or for a kinematic body no step has moved since, where the last step left it.
    private void Follow(int row)
    {
        Entity entity = _map.GetEntity(row);
        Vector3 place = _transforms.GetWorldPosition(entity);
        Vector3 expected = _written[row];
        if (_writeSteps[row] == _physics.StepCount)
        {
            expected = _before[row];
        }

        if (Vector3.DistanceSquared(place, expected) <= FollowDistance * FollowDistance)
        {
            return;
        }

        if (Vector3.DistanceSquared(place, expected) > ReplanDistance * ReplanDistance)
        {
            _lifts[row] = 0;
            _liftsWanted[row] = 0;
        }

        Vector3 feet = place;
        feet.Y -= _descriptions[row].GroundOffset + _lifts[row];
        bool far = DistanceAcross(feet, _positions[row]) > ReplanDistance;
        _positions[row] = feet;
        _written[row] = place;
        _before[row] = place;
        _writeSteps[row] = 0;
        _yaws[row] = YawOf(_transforms.GetWorldRotation(entity));
        _polygons[row] = PathFinder.None;
        if (!far)
        {
            return;
        }

        if (_states[row] == MoverStateType.Off)
        {
            _states[row] = _orders[row];
        }

        if (_states[row] == MoverStateType.Walking || _states[row] == MoverStateType.AtLink)
        {
            _states[row] = MoverStateType.Walking;
            _planned[row] = true;
            _pathCounts[row] = 0;
        }
    }

    private void TakePlace(int row)
    {
        Entity entity = _map.GetEntity(row);
        Vector3 place = _transforms.GetWorldPosition(entity);
        _lifts[row] = 0;
        _liftsWanted[row] = 0;
        Vector3 feet = place;
        feet.Y -= _descriptions[row].GroundOffset;
        _positions[row] = feet;
        _written[row] = place;
        _before[row] = place;
        _writeSteps[row] = 0;
        _yaws[row] = YawOf(_transforms.GetWorldRotation(entity));
        _polygons[row] = PathFinder.None;
    }

    private static float YawOf(Quaternion rotation)
    {
        Vector3 forward = Vector3.Transform(Vector3.UnitZ, rotation);
        if (forward.X * forward.X + forward.Z * forward.Z < 1e-10f)
        {
            return 0;
        }

        return MathF.Atan2(forward.X, forward.Z);
    }

    private static float Wrap(float angle)
    {
        return MathF.IEEERemainder(angle, MathF.Tau);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float DistanceAcross(Vector3 a, Vector3 b)
    {
        float x = a.X - b.X;
        float z = a.Z - b.Z;
        return MathF.Sqrt(x * x + z * z);
    }

    private int RowOf(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            throw new ArgumentException("The entity is not a mover.", nameof(entity));
        }

        return row;
    }

    private void MoveRow(int from, int to)
    {
        _descriptions[to] = _descriptions[from];
        _states[to] = _states[from];
        _running[to] = _running[from];
        _planned[to] = _planned[from];
        _destinations[to] = _destinations[from];
        _nears[to] = _nears[from];
        _facePoints[to] = _facePoints[from];
        _steers[to] = _steers[from];
        _positions[to] = _positions[from];
        _written[to] = _written[from];
        _before[to] = _before[from];
        _writeSteps[to] = _writeSteps[from];
        _yaws[to] = _yaws[from];
        _velocities[to] = _velocities[from];
        _pathPoints[to] = _pathPoints[from];
        _pathCounts[to] = _pathCounts[from];
        _pathNext[to] = _pathNext[from];
        _remaining[to] = _remaining[from];
        _areas[to] = _areas[from];
        _polygons[to] = _polygons[from];
        _polygonStamps[to] = _polygonStamps[from];
        _speedScales[to] = _speedScales[from];
        _burdens[to] = _burdens[from];
        _lifts[to] = _lifts[from];
        _liftsWanted[to] = _liftsWanted[from];
        _rootSteps[to] = _rootSteps[from];
        _rootTurns[to] = _rootTurns[from];
        _crossings[to] = _crossings[from];
        _offPoints[to] = _offPoints[from];
        _orders[to] = _orders[from];
        _reached[to] = _reached[from];
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Grow()
    {
        int size = _descriptions.Length * 2;
        Array.Resize(ref _descriptions, size);
        Array.Resize(ref _states, size);
        Array.Resize(ref _running, size);
        Array.Resize(ref _planned, size);
        Array.Resize(ref _destinations, size);
        Array.Resize(ref _nears, size);
        Array.Resize(ref _facePoints, size);
        Array.Resize(ref _steers, size);
        Array.Resize(ref _positions, size);
        Array.Resize(ref _written, size);
        Array.Resize(ref _before, size);
        Array.Resize(ref _writeSteps, size);
        Array.Resize(ref _yaws, size);
        Array.Resize(ref _velocities, size);
        Array.Resize(ref _pathPoints, size);
        Array.Resize(ref _pathCounts, size);
        Array.Resize(ref _pathNext, size);
        Array.Resize(ref _remaining, size);
        Array.Resize(ref _areas, size);
        Array.Resize(ref _polygons, size);
        Array.Resize(ref _polygonStamps, size);
        Array.Resize(ref _speedScales, size);
        Array.Resize(ref _burdens, size);
        Array.Resize(ref _lifts, size);
        Array.Resize(ref _liftsWanted, size);
        Array.Resize(ref _rootSteps, size);
        Array.Resize(ref _rootTurns, size);
        Array.Resize(ref _crossings, size);
        Array.Resize(ref _offPoints, size);
        Array.Resize(ref _orders, size);
        Array.Resize(ref _reached, size);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void GrowWrites()
    {
        int size = _writeEntities.Length * 2;
        Array.Resize(ref _writeEntities, size);
        Array.Resize(ref _writePositions, size);
        Array.Resize(ref _writeRotations, size);
    }

    private static void Append(ref MoverEvent[] events, ref int count, MoverEvent item)
    {
        if (count == events.Length)
        {
            Array.Resize(ref events, events.Length * 2);
        }

        events[count] = item;
        count++;
    }

    // The tiles a path crosses, as a box of tile numbers.
    private struct PathArea
    {
        public int MinX;
        public int MaxX;
        public int MinZ;
        public int MaxZ;
    }
}
