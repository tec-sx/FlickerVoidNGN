using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Common;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Mathematics;
using Straylight.Engine.Services.Time;
using Straylight.Engine.Threads;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Fluids;
using Straylight.Framework.Physics.Joints;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Physics.Shapes;
using Straylight.Framework.Physics.Triggers;
using Straylight.Framework.Physics.Wheels;
using Straylight.Framework.Rules;
using Jolt = JoltPhysicsSharp;

namespace Straylight.Framework.Physics;

/// <summary>
/// The physics world: bodies, shapes, trigger areas, joints and traces on Jolt, behind the manager's own methods; nothing public
/// names a Jolt type. <see cref="Step"/> runs as many fixed steps of <see cref="StepSeconds"/> as the time holds and then writes
/// the places of the bodies that moved to the transforms in one batch. What happened in those steps is in plain lists:
/// <see cref="Contacts"/>, and the areas' <see cref="TriggerTable.Entered"/> and <see cref="TriggerTable.Left"/>. Jolt's jobs run
/// on the stepping thread while few bodies are awake and on the Engine's workers when many are; Jolt starts no thread.
/// Pattern: Facade.
/// </summary>
public sealed class PhysicsManager : IDisposable
{
    public const float StepSeconds = 1f / 60f;

    /// <summary>A frame runs at most this many steps; time beyond them is dropped, so a long hitch never snowballs.</summary>
    public const int MaxStepsPerFrame = 4;

    /// <summary>A step with more awake bodies than this runs Jolt's jobs on the Engine's workers.</summary>
    public const int ParallelBodies = 512;

    public const int MaxBodies = 65536;

    /// <summary>How far from the middle of the world a body stands, and how far a ray, a cast and a box reach: more is taken as this.</summary>
    public const float MostReach = 100000;

    /// <summary>The heaviest body, in kilograms, and the fastest or hardest a velocity or an impulse asks for.</summary>
    public const float MostMass = 1e9f;

    private const float MostDamping = 10;
    private const int MaxBodyPairs = 65536;
    private const int MaxContactConstraints = 16384;
    private const int OptimizeAfter = 64;
    private const int CastSpheres = 16;
    private const int NearlyFull = MaxBodies / 10 * 9;
    private const double StepTolerance = 1e-5;
    private const uint BodyIndexMask = 0x7FFFFF;
    private const float WakeMargin = 0.05f;
    private const float WheelMargin = 0.5f;

    // An overlap looks this far round a body's bounds, so the part of the box it tests is never flat.
    private const float OverlapMargin = 0.01f;

    /// <summary>
    /// One world in a process at a time is made, stepped or freed: Jolt's C API steps every world with one scratch allocator, and
    /// on Windows a program whose first two worlds are made at once crashes in it.
    /// </summary>
    private static readonly Lock WorldLock = new Lock();

    public readonly ShapeTable Shapes;
    public readonly TriggerTable Triggers;
    public readonly JointTable Joints;
    public readonly WheeledTable Wheels;
    public readonly FluidTable Fluids;

    internal readonly Jolt.PhysicsSystem System;
    internal readonly Jolt.BodyInterface Bodies;
    internal readonly Jolt.BodyLockInterface Locks;
    internal readonly Jolt.NarrowPhaseQuery Query;

    private readonly TransformManager _transforms;
    private readonly JointKind _jointKind;
    private readonly LogCategory _log;
    private readonly PhysicsLayers _layers;
    private readonly PhysicsJobs _jobs;
    private readonly BodyTable _table;
    private readonly int[] _rowOfBody;
    private readonly LayerMaskFilter[] _layerFilters;
    private readonly Lock _contactLock = new Lock();
    private readonly Dictionary<long, TouchPair> _pairs = new Dictionary<long, TouchPair>();
    private readonly List<Jolt.RayCastResult> _rayHits = new List<Jolt.RayCastResult>();
    private readonly List<Jolt.ShapeCastResult> _castHits = new List<Jolt.ShapeCastResult>();
    private readonly List<Jolt.CollideShapeResult> _overlaps = new List<Jolt.CollideShapeResult>();
    private readonly NearFilter _near = new NearFilter();
    private readonly Dictionary<float, Jolt.SphereShape> _castSpheres = new Dictionary<float, Jolt.SphereShape>();
    private readonly Jolt.BoxShape _unitBox;
    private readonly Jolt.RayCastSettings _raySettings;
    private readonly Jolt.ShapeCastSettings _castSettings;
    private readonly Jolt.ContactAddedHandler _onAdded;
    private readonly Jolt.ContactRemovedHandler _onRemoved;
    private readonly Jolt.BodyActivationHandler _onSleep;
    private readonly Jolt.BodyActivationHandler _onWake;
    private readonly bool[] _asleep;
    private readonly int[] _dozing;
    private readonly int[] _checked;
    private RawContact[] _raw = new RawContact[256];
    private int _rawCount;
    private uint[] _slept = new uint[64];
    private int _sleptCount;
    private RawContact[] _woken = new RawContact[16];
    private int _wokenCount;
    private bool _sweep;
    private bool _laidAsleep;
    private Entity[] _wokeList = new Entity[64];
    private int _wokeCount;
    private Entity[] _restList = new Entity[64];
    private int _restCount;
    private ContactEvent[] _contacts = new ContactEvent[64];
    private int _contactCount;
    private Entity[] _pending = new Entity[64];
    private int _pendingCount;
    private Entity[] _driven = new Entity[64];
    private int _drivenCount;
    private Entity[] _moved = new Entity[256];
    private int[] _movedRows = new int[256];
    private Vector3[] _movedPositions = new Vector3[256];
    private Quaternion[] _movedRotations = new Quaternion[256];
    private int _movedCount;
    private double _accumulated;
    private double _simulate;
    private int _step = 1;
    private int _frame = 1;
    private int _added;
    private Bounds[] _surfaceChanges = new Bounds[64];
    private int _surfaceChangeCount;
    private int _surfacesPlaced;
    private bool _toldNumbers;
    private bool _toldFull;
    private Bounds[] _pendingSurfaces = new Bounds[64];
    private int _pendingSurfaceCount;
    private bool _warned;
    private PhysicsStatistics _statistics;
    private bool _disposed;

    static PhysicsManager()
    {
        if (!Jolt.Foundation.Init(false))
        {
            throw new InvalidOperationException("Jolt could not start.");
        }
    }

    public PhysicsManager(TransformManager transforms, EntityNames names, ComponentKinds kinds, VolumeShapes volumes, TagRegistry tags, TagTable entityTags, ThreadManager threads, LogCategory log)
    {
        _transforms = transforms;
        _log = log;
        _layers = new PhysicsLayers();
        Jolt.PhysicsSystemSettings settings = new Jolt.PhysicsSystemSettings();
        settings.MaxBodies = MaxBodies;
        settings.MaxBodyPairs = MaxBodyPairs;
        settings.MaxContactConstraints = MaxContactConstraints;
        settings.ObjectLayerPairFilter = _layers.Pairs;
        settings.BroadPhaseLayerInterface = _layers.Broad;
        settings.ObjectVsBroadPhaseLayerFilter = _layers.ObjectVsBroad;
        lock (WorldLock)
        {
            System = new Jolt.PhysicsSystem(settings);
        }

        System.Gravity = new Vector3(0, -9.81f, 0);
        Bodies = System.BodyInterfaceNoLock;
        Locks = System.BodyLockInterfaceNoLock;
        Query = System.NarrowPhaseQueryNoLock;
        _jobs = new PhysicsJobs(threads);
        _table = new BodyTable(1024);
        _rowOfBody = new int[MaxBodies];
        Array.Fill(_rowOfBody, -1);
        _asleep = new bool[MaxBodies];
        _dozing = new int[MaxBodies];
        _checked = new int[MaxBodies];
        _layerFilters = new LayerMaskFilter[LayerMask.All.Bits];
        for (int bits = 0; bits < _layerFilters.Length; bits++)
        {
            _layerFilters[bits] = new LayerMaskFilter((uint)bits);
        }

        Vector3 unit = Vector3.One;
        _unitBox = new Jolt.BoxShape(in unit, 0);
        _raySettings = new Jolt.RayCastSettings();
        _castSettings = new Jolt.ShapeCastSettings();
        _onAdded = OnContactAdded;
        _onRemoved = OnContactRemoved;
        _onSleep = OnBodyDeactivated;
        _onWake = OnBodyActivated;
        System.OnContactAdded += _onAdded;
        System.OnContactRemoved += _onRemoved;
        System.OnBodyDeactivated += _onSleep;
        System.OnBodyActivated += _onWake;
        Shapes = new ShapeTable();
        Triggers = new TriggerTable(this, transforms, tags, entityTags);
        Joints = new JointTable(this, transforms);
        Wheels = new WheeledTable(this);
        Fluids = new FluidTable(this);
        PhysicsScenes scenes = new PhysicsScenes(Shapes);
        kinds.Register(new RigidBodyKind(this, scenes));
        kinds.Register(new TriggerKind(this, scenes, volumes, tags));
        _jointKind = new JointKind(this, names);
        kinds.Register(_jointKind);
    }

    /// <summary>Touches that began or ended in the last <see cref="Step"/>, in the order they happened.</summary>
    public ReadOnlySpan<ContactEvent> Contacts
    {
        get
        {
            return new ReadOnlySpan<ContactEvent>(_contacts, 0, _contactCount);
        }
    }

    /// <summary>The bodies that woke in the last <see cref="Step"/> or since the one before; one that rested again is in <see cref="Slept"/> too.</summary>
    public ReadOnlySpan<Entity> Woken
    {
        get
        {
            return new ReadOnlySpan<Entity>(_wokeList, 0, _wokeCount);
        }
    }

    /// <summary>The bodies that came to rest in the last <see cref="Step"/>.</summary>
    public ReadOnlySpan<Entity> Slept
    {
        get
        {
            return new ReadOnlySpan<Entity>(_restList, 0, _restCount);
        }
    }

    /// <summary>
    /// Where the ground and walls changed: the boxes round the surfaces added, removed or put somewhere since the last
    /// <see cref="Step"/>, and round each that moved in it, before and after. A surface is a body that is an obstacle and not on the
    /// Character layer; paths are built over the surfaces.
    /// </summary>
    public ReadOnlySpan<Bounds> SurfaceChanges
    {
        get
        {
            return new ReadOnlySpan<Bounds>(_surfaceChanges, 0, _surfaceChangeCount);
        }
    }

    /// <summary>The first this many of <see cref="SurfaceChanges"/> came, went or were put somewhere at once; the rest moved in a step.</summary>
    public int SurfacesPlaced
    {
        get
        {
            return _surfacesPlaced;
        }
    }

    /// <summary>Moves with each fixed step: what gives a kinematic body its next place knows by it whether the body took the last one.</summary>
    public int StepCount
    {
        get
        {
            return _step;
        }
    }

    public int BodyCount
    {
        get
        {
            return _table.Count;
        }
    }

    /// <summary>How far drawing is between the place before the last step and the place after it: the time left over, in steps.</summary>
    public float Alpha
    {
        get
        {
            return (float)Math.Clamp(_accumulated / StepSeconds, 0, 1);
        }
    }

    public PhysicsStatistics Statistics
    {
        get
        {
            return _statistics;
        }
    }

    /// <summary>A body for an entity that has a place, at its place in the world.</summary>
    public void AddBody(Entity entity, in BodyDescription description)
    {
        if (_table.Map.Has(entity))
        {
            throw new InvalidOperationException("The entity already has a body.");
        }

        ShapeKindType shape = Shapes.GetKind(description.Shape);
        if (description.Kind == BodyKindType.Dynamic && (shape == ShapeKindType.Triangles || shape == ShapeKindType.HeightField))
        {
            throw new ArgumentException("Triangles and height fields have no inside, so only static and kinematic bodies take them.", nameof(description));
        }

        if (!IsWithin(description.Mass, MostMass) || !IsWithin(description.Friction, MostMass) || !IsWithin(description.Restitution, 1))
        {
            throw new ArgumentException("A body's mass and friction are not below 0 and its restitution is 0 to 1.", nameof(description));
        }

        if (!IsWithin(description.CenterOfMass, ShapeTable.MostSize) || !IsWithin(description.LinearDamping, MostDamping) || !IsWithin(description.AngularDamping, MostDamping))
        {
            throw new ArgumentException("A body's dampings are 0 to 10 and the middle of its mass is within 10 km.", nameof(description));
        }

        Vector3 position = _transforms.GetWorldPosition(entity);
        Quaternion rotation = _transforms.GetWorldRotation(entity);
        if (!IsWithin(position, MostReach) || !Finite.Is(rotation) || rotation.LengthSquared() < 0.5f)
        {
            throw new ArgumentException("A body stands within 100 km of the middle of the world, turned some way.", nameof(entity));
        }

        Jolt.BodyCreationSettings settings = Shapes.GetSettings(description.Shape);
        Jolt.Shape? weighted = null;
        if (description.Kind == BodyKindType.Dynamic && description.CenterOfMass != Vector3.Zero)
        {
            Jolt.Shape inner = Shapes.Get(description.Shape);
            weighted = new Jolt.OffsetCenterOfMassShape(in description.CenterOfMass, inner);
            settings = new Jolt.BodyCreationSettings(weighted, in position, in rotation, Jolt.MotionType.Dynamic, PhysicsLayers.Of(description.Layer));
        }

        settings.Position = position;
        settings.Rotation = rotation;
        settings.MotionType = ToMotion(description.Kind);
        settings.ObjectLayer = PhysicsLayers.Of(description.Layer);
        settings.Friction = description.Friction;
        settings.Restitution = description.Restitution;
        settings.LinearDamping = description.LinearDamping;
        settings.AngularDamping = description.AngularDamping;
        settings.IsSensor = false;
        settings.AllowSleeping = true;
        settings.CollideKinematicVsNonDynamic = false;
        settings.UserData = entity.Value;
        if (description.Kind == BodyKindType.Dynamic && description.Mass > 0)
        {
            Jolt.MassProperties mass = new Jolt.MassProperties();
            mass.Mass = description.Mass;
            settings.OverrideMassProperties = Jolt.OverrideMassProperties.CalculateInertia;
            settings.MassPropertiesOverride = mass;
        }
        else
        {
            settings.OverrideMassProperties = Jolt.OverrideMassProperties.CalculateMassAndInertia;
        }

        Jolt.Activation activation = Jolt.Activation.Activate;
        bool sleeps = description.StartsAsleep && description.Kind == BodyKindType.Dynamic;
        if (description.Kind == BodyKindType.Static || sleeps)
        {
            activation = Jolt.Activation.DontActivate;
        }

        Jolt.BodyID id = Bodies.CreateAndAddBody(settings, activation);
        if (weighted is not null)
        {
            settings.Dispose();
            weighted.Dispose();
        }

        if (id.IsInvalid)
        {
            throw new InvalidOperationException("The physics world holds no more bodies.");
        }

        Shapes.Hold(description.Shape);
        int row = _table.Add(entity);
        if (row == NearlyFull && !_toldFull)
        {
            _toldFull = true;
            _log.Write(LogLevel.Warning, "The physics world is nine tenths full: it holds 65,536 bodies.");
        }

        Jolt.BodyLockRead hold;
        Locks.LockRead(in id, out hold);
        _table.Bodies[row] = hold.Body;
        Locks.UnlockRead(in hold);
        _table.Ids[row] = id.ID;
        _table.Kinds[row] = description.Kind;
        _table.Layers[row] = description.Layer;
        _table.Shapes[row] = description.Shape;
        _table.Obstacles[row] = description.IsObstacle;
        _table.Owned[row] = description.IsOwned;
        _table.Masses[row] = description.Mass;
        _table.Frictions[row] = description.Friction;
        _table.Restitutions[row] = description.Restitution;
        _table.CentersOfMass[row] = description.CenterOfMass;
        _table.LinearDampings[row] = description.LinearDamping;
        _table.AngularDampings[row] = description.AngularDamping;
        _table.PreviousPositions[row] = position;
        _table.PreviousRotations[row] = rotation;
        _table.Positions[row] = position;
        _table.Rotations[row] = rotation;
        _table.ReadSteps[row] = 0;
        _table.MovedFrames[row] = 0;
        _table.DrivenSteps[row] = 0;
        _table.HasTarget[row] = false;
        _transforms.SetCarrier(entity, CarrierReason.Body, description.Kind != BodyKindType.Static);
        uint index = id.ID & BodyIndexMask;
        _rowOfBody[index] = row;
        _asleep[index] = sleeps;
        _laidAsleep |= sleeps;
        _dozing[index] = 0;
        _checked[index] = 0;
        _added++;
        if (IsSurface(row))
        {
            AddPendingSurface(BoundsAt(row, position, rotation));
        }
    }

    /// <summary>Takes the body away, and the joints on it; an entity without a body is skipped.</summary>
    public void RemoveBody(Entity entity)
    {
        int row = _table.Map.GetRow(entity);
        if (row < 0)
        {
            return;
        }

        Joints.RemoveOf(entity);
        Wheels.Remove(entity);
        Fluids.Remove(entity);
        if (IsSurface(row))
        {
            AddPendingSurface(BoundsAt(row, _table.Positions[row], _table.Rotations[row]));
        }

        Jolt.BodyID id = new Jolt.BodyID(_table.Ids[row]);
        uint index = id.ID & BodyIndexMask;
        WakeSleepersOn(row);
        if (_dozing[index] > 0)
        {
            _sweep = true;
        }

        Bodies.RemoveAndDestroyBody(in id);
        _rowOfBody[index] = -1;
        Triggers.LeaveAll((int)index);
        Shapes.Drop(_table.Shapes[row]);
        _transforms.SetCarrier(entity, CarrierReason.Body, false);
        int gap;
        int moved;
        _table.Remove(entity, out gap, out moved);
        if (gap != moved)
        {
            _rowOfBody[_table.Ids[gap] & BodyIndexMask] = gap;
        }
    }

    /// <summary>At the frame's end: the bodies of the entities destroyed in it.</summary>
    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            RemoveBody(destroyed[i]);
        }
    }

    public bool HasBody(Entity entity)
    {
        return _table.Map.Has(entity);
    }

    public BodyKindType GetKind(Entity entity)
    {
        return _table.Kinds[RowOf(entity)];
    }

    public PhysicsLayerType GetLayer(Entity entity)
    {
        return _table.Layers[RowOf(entity)];
    }

    public ShapeHandle GetShape(Entity entity)
    {
        return _table.Shapes[RowOf(entity)];
    }

    /// <summary>The point nearest to the one given in the box round the entity's shape, turned with its body; the entity's place when it has no body.</summary>
    public Vector3 GetNearestPoint(Entity entity, Vector3 point)
    {
        int row = _table.Map.GetRow(entity);
        if (row < 0)
        {
            return _transforms.GetWorldPosition(entity);
        }

        Vector3 position = _table.Positions[row];
        Quaternion rotation = _table.Rotations[row];
        Quaternion back = Quaternion.Conjugate(rotation);
        Vector3 local = Vector3.Transform(point - position, back);
        Bounds box = Shapes.GetBounds(_table.Shapes[row]);
        Vector3 nearest = Vector3.Clamp(local, box.Min, box.Max);
        return position + Vector3.Transform(nearest, rotation);
    }

    /// <summary>What the body was made with.</summary>
    public BodyDescription GetDescription(Entity entity)
    {
        int row = RowOf(entity);
        BodyDescription description = new BodyDescription();
        description.Kind = _table.Kinds[row];
        description.Shape = _table.Shapes[row];
        description.Mass = _table.Masses[row];
        description.Friction = _table.Frictions[row];
        description.Restitution = _table.Restitutions[row];
        description.CenterOfMass = _table.CentersOfMass[row];
        description.LinearDamping = _table.LinearDampings[row];
        description.AngularDamping = _table.AngularDampings[row];
        description.Layer = _table.Layers[row];
        description.IsObstacle = _table.Obstacles[row];
        description.IsOwned = _table.Owned[row];
        return description;
    }

    /// <summary>The joint a scene file put on the entity; none when it has none.</summary>
    public JointHandle GetJoint(Entity entity)
    {
        return _jointKind.Get(entity);
    }

    /// <summary>Whether paths go round it.</summary>
    public bool IsObstacle(Entity entity)
    {
        return _table.Obstacles[RowOf(entity)];
    }

    /// <summary>Whether another table made the body and writes it (<see cref="BodyDescription.IsOwned"/>).</summary>
    public bool IsOwned(Entity entity)
    {
        int row = _table.Map.GetRow(entity);
        return row >= 0 && _table.Owned[row];
    }

    /// <summary>False for a body asleep or one that never moves.</summary>
    public bool IsAwake(Entity entity)
    {
        Jolt.BodyID id = IdOf(entity);
        return Bodies.IsActive(in id);
    }

    /// <summary>Wakes a sleeping body; one that never moves is left as it is.</summary>
    public void Wake(Entity entity)
    {
        int row = RowOf(entity);
        if (_table.Kinds[row] == BodyKindType.Static)
        {
            return;
        }

        Jolt.BodyID id = new Jolt.BodyID(_table.Ids[row]);
        Bodies.ActivateBody(in id);
    }

    public Vector3 GetVelocity(Entity entity)
    {
        int row = RowOf(entity);
        if (_table.Kinds[row] == BodyKindType.Static)
        {
            return Vector3.Zero;
        }

        Jolt.BodyID id = new Jolt.BodyID(_table.Ids[row]);
        return Bodies.GetLinearVelocity(in id);
    }

    /// <summary>How fast the body's point at this place in the world moves, by its velocity and its turning.</summary>
    public Vector3 GetPointVelocity(Entity entity, Vector3 point)
    {
        int row = RowOf(entity);
        if (_table.Kinds[row] == BodyKindType.Static)
        {
            return Vector3.Zero;
        }

        Jolt.BodyID id = new Jolt.BodyID(_table.Ids[row]);
        // The binding's own GetPointVelocity reads memory that is not the velocity.
        Vector3 middle = Bodies.GetCenterOfMassPosition(in id);
        Vector3 turning = Bodies.GetAngularVelocity(in id);
        return Bodies.GetLinearVelocity(in id) + Vector3.Cross(turning, point - middle);
    }

    /// <summary>Wakes the body when the velocity is not zero.</summary>
    public void SetVelocity(Entity entity, Vector3 velocity)
    {
        Jolt.BodyID id = MovingIdOf(entity);
        if (IsTaken(velocity, MostMass))
        {
            Bodies.SetLinearVelocity(in id, in velocity);
        }
    }

    public Vector3 GetAngularVelocity(Entity entity)
    {
        int row = RowOf(entity);
        if (_table.Kinds[row] == BodyKindType.Static)
        {
            return Vector3.Zero;
        }

        Jolt.BodyID id = new Jolt.BodyID(_table.Ids[row]);
        return Bodies.GetAngularVelocity(in id);
    }

    public void SetAngularVelocity(Entity entity, Vector3 velocity)
    {
        Jolt.BodyID id = MovingIdOf(entity);
        if (IsTaken(velocity, MostMass))
        {
            Bodies.SetAngularVelocity(in id, in velocity);
        }
    }

    /// <summary>Changes a dynamic body's velocity at once by the impulse over its mass, and wakes it.</summary>
    public void AddImpulse(Entity entity, Vector3 impulse)
    {
        Jolt.BodyID id = PushedIdOf(entity);
        if (IsTaken(impulse, MostMass))
        {
            Bodies.AddImpulse(in id, in impulse);
        }
    }

    /// <summary>The same at a point in the world, which turns the body too when it is beside the middle of its mass.</summary>
    public void AddImpulse(Entity entity, Vector3 impulse, Vector3 point)
    {
        Jolt.BodyID id = PushedIdOf(entity);
        if (IsTaken(impulse, MostMass) && IsTaken(point, MostReach))
        {
            Bodies.AddImpulse(in id, in impulse, in point);
        }
    }

    /// <summary>
    /// A kinematic body is there after the next step, pushing what is in the way, and stops there unless it is moved again; asking
    /// twice before a step keeps the second.
    /// </summary>
    public void MoveKinematic(Entity entity, Vector3 position, Quaternion rotation)
    {
        int row = RowOf(entity);
        if (_table.Kinds[row] != BodyKindType.Kinematic)
        {
            throw new InvalidOperationException("Only a kinematic body is moved to a place.");
        }

        if (!IsTaken(position, MostReach) || !IsTaken(rotation))
        {
            return;
        }

        _table.TargetPositions[row] = position;
        _table.TargetRotations[row] = rotation;
        if (_table.HasTarget[row])
        {
            return;
        }

        _table.HasTarget[row] = true;
        if (_pendingCount == _pending.Length)
        {
            Array.Resize(ref _pending, _pending.Length * 2);
        }

        _pending[_pendingCount] = entity;
        _pendingCount++;
    }

    /// <summary>Puts the body at a place at once, as though it had always been there, and its transform with it; a dynamic body keeps its velocity.</summary>
    public void SetPlace(Entity entity, Vector3 position, Quaternion rotation)
    {
        int row = RowOf(entity);
        if (!IsTaken(position, MostReach) || !IsTaken(rotation))
        {
            return;
        }

        Place(row, position, rotation);
        _transforms.SetWorld(entity, position, rotation);
    }

    public void SetLayer(Entity entity, PhysicsLayerType layer)
    {
        int row = RowOf(entity);
        Jolt.BodyID id = new Jolt.BodyID(_table.Ids[row]);
        Jolt.ObjectLayer objectLayer = PhysicsLayers.Of(layer);
        Bodies.SetObjectLayer(in id, in objectLayer);
        _table.Layers[row] = layer;
    }

    /// <summary>Whether a dynamic body is moved by casting its shape along its way, so that a fast small thing goes through no thin wall.</summary>
    public void SetCast(Entity entity, bool cast)
    {
        Jolt.BodyID id = PushedIdOf(entity);
        Jolt.MotionQuality quality = Jolt.MotionQuality.Discrete;
        if (cast)
        {
            quality = Jolt.MotionQuality.LinearCast;
        }

        Bodies.SetMotionQuality(in id, quality);
    }

    /// <summary>Where to draw the body: between its place before the last step that moved it and its place after, by <see cref="Alpha"/>.</summary>
    public void GetDrawnPlace(Entity entity, out Vector3 position, out Quaternion rotation)
    {
        int row = RowOf(entity);
        if (_table.ReadSteps[row] != _step)
        {
            position = _table.Positions[row];
            rotation = _table.Rotations[row];
            return;
        }

        float alpha = Alpha;
        position = Vector3.Lerp(_table.PreviousPositions[row], _table.Positions[row], alpha);
        rotation = Quaternion.Slerp(_table.PreviousRotations[row], _table.Rotations[row], alpha);
    }

    /// <summary>The nearest hit along the ray within the distance, of a body or area on the layers. Any thread, while nothing changes a body.</summary>
    public bool Raycast(in Ray ray, float distance, LayerMask layers, out RayHit hit)
    {
        hit = default;
        if (!TryReach(in ray, ref distance))
        {
            return false;
        }

        Vector3 origin = ray.Origin;
        Vector3 reach = ray.Direction * distance;
        Jolt.Ray cast = new Jolt.Ray(in origin, in reach);
        LayerMaskFilter? filter = FilterFor(layers);
        Jolt.RayCastResult result;
        if (!Query.CastRay(in cast, out result, null, filter, null))
        {
            return false;
        }

        return MakeHit(in ray, distance, in result, out hit);
    }

    /// <summary>Every hit along the ray within the distance, nearest first, as many as <paramref name="hits"/> holds.</summary>
    public int RaycastAll(in Ray ray, float distance, LayerMask layers, Span<RayHit> hits)
    {
        if (!TryReach(in ray, ref distance))
        {
            return 0;
        }

        Vector3 origin = ray.Origin;
        Vector3 reach = ray.Direction * distance;
        Jolt.Ray cast = new Jolt.Ray(in origin, in reach);
        LayerMaskFilter? filter = FilterFor(layers);
        _rayHits.Clear();
        Query.CastRay(in cast, _raySettings, Jolt.CollisionCollectorType.AllHitSorted, _rayHits, null, filter, null, null);
        int count = 0;
        for (int i = 0; i < _rayHits.Count && count < hits.Length; i++)
        {
            Jolt.RayCastResult result = _rayHits[i];
            if (MakeHit(in ray, distance, in result, out hits[count]))
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>The first body or area a ball of the radius meets moving along the ray within the distance.</summary>
    public bool SphereCast(in Ray ray, float radius, float distance, LayerMask layers, out RayHit hit)
    {
        if (!(radius >= ShapeTable.LeastSize))
        {
            return Raycast(in ray, distance, layers, out hit);
        }

        hit = default;
        if (!TryReach(in ray, ref distance))
        {
            return false;
        }

        radius = MathF.Min(radius, ShapeTable.MostSize);
        Jolt.SphereShape sphere = GetCastSphere(radius);
        Matrix4x4 start = Matrix4x4.CreateTranslation(ray.Origin);
        Vector3 reach = ray.Direction * distance;
        Vector3 offset = Vector3.Zero;
        LayerMaskFilter? filter = FilterFor(layers);
        _castHits.Clear();
        Query.CastShape(sphere, in start, in reach, _castSettings, in offset, Jolt.CollisionCollectorType.ClosestHit, _castHits, null, filter, null, null);
        if (_castHits.Count == 0)
        {
            return false;
        }

        Jolt.ShapeCastResult result = _castHits[0];
        Entity entity = EntityOf(result.BodyID2.ID);
        if (entity.IsNone)
        {
            return false;
        }

        Vector3 normal = -result.PenetrationAxis;
        float length = normal.Length();
        if (length > 0)
        {
            normal /= length;
        }

        hit.Entity = entity;
        hit.Point = result.ContactPointOn2;
        hit.Normal = normal;
        hit.Distance = result.Fraction * distance;
        return true;
    }

    /// <summary>The bodies and areas on the layers inside or touching the box, each once, as many as <paramref name="found"/> holds.</summary>
    public int Overlap(in Bounds box, LayerMask layers, Span<Entity> found)
    {
        Vector3 most = new Vector3(MostReach);
        Vector3 low = Vector3.Max(box.Min, -most);
        Vector3 high = Vector3.Min(box.Max, most);
        Bounds within = new Bounds(low, high);
        Vector3 scale = within.Extents;
        if (!Finite.Is(scale))
        {
            return 0;
        }

        // The tree gives the bodies whose bounds meet the box. Each is then met by the part of the box round it, for its first touch
        // alone, as a ground gives a hit for every triangle in the box.
        LayerMaskFilter? filter = FilterFor(layers);
        _near.Gather();
        CollideBox(in within, filter);
        int count = 0;
        for (int i = 0; i < _near.Count && count < found.Length; i++)
        {
            uint id = _near.Let(i);
            int row = RowOfBody(id);
            if (row < 0)
            {
                continue;
            }

            Jolt.BoundingBox bounds = _table.Bodies[row]!.WorldSpaceBounds;
            Vector3 margin = new Vector3(OverlapMargin);
            Bounds part = new Bounds(Vector3.Max(low, bounds.Min - margin), Vector3.Min(high, bounds.Max + margin));
            if (CollideBox(in part, filter))
            {
                found[count] = _table.Map.GetEntity(row);
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// As many fixed steps as the time holds, carrying the rest to the next call, then the moved bodies' places to the transforms
    /// and what touched to <see cref="Contacts"/> and the areas' lists.
    /// </summary>
    public void Step(float seconds)
    {
        long start = TimeManager.GetTimestamp();
        _contactCount = 0;
        _wokeCount = 0;
        _restCount = 0;
        PublishSurfaces();
        Triggers.BeginFrame();
        _frame++;
        _movedCount = 0;
        if (seconds > 0)
        {
            _accumulated += seconds;
        }

        int steps = 0;
        bool parallel = false;
        if (_accumulated + StepTolerance >= StepSeconds)
        {
            if (_added > OptimizeAfter)
            {
                System.OptimizeBroadPhase();
            }

            _added = 0;
            lock (WorldLock)
            {
                while (_accumulated + StepTolerance >= StepSeconds && steps < MaxStepsPerFrame)
                {
                    parallel = StepOnce();
                    _accumulated -= StepSeconds;
                    steps++;
                }
            }

            if (_accumulated + StepTolerance >= StepSeconds)
            {
                double whole = Math.Floor((_accumulated + StepTolerance) / StepSeconds);
                _accumulated -= whole * StepSeconds;
            }

            if (_accumulated < 0)
            {
                _accumulated = 0;
            }

            ReadContacts();
            WriteMoved();
        }

        CheckAreas();

        long end = TimeManager.GetTimestamp();
        _statistics.Bodies = _table.Count;
        _statistics.Awake = (int)System.GetNumActiveBodies(Jolt.BodyType.Rigid);
        _statistics.Shapes = Shapes.Count;
        _statistics.Triggers = Triggers.Count;
        _statistics.LooseTriggers = Triggers.LooseCount;
        _statistics.Joints = Joints.Count;
        _statistics.Steps = steps;
        _statistics.Parallel = parallel;
        _statistics.StepMilliseconds = TimeManager.GetMilliseconds(start, end);
        _statistics.SimulateMilliseconds = _simulate;
        _simulate = 0;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        System.OnContactAdded -= _onAdded;
        System.OnContactRemoved -= _onRemoved;
        System.OnBodyDeactivated -= _onSleep;
        System.OnBodyActivated -= _onWake;
        Joints.Dispose();
        Wheels.Dispose();
        lock (WorldLock)
        {
            System.Dispose();
        }

        _jobs.Dispose();
        ClearCastSpheres();
        _unitBox.Dispose();
        _near.Dispose();
        for (int bits = 0; bits < _layerFilters.Length; bits++)
        {
            _layerFilters[bits].Dispose();
        }

        Shapes.Dispose();
        _layers.Dispose();
    }

    internal int RowOfBody(uint id)
    {
        int row = _rowOfBody[id & BodyIndexMask];
        if (row >= 0 && _table.Ids[row] == id)
        {
            return row;
        }

        return -1;
    }

    internal Jolt.BodyID IdOf(Entity entity)
    {
        return new Jolt.BodyID(_table.Ids[RowOf(entity)]);
    }

    /// <summary>The entity whose body Jolt's id names; none for a body that was removed.</summary>
    internal Entity EntityOf(uint id)
    {
        int row = RowOfBody(id);
        if (row >= 0)
        {
            return _table.Map.GetEntity(row);
        }

        return Entity.None;
    }

    /// <summary>The index of the entity's body in Jolt, which stays while the body does; -1 for an entity with none.</summary>
    internal int IndexOf(Entity entity)
    {
        int row = _table.Map.GetRow(entity);
        if (row < 0)
        {
            return -1;
        }

        return (int)(_table.Ids[row] & BodyIndexMask);
    }

    /// <summary>Whether the body was awake in the last step, or fell asleep in it.</summary>
    internal bool WasRead(Entity entity)
    {
        return _table.ReadSteps[_table.Map.GetRow(entity)] == _step;
    }

    internal Quaternion GetRotation(Entity entity)
    {
        return _table.Rotations[RowOf(entity)];
    }

    /// <summary>A dynamic body is made kinematic, or back, where it is and as fast as it goes.</summary>
    internal void SetKind(Entity entity, BodyKindType kind)
    {
        int row = RowOf(entity);
        Jolt.BodyID id = new Jolt.BodyID(_table.Ids[row]);
        Bodies.SetMotionType(in id, ToMotion(kind), Jolt.Activation.Activate);
        _table.Kinds[row] = kind;
        _table.HasTarget[row] = false;
        _transforms.SetCarrier(entity, CarrierReason.Body, kind != BodyKindType.Static);
    }

    /// <summary>The body at its transform's place in the world, as after a save was laid over the scene.</summary>
    internal void PlaceAtTransform(Entity entity)
    {
        int row = RowOf(entity);
        Vector3 position = _transforms.GetWorldPosition(entity);
        Quaternion rotation = _transforms.GetWorldRotation(entity);
        Place(row, position, rotation);
    }

    private void Place(int row, Vector3 position, Quaternion rotation)
    {
        if (IsSurface(row))
        {
            AddPendingSurface(BoundsAt(row, _table.Positions[row], _table.Rotations[row]));
            AddPendingSurface(BoundsAt(row, position, rotation));
        }

        Jolt.BodyID id = new Jolt.BodyID(_table.Ids[row]);
        Jolt.Activation activation = Jolt.Activation.Activate;
        if (_table.Kinds[row] == BodyKindType.Static)
        {
            activation = Jolt.Activation.DontActivate;
            WakeSleepersOn(row);
        }

        Bodies.SetPositionAndRotation(in id, in position, in rotation, activation);
        _table.PreviousPositions[row] = position;
        _table.PreviousRotations[row] = rotation;
        _table.Positions[row] = position;
        _table.Rotations[row] = rotation;
        _table.HasTarget[row] = false;
    }

    /// <summary>
    /// Adds to each area's list the triangles of every surface whose box meets it, where it stands: what paths are built over; of a
    /// height field only the squares in the area. The bodies are walked once however many areas are asked for.
    /// </summary>
    public void GetSurfaces(ReadOnlySpan<Bounds> areas, ReadOnlySpan<TriangleList> into)
    {
        for (int row = 0; row < _table.Count; row++)
        {
            if (!IsSurface(row))
            {
                continue;
            }

            Bounds box = BoundsAt(row, _table.Positions[row], _table.Rotations[row]);
            Matrix4x4 world = Matrix4x4.CreateFromQuaternion(_table.Rotations[row]);
            world.Translation = _table.Positions[row];
            for (int i = 0; i < areas.Length; i++)
            {
                if (box.Intersects(areas[i]))
                {
                    Shapes.WriteTriangles(_table.Shapes[row], in world, in areas[i], into[i]);
                }
            }
        }
    }

    private bool IsSurface(int row)
    {
        return _table.Obstacles[row] && _table.Layers[row] != PhysicsLayerType.Character;
    }

    private Bounds BoundsAt(int row, Vector3 position, Quaternion rotation)
    {
        Bounds local = Shapes.GetBounds(_table.Shapes[row]);
        Matrix4x4 world = Matrix4x4.CreateFromQuaternion(rotation);
        world.Translation = position;
        return local.Transform(in world);
    }

    private void AddPendingSurface(Bounds box)
    {
        if (_pendingSurfaceCount == _pendingSurfaces.Length)
        {
            Array.Resize(ref _pendingSurfaces, _pendingSurfaces.Length * 2);
        }

        _pendingSurfaces[_pendingSurfaceCount] = box;
        _pendingSurfaceCount++;
    }

    private void AddSurfaceChange(Bounds box)
    {
        if (_surfaceChangeCount == _surfaceChanges.Length)
        {
            Array.Resize(ref _surfaceChanges, _surfaceChanges.Length * 2);
        }

        _surfaceChanges[_surfaceChangeCount] = box;
        _surfaceChangeCount++;
    }

    // What changed between two steps is told at the next; what moves in a step is added to it as it is read.
    private void PublishSurfaces()
    {
        _surfaceChangeCount = 0;
        for (int i = 0; i < _pendingSurfaceCount; i++)
        {
            AddSurfaceChange(_pendingSurfaces[i]);
        }

        _surfacesPlaced = _pendingSurfaceCount;
        _pendingSurfaceCount = 0;
    }

    // One fixed step; true when it ran on the workers.
    private bool StepOnce()
    {
        _step++;
        DriveKinematic();
        Joints.Drive();
        Fluids.Push();
        uint awake = System.GetNumActiveBodies(Jolt.BodyType.Rigid);
        bool parallel = _jobs.CanShare && awake > ParallelBodies;
        long start = TimeManager.GetTimestamp();
        Jolt.PhysicsUpdateError error = _jobs.Update(System, StepSeconds, parallel);
        long end = TimeManager.GetTimestamp();
        _simulate += TimeManager.GetMilliseconds(start, end);
        if (error != Jolt.PhysicsUpdateError.None && !_warned)
        {
            _warned = true;
            _log.Write(LogLevel.Warning, "A step ran out of room for contacts or pairs; some were left out.");
        }

        ReadAwake();
        Wheels.Update();
        return parallel;
    }

    // Targets asked for since the last step go to Jolt; bodies driven last step and not this one are stopped where they arrived.
    private void DriveKinematic()
    {
        for (int i = 0; i < _pendingCount; i++)
        {
            Entity entity = _pending[i];
            int row = _table.Map.GetRow(entity);
            if (row < 0 || !_table.HasTarget[row])
            {
                continue;
            }

            Jolt.BodyID id = new Jolt.BodyID(_table.Ids[row]);
            Vector3 position = _table.TargetPositions[row];
            Quaternion rotation = _table.TargetRotations[row];
            Bodies.MoveKinematic(in id, in position, in rotation, StepSeconds);
            _table.HasTarget[row] = false;
            _table.DrivenSteps[row] = _step;
        }

        for (int i = 0; i < _drivenCount; i++)
        {
            int row = _table.Map.GetRow(_driven[i]);
            if (row < 0 || _table.DrivenSteps[row] == _step)
            {
                continue;
            }

            Jolt.BodyID id = new Jolt.BodyID(_table.Ids[row]);
            Vector3 still = Vector3.Zero;
            Bodies.SetLinearAndAngularVelocity(in id, in still, in still);
        }

        Entity[] driven = _driven;
        _driven = _pending;
        _drivenCount = _pendingCount;
        _pending = driven;
        _pendingCount = 0;
    }

    private unsafe void ReadAwake()
    {
        uint count = System.GetNumActiveBodies(Jolt.BodyType.Rigid);
        if (count > 0)
        {
            Jolt.BodyID* awake = System.GetActiveBodiesUnsafe(Jolt.BodyType.Rigid);
            for (uint i = 0; i < count; i++)
            {
                ReadBody(awake[i].ID);
            }
        }

        for (int i = 0; i < _sleptCount; i++)
        {
            ReadBody(_slept[i]);
        }

        _sleptCount = 0;
    }

    private unsafe void ReadBody(uint id)
    {
        int row = RowOfBody(id);
        if (row < 0 || _table.ReadSteps[row] == _step)
        {
            return;
        }

        Vector3 position;
        Quaternion rotation;
        JoltCalls.JPH_BodyInterface_GetPositionAndRotation(Bodies.Handle, id, &position, &rotation);
        _table.PreviousPositions[row] = _table.Positions[row];
        _table.PreviousRotations[row] = _table.Rotations[row];
        _table.Positions[row] = position;
        _table.Rotations[row] = rotation;
        _table.ReadSteps[row] = _step;
        bool moved = position != _table.PreviousPositions[row] || rotation != _table.PreviousRotations[row];
        if (moved && IsSurface(row))
        {
            AddSurfaceChange(BoundsAt(row, _table.PreviousPositions[row], _table.PreviousRotations[row]));
            AddSurfaceChange(BoundsAt(row, position, rotation));
        }

        if (_table.MovedFrames[row] == _frame)
        {
            return;
        }

        _table.MovedFrames[row] = _frame;
        if (_movedCount == _moved.Length)
        {
            GrowMoved();
        }

        _movedRows[_movedCount] = row;
        _movedCount++;
    }

    // After the steps: the bodies that moved and those an area that moved holds or held, or every body once a new area came.
    private void CheckAreas()
    {
        bool areaMoved = Triggers.Follow();
        if (!Triggers.IsKnown)
        {
            for (int row = 0; row < _table.Count; row++)
            {
                CheckArea(row);
            }

            Triggers.CheckedEveryBody();
            return;
        }

        if (Triggers.IsEmpty)
        {
            return;
        }

        if (areaMoved)
        {
            for (int row = 0; row < _table.Count; row++)
            {
                int index = (int)(_table.Ids[row] & BodyIndexMask);
                if (Triggers.IsTouched(index, _table.Positions[row]))
                {
                    CheckArea(row);
                }
            }
        }

        for (int i = 0; i < _movedCount; i++)
        {
            CheckArea(_movedRows[i]);
        }
    }

    private void CheckArea(int row)
    {
        PhysicsLayerType layer = _table.Layers[row];
        if (layer == PhysicsLayerType.Static || layer == PhysicsLayerType.Debris)
        {
            return;
        }

        int index = (int)(_table.Ids[row] & BodyIndexMask);
        Triggers.Check(index, _table.Map.GetEntity(row), _table.Positions[row]);
    }

    private void WriteMoved()
    {
        for (int i = 0; i < _movedCount; i++)
        {
            int row = _movedRows[i];
            _moved[i] = _table.Map.GetEntity(row);
            _movedPositions[i] = _table.Positions[row];
            _movedRotations[i] = _table.Rotations[row];
        }

        ReadOnlySpan<Entity> moved = new ReadOnlySpan<Entity>(_moved, 0, _movedCount);
        ReadOnlySpan<Vector3> positions = new ReadOnlySpan<Vector3>(_movedPositions, 0, _movedCount);
        ReadOnlySpan<Quaternion> rotations = new ReadOnlySpan<Quaternion>(_movedRotations, 0, _movedCount);
        _transforms.SetWorld(moved, positions, rotations);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void GrowMoved()
    {
        int size = _moved.Length * 2;
        Array.Resize(ref _moved, size);
        Array.Resize(ref _movedRows, size);
        Array.Resize(ref _movedPositions, size);
        Array.Resize(ref _movedRotations, size);
    }

    // Jolt tells of every pair of sub-shapes that began or stopped touching; a pair of bodies is counted, so it begins and ends once.
    // Jolt also ends the contacts of a body that falls asleep and adds them again when it wakes: such a pair dozes instead of ending.
    private void ReadContacts()
    {
        for (int i = 0; i < _rawCount; i++)
        {
            ref RawContact raw = ref _raw[i];
            switch (raw.Type)
            {
                case RawType.Added:
                    AddTouch(in raw);
                    break;
                case RawType.Removed:
                    RemoveTouch(in raw);
                    break;
                case RawType.Slept:
                    if (RowOfBody(raw.A) >= 0)
                    {
                        _asleep[raw.A & BodyIndexMask] = true;
                        Append(ref _restList, ref _restCount, EntityOf(raw.A));
                    }

                    break;
                default:
                    Woke(in raw);
                    break;
            }
        }

        _rawCount = 0;
        CheckWoken();
        if (_sweep)
        {
            Sweep();
        }
    }

    private void AddTouch(in RawContact raw)
    {
        long key = KeyOf(raw.A, raw.B);
        bool exists;
        ref TouchPair pair = ref CollectionsMarshal.GetValueRefOrAddDefault(_pairs, key, out exists);
        if (!exists)
        {
            pair.Count = 1;
            pair.BodyA = raw.A;
            pair.BodyB = raw.B;
            Begin(ref pair, in raw);
            return;
        }

        if (pair.Dozing)
        {
            pair.Dozing = false;
            Undoze(raw.A);
            Undoze(raw.B);
        }

        pair.Count++;
    }

    private void RemoveTouch(in RawContact raw)
    {
        long key = KeyOf(raw.A, raw.B);
        ref TouchPair pair = ref CollectionsMarshal.GetValueRefOrNullRef(_pairs, key);
        if (Unsafe.IsNullRef(ref pair) || pair.Dozing)
        {
            return;
        }

        pair.Count--;
        if (pair.Count > 0)
        {
            return;
        }

        if (pair.Type == TouchType.Contact && IsResting(raw.A) && IsResting(raw.B))
        {
            pair.Dozing = true;
            _dozing[raw.A & BodyIndexMask]++;
            _dozing[raw.B & BodyIndexMask]++;
            return;
        }

        End(in pair);
        _pairs.Remove(key);
    }

    private static void Append(ref Entity[] list, ref int count, Entity entity)
    {
        if (count == list.Length)
        {
            Array.Resize(ref list, count * 2);
        }

        list[count] = entity;
        count++;
    }

    private void Woke(in RawContact raw)
    {
        if (RowOfBody(raw.A) < 0)
        {
            return;
        }

        uint index = raw.A & BodyIndexMask;
        _asleep[index] = false;
        Append(ref _wokeList, ref _wokeCount, EntityOf(raw.A));
        if (_dozing[index] == 0)
        {
            return;
        }

        if (_wokenCount == _woken.Length)
        {
            Array.Resize(ref _woken, _woken.Length * 2);
        }

        _woken[_wokenCount] = raw;
        _wokenCount++;
    }

    // A woken body that went a whole step without touching again what it slept on has parted from it.
    private void CheckWoken()
    {
        int kept = 0;
        for (int i = 0; i < _wokenCount; i++)
        {
            RawContact woke = _woken[i];
            uint index = woke.A & BodyIndexMask;
            if (RowOfBody(woke.A) < 0 || _asleep[index] || _dozing[index] == 0)
            {
                continue;
            }

            if (_step <= woke.Step)
            {
                _woken[kept] = woke;
                kept++;
                continue;
            }

            _checked[index] = _frame;
            _sweep = true;
        }

        _wokenCount = kept;
    }

    // Ends the dozing pairs of bodies that were removed or woke and parted.
    private void Sweep()
    {
        _sweep = false;
        foreach (KeyValuePair<long, TouchPair> entry in _pairs)
        {
            if (!entry.Value.Dozing)
            {
                continue;
            }

            uint a = entry.Value.BodyA;
            uint b = entry.Value.BodyB;
            if (!HasParted(a) && !HasParted(b))
            {
                continue;
            }

            Undoze(a);
            Undoze(b);
            End(entry.Value);
            _pairs.Remove(entry.Key);
        }
    }

    private bool IsResting(uint id)
    {
        int row = RowOfBody(id);
        if (row < 0)
        {
            return false;
        }

        if (_table.Kinds[row] == BodyKindType.Static)
        {
            return true;
        }

        return _asleep[id & BodyIndexMask];
    }

    private bool HasParted(uint id)
    {
        if (RowOfBody(id) < 0)
        {
            return true;
        }

        return _checked[id & BodyIndexMask] == _frame;
    }

    private void Undoze(uint id)
    {
        if (RowOfBody(id) >= 0)
        {
            _dozing[id & BodyIndexMask]--;
        }
    }

    // Jolt leaves bodies asleep on one that goes, so what rested on it is woken to fall. Only a body with dozing pairs held something
    // asleep: what touches an awake body is awake with it; one laid down asleep has none, so once there was one all near is woken. What stands on wheels touches nothing, so with any about all near is woken.
    private void WakeSleepersOn(int row)
    {
        Jolt.BodyID id = new Jolt.BodyID(_table.Ids[row]);
        if (Wheels.Count > 0 && _table.Layers[row] <= PhysicsLayerType.Moving)
        {
            WakeAround(row, WheelMargin);
        }
        else if (_dozing[id.ID & BodyIndexMask] > 0 || _laidAsleep)
        {
            WakeAround(row, WakeMargin);
        }
    }

    private void WakeAround(int row, float reach)
    {
        Jolt.BoundingBox bounds = _table.Bodies[row]!.WorldSpaceBounds;
        Vector3 margin = new Vector3(reach);
        bounds.Min -= margin;
        bounds.Max += margin;
        System.ActivateBodiesInAABox(in bounds, PhysicsLayers.Of(_table.Layers[row]));
    }

    private void Begin(ref TouchPair pair, in RawContact raw)
    {
        int rowA = RowOfBody(raw.A);
        int rowB = RowOfBody(raw.B);
        if (rowA < 0 || rowB < 0)
        {
            pair.Type = TouchType.Ignored;
            return;
        }

        pair.Type = TouchType.Contact;
        pair.A = _table.Map.GetEntity(rowA);
        pair.B = _table.Map.GetEntity(rowB);
        AddContact(new ContactEvent(pair.A, pair.B, raw.Point, raw.Normal, raw.Speed, true));
    }

    private void End(in TouchPair pair)
    {
        if (pair.Type == TouchType.Contact)
        {
            AddContact(new ContactEvent(pair.A, pair.B, Vector3.Zero, Vector3.Zero, 0, false));
        }
    }

    private void AddContact(in ContactEvent contact)
    {
        if (_contactCount == _contacts.Length)
        {
            Array.Resize(ref _contacts, _contacts.Length * 2);
        }

        _contacts[_contactCount] = contact;
        _contactCount++;
    }

    private static long KeyOf(uint a, uint b)
    {
        if (a < b)
        {
            return PairKey.Of((int)a, (int)b);
        }

        return PairKey.Of((int)b, (int)a);
    }

    // Called on whichever thread runs Jolt's narrow phase job; the bodies are locked for reading.
    private void OnContactAdded(Jolt.PhysicsSystem system, in Jolt.Body body1, in Jolt.Body body2, in Jolt.ContactManifold manifold, ref Jolt.ContactSettings settings)
    {
        RawContact raw = new RawContact();
        raw.A = body1.ID.ID;
        raw.B = body2.ID.ID;
        raw.Type = RawType.Added;
        if (manifold.PointCount > 0)
        {
            Vector3 point = manifold.GetWorldSpaceContactPointOn1(0);
            Vector3 normal = manifold.WorldSpaceNormal;
            Vector3 velocity1 = body1.GetPointVelocity(in point);
            Vector3 velocity2 = body2.GetPointVelocity(in point);
            raw.Point = point;
            raw.Normal = normal;
            raw.Speed = MathF.Max(0, Vector3.Dot(velocity1 - velocity2, normal));
        }

        Record(in raw);
    }

    private void OnContactRemoved(Jolt.PhysicsSystem system, ref Jolt.SubShapeIDPair pair)
    {
        RawContact raw = new RawContact();
        raw.A = pair.Body1ID.ID;
        raw.B = pair.Body2ID.ID;
        raw.Type = RawType.Removed;
        Record(in raw);
    }

    private void Record(in RawContact raw)
    {
        lock (_contactLock)
        {
            if (_rawCount == _raw.Length)
            {
                Array.Resize(ref _raw, _raw.Length * 2);
            }

            _raw[_rawCount] = raw;
            _rawCount++;
        }
    }

    // A body that fell asleep moved in the step it slept in, so it is read once more; its contacts doze from now on.
    private void OnBodyDeactivated(Jolt.PhysicsSystem system, in Jolt.BodyID id, ulong userData)
    {
        RawContact raw = new RawContact();
        raw.A = id.ID;
        raw.Type = RawType.Slept;
        lock (_contactLock)
        {
            if (_sleptCount == _slept.Length)
            {
                Array.Resize(ref _slept, _slept.Length * 2);
            }

            _slept[_sleptCount] = id.ID;
            _sleptCount++;
            if (_rawCount == _raw.Length)
            {
                Array.Resize(ref _raw, _raw.Length * 2);
            }

            _raw[_rawCount] = raw;
            _rawCount++;
        }
    }

    // Called in a step, or at once when a body is moved, pushed or added awake.
    private void OnBodyActivated(Jolt.PhysicsSystem system, in Jolt.BodyID id, ulong userData)
    {
        RawContact raw = new RawContact();
        raw.A = id.ID;
        raw.Step = _step;
        raw.Type = RawType.Woke;
        Record(in raw);
    }

    private bool MakeHit(in Ray ray, float distance, in Jolt.RayCastResult result, out RayHit hit)
    {
        hit = default;
        int row = RowOfBody(result.BodyID.ID);
        if (row < 0)
        {
            return false;
        }

        float along = result.Fraction * distance;
        Vector3 point = ray.GetPoint(along);
        Jolt.SubShapeID subShape = new Jolt.SubShapeID(result.subShapeID2);
        hit.Entity = _table.Map.GetEntity(row);
        hit.Point = point;
        hit.Normal = _table.Bodies[row]!.GetWorldSpaceSurfaceNormal(in subShape, in point);
        hit.Distance = along;
        return true;
    }

    private bool CollideBox(in Bounds box, LayerMaskFilter? layers)
    {
        Vector3 scale = box.Extents;
        Matrix4x4 place = Matrix4x4.CreateTranslation(box.Center);
        Vector3 offset = Vector3.Zero;

        // A ground seen from below is touched as well: the box's middle may lie under it.
        Jolt.CollideShapeSettings settings = new Jolt.CollideShapeSettings();
        settings.BackFaceMode = Jolt.BackFaceMode.CollideWithBackFaces;
        _overlaps.Clear();
        return Query.CollideShape(_unitBox, in scale, in place, in settings, in offset, Jolt.CollisionCollectorType.AnyHit, _overlaps, null, layers, _near, null);
    }

    private LayerMaskFilter? FilterFor(LayerMask layers)
    {
        uint bits = layers.Bits & LayerMask.All.Bits;
        if (bits == LayerMask.All.Bits)
        {
            return null;
        }

        return _layerFilters[bits];
    }

    private void ClearCastSpheres()
    {
        foreach (KeyValuePair<float, Jolt.SphereShape> sphere in _castSpheres)
        {
            sphere.Value.Dispose();
        }

        _castSpheres.Clear();
    }

    private Jolt.SphereShape GetCastSphere(float radius)
    {
        Jolt.SphereShape? sphere;
        if (!_castSpheres.TryGetValue(radius, out sphere))
        {
            if (_castSpheres.Count == CastSpheres)
            {
                ClearCastSpheres();
            }

            sphere = new Jolt.SphereShape(radius);
            _castSpheres.Add(radius, sphere);
        }

        return sphere;
    }

    private int RowOf(Entity entity)
    {
        int row = _table.Map.GetRow(entity);
        if (row < 0)
        {
            throw new KeyNotFoundException("The entity has no body.");
        }

        return row;
    }

    private static bool IsWithin(float value, float most)
    {
        return value >= 0 && value <= most;
    }

    private static bool IsWithin(Vector3 value, float most)
    {
        Vector3 size = Vector3.Abs(value);
        return size.X <= most && size.Y <= most && size.Z <= most;
    }

    // What a frame asks of a body: a value Jolt can't take would spoil the body and all it touches, so it is dropped and told once.
    private bool IsTaken(Vector3 value, float most)
    {
        return IsWithin(value, most) || Refuse();
    }

    private bool IsTaken(Quaternion rotation)
    {
        return (Finite.Is(rotation) && rotation.LengthSquared() >= 0.5f) || Refuse();
    }

    private bool Refuse()
    {
        if (!_toldNumbers)
        {
            _toldNumbers = true;
            _log.Write(LogLevel.Error, "A body was asked for a place, a turn, a velocity or an impulse that is no number or beyond all reach; such asks are dropped.");
        }

        return false;
    }

    private static bool TryReach(in Ray ray, ref float distance)
    {
        distance = MathF.Min(distance, MostReach);
        return Finite.Is(distance) && Finite.Is(ray.Origin) && Finite.Is(ray.Direction);
    }

    private Jolt.BodyID MovingIdOf(Entity entity)
    {
        int row = RowOf(entity);
        if (_table.Kinds[row] == BodyKindType.Static)
        {
            throw new InvalidOperationException("A static body does not move.");
        }

        return new Jolt.BodyID(_table.Ids[row]);
    }

    private Jolt.BodyID PushedIdOf(Entity entity)
    {
        int row = RowOf(entity);
        if (_table.Kinds[row] != BodyKindType.Dynamic)
        {
            throw new InvalidOperationException("Only a dynamic body takes an impulse.");
        }

        return new Jolt.BodyID(_table.Ids[row]);
    }

    private static Jolt.MotionType ToMotion(BodyKindType kind)
    {
        switch (kind)
        {
            case BodyKindType.Static:
                return Jolt.MotionType.Static;
            case BodyKindType.Kinematic:
                return Jolt.MotionType.Kinematic;
            default:
                return Jolt.MotionType.Dynamic;
        }
    }

    private struct RawContact
    {
        public uint A;
        public uint B;
        public Vector3 Point;
        public Vector3 Normal;
        public float Speed;
        public int Step;
        public RawType Type;
    }

    private enum RawType : byte
    {
        Added,
        Removed,
        Slept,
        Woke,
    }

    private enum TouchType : byte
    {
        Ignored,
        Contact,
    }

    private struct TouchPair
    {
        public int Count;
        public TouchType Type;
        public bool Dozing;
        public uint BodyA;
        public uint BodyB;
        public Entity A;
        public Entity B;
    }
}
