using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Services.Common;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Physics.Shapes;
using Jolt = JoltPhysicsSharp;

namespace Straylight.Framework.Physics.Joints;

/// <summary>
/// Hinges and sliders between a dynamic body and its parent's body (or the world), driven to a target at a speed: a door's angle,
/// a platform's height. Where a joint was made is 0. A joint holds its target with a stiff spring, and on its way there is turned
/// or pushed at the speed asked for, no faster than its motor's torque or force allows; a free one has no motor. A ball only holds
/// a point of two bodies together, as a trailer hangs on its hitch, and has neither value nor target.
/// </summary>
public sealed class JointTable : IDisposable
{
    private const float AngleTolerance = 0.002f;
    private const float PositionTolerance = 0.001f;
    private const float HoldFrequency = 10;
    private const float HoldDamping = 1;
    private const float SpringDamping = 0.15f;
    private const float DefaultLimit = 100000;

    // Friction is a motor that wants to stand still, as the library's own leaves out the world's Z in its build for Windows.
    private const Jolt.MotorState Friction = Jolt.MotorState.Velocity;

    private readonly PhysicsManager _physics;
    private readonly TransformManager _transforms;
    private readonly HandleMap _map = new HandleMap(32);
    private Jolt.TwoBodyConstraint?[] _constraints;
    private JointKindType[] _kinds;
    private Entity[] _bodies;
    private Entity[] _parents;
    private Vector3[] _points;
    private Vector3[] _axes;
    private float[] _mins;
    private float[] _maxes;
    private float[] _limits;
    private float[] _targets;
    private float[] _speeds;
    private bool[] _moving;
    private Jolt.Shape? _anchorShape;
    private uint _anchor;

    internal JointTable(PhysicsManager physics, TransformManager transforms)
    {
        _physics = physics;
        _transforms = transforms;
        int size = _map.Capacity;
        _constraints = new Jolt.TwoBodyConstraint?[size];
        _kinds = new JointKindType[size];
        _bodies = new Entity[size];
        _parents = new Entity[size];
        _points = new Vector3[size];
        _axes = new Vector3[size];
        _mins = new float[size];
        _maxes = new float[size];
        _limits = new float[size];
        _targets = new float[size];
        _speeds = new float[size];
        _moving = new bool[size];
    }

    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    /// <summary>A hinge for a dynamic body, under <paramref name="parent"/>'s body or, with none, the world.</summary>
    public JointHandle AddHinge(Entity body, Entity parent, in HingeDescription description)
    {
        Check(body, parent, description.Axis, description.Min, description.Max);
        CheckPoint(description.Point);

        Matrix4x4 world = _transforms.GetWorld(body);
        Quaternion turn = _transforms.GetWorldRotation(body);
        Vector3 point = Vector3.Transform(description.Point, world);
        Vector3 axis = Vector3.Normalize(Vector3.Transform(description.Axis, turn));
        Vector3 normal = Perpendicular(axis);
        float min = Math.Clamp(description.Min, -MathF.PI, 0);
        float max = Math.Clamp(description.Max, 0, MathF.PI);
        float torque = Limit(description.MaxTorque);
        Jolt.HingeConstraintSettings settings = new Jolt.HingeConstraintSettings();
        settings.Space = Jolt.ConstraintSpace.WorldSpace;
        settings.Point1 = point;
        settings.Point2 = point;
        settings.HingeAxis1 = axis;
        settings.HingeAxis2 = axis;
        settings.NormalAxis1 = normal;
        settings.NormalAxis2 = normal;
        settings.LimitsMin = min;
        settings.LimitsMax = max;
        float frequency = HoldFrequency;
        float damping = HoldDamping;
        float most = torque;
        Jolt.MotorState state = Jolt.MotorState.Position;
        if (description.IsFree)
        {
            frequency = Math.Clamp(description.Frequency, 0, HoldFrequency);
            damping = SpringDamping;
        }

        if (frequency == 0)
        {
            most = Math.Clamp(description.Friction, 0, DefaultLimit);
            state = Friction;
        }

        settings.MotorSettings = new Jolt.MotorSettings(frequency, damping, DefaultLimit, most);
        Jolt.TwoBodyConstraint constraint = Make(settings, body, parent);
        Jolt.HingeConstraint hinge = (Jolt.HingeConstraint)constraint;
        hinge.MotorState = state;
        return Keep(constraint, JointKindType.Hinge, body, parent, description.Point, description.Axis, min, max, torque);
    }

    /// <summary>A slider for a dynamic body, under <paramref name="parent"/>'s body or, with none, the world.</summary>
    public JointHandle AddSlider(Entity body, Entity parent, in SliderDescription description)
    {
        Check(body, parent, description.Axis, description.Min, description.Max);
        Vector3 point = _transforms.GetWorldPosition(body);
        Quaternion turn = _transforms.GetWorldRotation(body);
        Vector3 axis = Vector3.Normalize(Vector3.Transform(description.Axis, turn));
        Vector3 normal = Perpendicular(axis);
        float min = MathF.Min(description.Min, 0);
        float max = MathF.Max(description.Max, 0);
        float force = Limit(description.MaxForce);
        Jolt.SliderConstraintSettings settings = new Jolt.SliderConstraintSettings();
        settings.Space = Jolt.ConstraintSpace.WorldSpace;
        settings.AutoDetectPoint = false;
        settings.Point1 = point;
        settings.Point2 = point;
        settings.SliderAxis1 = axis;
        settings.SliderAxis2 = axis;
        settings.NormalAxis1 = normal;
        settings.NormalAxis2 = normal;
        settings.LimitsMin = min;
        settings.LimitsMax = max;
        float most = force;
        Jolt.MotorState state = Jolt.MotorState.Position;
        if (description.IsFree)
        {
            most = Math.Clamp(description.Friction, 0, DefaultLimit);
            state = Friction;
        }

        settings.MotorSettings = new Jolt.MotorSettings(HoldFrequency, HoldDamping, most, DefaultLimit);
        Jolt.TwoBodyConstraint constraint = Make(settings, body, parent);
        Jolt.SliderConstraint slider = (Jolt.SliderConstraint)constraint;
        slider.MotorState = state;
        return Keep(constraint, JointKindType.Slider, body, parent, Vector3.Zero, description.Axis, min, max, force);
    }

    /// <summary>Holds the point of the body, in its space, where it is now on <paramref name="parent"/>'s body or, with none, the world.</summary>
    public JointHandle AddBall(Entity body, Entity parent, Vector3 point)
    {
        Check(body, parent, Vector3.UnitY, 0, 0);
        CheckPoint(point);
        Matrix4x4 world = _transforms.GetWorld(body);
        Vector3 held = Vector3.Transform(point, world);
        Jolt.PointConstraintSettings settings = new Jolt.PointConstraintSettings();
        settings.Space = Jolt.ConstraintSpace.WorldSpace;
        settings.Point1 = held;
        settings.Point2 = held;
        Jolt.TwoBodyConstraint constraint = Make(settings, body, parent);
        return Keep(constraint, JointKindType.Ball, body, parent, point, Vector3.UnitY, 0, 0, 0);
    }

    public bool Contains(JointHandle joint)
    {
        return _map.Contains(joint.Value);
    }

    /// <summary>Drives the joint to the value (radians for a hinge, metres for a slider, within its limits) at the speed a second; a speed of 0 goes at once.</summary>
    public void SetTarget(JointHandle joint, float value, float speed)
    {
        int slot = SlotOf(joint);
        if (!Finite.Is(value) || !Finite.Is(speed) || _kinds[slot] == JointKindType.Ball)
        {
            return;
        }

        _targets[slot] = Math.Clamp(value, _mins[slot], _maxes[slot]);
        _speeds[slot] = MathF.Max(speed, 0);
        _moving[slot] = true;
        Wake(_bodies[slot]);
    }

    /// <summary>The angle or the distance from where the joint was made.</summary>
    public float GetValue(JointHandle joint)
    {
        return ValueOf(SlotOf(joint));
    }

    public float GetTarget(JointHandle joint)
    {
        return _targets[SlotOf(joint)];
    }

    public float GetSpeed(JointHandle joint)
    {
        return _speeds[SlotOf(joint)];
    }

    public bool IsAtTarget(JointHandle joint)
    {
        return !_moving[SlotOf(joint)];
    }

    public JointKindType GetKind(JointHandle joint)
    {
        return _kinds[SlotOf(joint)];
    }

    public Entity GetBody(JointHandle joint)
    {
        return _bodies[SlotOf(joint)];
    }

    public Entity GetParent(JointHandle joint)
    {
        return _parents[SlotOf(joint)];
    }

    /// <summary>What the joint was made with: a hinge's point and axis and its limits in radians, a slider's axis and limits in metres.</summary>
    public void GetDescription(JointHandle joint, out Vector3 point, out Vector3 axis, out float min, out float max, out float limit)
    {
        int slot = SlotOf(joint);
        point = _points[slot];
        axis = _axes[slot];
        min = _mins[slot];
        max = _maxes[slot];
        limit = _limits[slot];
    }

    /// <summary>Takes the joint away and wakes what it held, so a body hung on it falls.</summary>
    public void Remove(JointHandle joint)
    {
        int slot = _map.GetSlot(joint.Value);
        if (slot < 0)
        {
            return;
        }

        Jolt.TwoBodyConstraint? constraint = _constraints[slot];
        if (constraint is not null)
        {
            _physics.System.RemoveConstraint(constraint);
            constraint.Dispose();
        }

        Wake(_bodies[slot]);
        Wake(_parents[slot]);

        int gap;
        int moved;
        _map.Remove(joint.Value, out gap, out moved);
        _constraints[gap] = _constraints[moved];
        _kinds[gap] = _kinds[moved];
        _bodies[gap] = _bodies[moved];
        _parents[gap] = _parents[moved];
        _points[gap] = _points[moved];
        _axes[gap] = _axes[moved];
        _mins[gap] = _mins[moved];
        _maxes[gap] = _maxes[moved];
        _limits[gap] = _limits[moved];
        _targets[gap] = _targets[moved];
        _speeds[gap] = _speeds[moved];
        _moving[gap] = _moving[moved];
        _constraints[moved] = null;
    }

    public void Dispose()
    {
        for (int slot = 0; slot < _map.Count; slot++)
        {
            _constraints[slot]?.Dispose();
            _constraints[slot] = null;
        }

        _anchorShape?.Dispose();
    }

    private void Wake(Entity entity)
    {
        if (entity.IsNone || !_physics.HasBody(entity))
        {
            return;
        }

        Jolt.BodyID id = _physics.IdOf(entity);
        _physics.Bodies.ActivateBody(in id);
    }

    /// <summary>Before a body goes: the joints it hangs on or that hang on it.</summary>
    internal void RemoveOf(Entity entity)
    {
        int slot = 0;
        while (slot < _map.Count)
        {
            if (_bodies[slot] == entity || _parents[slot] == entity)
            {
                Handle handle = _map.GetHandle(slot);
                Remove(new JointHandle(handle));
                continue;
            }

            slot++;
        }
    }

    // Before each step: a moving joint's motor is set to turn or push at the speed, no further than the target in one step.
    internal void Drive()
    {
        for (int slot = 0; slot < _map.Count; slot++)
        {
            if (!_moving[slot])
            {
                continue;
            }

            float left = _targets[slot] - ValueOf(slot);
            float tolerance = PositionTolerance;
            if (_kinds[slot] == JointKindType.Hinge)
            {
                tolerance = AngleTolerance;
            }

            if (MathF.Abs(left) <= tolerance || _speeds[slot] <= 0)
            {
                Hold(slot);
                continue;
            }

            float speed = MathF.Min(_speeds[slot], MathF.Abs(left) / PhysicsManager.StepSeconds);
            float velocity = MathF.CopySign(speed, left);
            Jolt.TwoBodyConstraint constraint = _constraints[slot]!;
            if (_kinds[slot] == JointKindType.Hinge)
            {
                Jolt.HingeConstraint hinge = (Jolt.HingeConstraint)constraint;
                hinge.MotorState = Jolt.MotorState.Velocity;
                hinge.TargetAngularVelocity = velocity;
            }
            else
            {
                Jolt.SliderConstraint slider = (Jolt.SliderConstraint)constraint;
                slider.MotorState = Jolt.MotorState.Velocity;
                slider.TargetVelocity = velocity;
            }

            Wake(_bodies[slot]);
        }
    }

    private void Hold(int slot)
    {
        _moving[slot] = false;
        Jolt.TwoBodyConstraint constraint = _constraints[slot]!;
        if (_kinds[slot] == JointKindType.Hinge)
        {
            Jolt.HingeConstraint hinge = (Jolt.HingeConstraint)constraint;
            hinge.MotorState = Jolt.MotorState.Position;
            hinge.TargetAngle = _targets[slot];
        }
        else
        {
            Jolt.SliderConstraint slider = (Jolt.SliderConstraint)constraint;
            slider.MotorState = Jolt.MotorState.Position;
            slider.TargetPosition = _targets[slot];
        }
    }

    private float ValueOf(int slot)
    {
        Jolt.TwoBodyConstraint constraint = _constraints[slot]!;
        if (_kinds[slot] == JointKindType.Hinge)
        {
            Jolt.HingeConstraint hinge = (Jolt.HingeConstraint)constraint;
            return hinge.CurrentAngle;
        }

        if (_kinds[slot] == JointKindType.Ball)
        {
            return 0;
        }

        Jolt.SliderConstraint slider = (Jolt.SliderConstraint)constraint;
        return slider.CurrentPosition;
    }

    private static void CheckPoint(Vector3 point)
    {
        if (!Finite.Is(point) || point.LengthSquared() > ShapeTable.MostSize * ShapeTable.MostSize)
        {
            throw new ArgumentException("A joint's point is within 10 km of its body.", nameof(point));
        }
    }

    private static void Check(Entity body, Entity parent, Vector3 axis, float min, float max)
    {
        if (body == parent)
        {
            throw new ArgumentException("A joint hangs a body on another one or on the world, not on itself.", nameof(parent));
        }

        float length = axis.LengthSquared();
        if (!Finite.Is(length) || length < 1e-12f)
        {
            throw new ArgumentException("A joint's axis points some way.", nameof(axis));
        }

        if (!Finite.Is(min) || !Finite.Is(max))
        {
            throw new ArgumentException("A joint's limits are numbers.", nameof(min));
        }
    }

    private Jolt.TwoBodyConstraint Make(Jolt.TwoBodyConstraintSettings settings, Entity body, Entity parent)
    {
        if (_physics.GetKind(body) != BodyKindType.Dynamic)
        {
            throw new InvalidOperationException("A joint moves a dynamic body.");
        }

        Jolt.BodyID child = _physics.IdOf(body);
        Jolt.BodyID holder;
        if (parent.IsNone)
        {
            holder = new Jolt.BodyID(GetAnchor());
        }
        else
        {
            holder = _physics.IdOf(parent);
        }

        Jolt.BodyLockInterface locks = _physics.Locks;
        Jolt.BodyLockWrite holderLock;
        locks.LockWrite(in holder, out holderLock);
        Jolt.BodyLockWrite childLock;
        locks.LockWrite(in child, out childLock);
        try
        {
            Jolt.Body? holderBody = holderLock.Body;
            Jolt.Body? childBody = childLock.Body;
            if (holderBody is null || childBody is null)
            {
                throw new InvalidOperationException("A joint's bodies are in the physics world.");
            }

            Jolt.TwoBodyConstraint constraint = settings.CreateConstraint(in holderBody, in childBody);
            _physics.System.AddConstraint(constraint);
            return constraint;
        }
        finally
        {
            locks.UnlockWrite(in childLock);
            locks.UnlockWrite(in holderLock);
        }
    }

    // A still body with no shape at the origin, which joints to the world hang on.
    private uint GetAnchor()
    {
        if (_anchorShape is not null)
        {
            return _anchor;
        }

        Vector3 origin = Vector3.Zero;
        Quaternion identity = Quaternion.Identity;
        Jolt.EmptyShapeSettings shapeSettings = new Jolt.EmptyShapeSettings(in origin);
        _anchorShape = shapeSettings.Create();
        shapeSettings.Dispose();
        Jolt.BodyCreationSettings settings = new Jolt.BodyCreationSettings(_anchorShape, in origin, in identity, Jolt.MotionType.Static, PhysicsLayers.Of(PhysicsLayerType.Static));
        Jolt.BodyID id = _physics.Bodies.CreateAndAddBody(settings, Jolt.Activation.DontActivate);
        settings.Dispose();
        _anchor = id.ID;
        return _anchor;
    }

    private JointHandle Keep(Jolt.TwoBodyConstraint constraint, JointKindType kind, Entity body, Entity parent, Vector3 point, Vector3 axis, float min, float max, float limit)
    {
        Handle handle = _map.Add();
        if (_constraints.Length < _map.Capacity)
        {
            Grow(_map.Capacity);
        }

        int slot = _map.Count - 1;
        _constraints[slot] = constraint;
        _kinds[slot] = kind;
        _bodies[slot] = body;
        _parents[slot] = parent;
        _points[slot] = point;
        _axes[slot] = axis;
        _mins[slot] = min;
        _maxes[slot] = max;
        _limits[slot] = limit;
        _targets[slot] = 0;
        _speeds[slot] = 0;
        _moving[slot] = false;
        return new JointHandle(handle);
    }

    private int SlotOf(JointHandle joint)
    {
        int slot = _map.GetSlot(joint.Value);
        if (slot < 0)
        {
            throw new KeyNotFoundException("The joint was removed.");
        }

        return slot;
    }

    private static float Limit(float limit)
    {
        if (limit > 0 && Finite.Is(limit))
        {
            return limit;
        }

        return DefaultLimit;
    }

    private static Vector3 Perpendicular(Vector3 axis)
    {
        Vector3 other = Vector3.UnitX;
        if (MathF.Abs(axis.X) > 0.9f)
        {
            other = Vector3.UnitY;
        }

        Vector3 normal = Vector3.Cross(axis, other);
        return Vector3.Normalize(normal);
    }

    private void Grow(int size)
    {
        Array.Resize(ref _constraints, size);
        Array.Resize(ref _kinds, size);
        Array.Resize(ref _bodies, size);
        Array.Resize(ref _parents, size);
        Array.Resize(ref _points, size);
        Array.Resize(ref _axes, size);
        Array.Resize(ref _mins, size);
        Array.Resize(ref _maxes, size);
        Array.Resize(ref _limits, size);
        Array.Resize(ref _targets, size);
        Array.Resize(ref _speeds, size);
        Array.Resize(ref _moving, size);
    }
}
