using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Layers;
using Jolt = JoltPhysicsSharp;

namespace Straylight.Framework.Physics.Wheels;

/// <summary>
/// Dynamic bodies that stand, roll and steer on wheels: Jolt's vehicle constraint a row. They face +Z with their left at +X; the
/// wheels are given front axle first, left before right. Each spring is made from the share of the mass its wheel carries, so a
/// body rests where it was drawn. One asleep on ground that does not move rests: its constraint is taken out of the steps until
/// something wakes it, so hundreds of them cost nothing.
/// </summary>
public sealed class WheeledTable : IDisposable
{
    public const int MostWheels = 8;

    private const float Gravity = 9.81f;
    private const float AxleTolerance = 0.01f;
    private const float LeastLength = 0.05f;
    private const float FlatTyre = 0.05f;
    private const float GroundFriction = 0.5f;
    private const float PastTopSpeed = 1.1f;
    private const float ClutchSlip = 0.03f;
    private const float LeanStiffness = 1000;
    private const float LeanDamping = 50;
    private const float LeanTread = 0.25f;
    private const float MostLeanOver = MathF.PI / 3;
    private const float SteersFrom = 0.1f;
    private const float StandingSpeed = 0.5f;

    private static readonly Vector2[] FlatPull = { new Vector2(0, 1), new Vector2(0.45f, 1), new Vector2(1, 0.45f) };

    private readonly PhysicsManager _physics;
    private readonly EntityMap _map = new EntityMap(16);
    private Row[] _rows;
    private Jolt.WheelWV[] _wheels;
    private WheelDescription[] _descriptions;
    private Entity[] _awake;
    private int _awakeCount;
    private int _listening;

    internal WheeledTable(PhysicsManager physics)
    {
        _physics = physics;
        _rows = new Row[_map.Capacity];
        _wheels = new Jolt.WheelWV[_map.Capacity * MostWheels];
        _descriptions = new WheelDescription[_map.Capacity * MostWheels];
        _awake = new Entity[_map.Capacity];
    }

    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    /// <summary>How many are part of the steps: those awake, and those asleep on ground that may move.</summary>
    public int Listening
    {
        get
        {
            return _listening;
        }
    }

    /// <summary>The bodies awake after the last step.</summary>
    public ReadOnlySpan<Entity> Awake
    {
        get
        {
            return new ReadOnlySpan<Entity>(_awake, 0, _awakeCount);
        }
    }

    public bool Has(Entity body)
    {
        return _map.Has(body);
    }

    /// <summary>Puts a dynamic body on wheels, 1 to 8 of them.</summary>
    public void Add(Entity body, in WheeledDescription description, ReadOnlySpan<WheelDescription> wheels)
    {
        Check(in description, wheels);
        if (_physics.GetKind(body) != BodyKindType.Dynamic || _map.Has(body))
        {
            throw new InvalidOperationException("Only a dynamic body goes on wheels, and once.");
        }

        Jolt.VehicleConstraint constraint;
        Jolt.BodyID id = _physics.IdOf(body);
        Jolt.BodyLockWrite hold;
        _physics.Locks.LockWrite(in id, out hold);
        try
        {
            Jolt.Body held = hold.Body ?? throw new InvalidOperationException("A body on wheels is in the physics world.");
            constraint = Make(held, in description, wheels);
        }
        finally
        {
            _physics.Locks.UnlockWrite(in hold);
        }

        float roundness = FlatTyre;
        if (description.LeanAngle > 0)
        {
            roundness = 1;
        }

        Jolt.VehicleCollisionTester tester = new Jolt.VehicleCollisionTesterCastCylinder(PhysicsLayers.Wheel, roundness);
        constraint.SetVehicleCollisionTester(tester);
        _physics.System.AddConstraint(constraint);
        _physics.System.AddStepListener(constraint);

        int row = _map.Add(body);
        if (_rows.Length < _map.Capacity)
        {
            Grow(_map.Capacity);
        }

        ref Row kept = ref _rows[row];
        kept = new Row();
        kept.Constraint = constraint;
        kept.Tester = tester;
        kept.Controller = constraint.GetController<Jolt.WheeledVehicleController>();
        kept.Engine = kept.Controller.Engine;
        kept.IdleRpm = description.IdleRpm;
        kept.WheelCount = wheels.Length;
        kept.Grip = description.Grip;
        kept.SlideGrip = description.SlideGrip;
        kept.GripScale = 1;
        kept.IsListening = true;
        _listening++;
        int first = row * MostWheels;
        for (int i = 0; i < wheels.Length; i++)
        {
            _wheels[first + i] = constraint.GetWheel<Jolt.WheelWV>(i);
            _descriptions[first + i] = wheels[i];
            kept.SteerAngle = MathF.Max(kept.SteerAngle, wheels[i].SteerAngle);
        }

        kept.Base = wheels[0].Position.Z - wheels[wheels.Length - 1].Position.Z;
    }

    /// <summary>Takes the wheels off; the body stays. A body without any is skipped.</summary>
    public void Remove(Entity body)
    {
        int row;
        int moved;
        if (!_map.Remove(body, out row, out moved))
        {
            return;
        }

        Free(ref _rows[row]);
        _rows[row] = _rows[moved];
        _rows[moved] = new Row();
        Array.Copy(_wheels, moved * MostWheels, _wheels, row * MostWheels, MostWheels);
        Array.Copy(_descriptions, moved * MostWheels, _descriptions, row * MostWheels, MostWheels);
        Array.Clear(_wheels, moved * MostWheels, MostWheels);
        _awakeCount = CopyWithout(_awake, _awakeCount, body);
    }

    /// <summary>
    /// What is asked of it until asked again: the pull (-1 back to 1 forward), the lock (-1 left to 1 right) and the brakes (0 to 1).
    /// A pull, and anything asked that is not as before, wakes it.
    /// </summary>
    public void SetInput(Entity body, float forward, float right, float brake, float handBrake)
    {
        ref Row row = ref RowOf(body);
        Vector4 input = new Vector4(Within(forward, -1), Within(right, -1), Within(brake, 0), Within(handBrake, 0));
        if (input == row.Input && input.X == 0)
        {
            return;
        }

        row.Input = input;
        row.Controller.SetDriverInput(input.X, input.Y, input.Z, input.W);
        Listen(ref row);
        _physics.Wake(body);
    }

    /// <summary>The share of its grip it has, 0.1 to 1.5, such as on a wet road.</summary>
    public void SetGrip(Entity body, float scale)
    {
        ref Row row = ref RowOf(body);
        scale = Math.Clamp(scale, 0.1f, 1.5f);
        if (row.GripScale == scale || !Finite.Is(scale))
        {
            return;
        }

        row.GripScale = scale;
        Jolt.LinearCurve along = CurveAlong(row.Grip * scale, row.SlideGrip);
        Jolt.LinearCurve across = CurveAcross(row.Grip * scale, row.SlideGrip);
        int first = _map.GetRow(body) * MostWheels;
        for (int i = 0; i < row.WheelCount; i++)
        {
            Jolt.WheelSettingsWV settings = _wheels[first + i].Settings;
            settings.LongitudinalFriction = along;
            settings.LateralFriction = across;
        }

        along.Dispose();
        across.Dispose();
    }

    /// <summary>
    /// Whether it is put on its way by <see cref="PhysicsManager.MoveKinematic"/> instead of its engine; its wheels then roll and
    /// steer as the road it passes asks.
    /// </summary>
    public void SetDirected(Entity body, bool directed)
    {
        ref Row row = ref RowOf(body);
        if (row.IsDirected == directed)
        {
            return;
        }

        row.IsDirected = directed;
        BodyKindType kind = BodyKindType.Dynamic;
        if (directed)
        {
            kind = BodyKindType.Kinematic;
        }

        row.Input = Vector4.Zero;
        row.Controller.SetDriverInput(0, 0, 0, 0);
        Listen(ref row);
        _physics.SetKind(body, kind);
    }

    public bool IsDirected(Entity body)
    {
        return RowOf(body).IsDirected;
    }

    /// <summary>Asleep on ground that does not move, and out of the steps.</summary>
    public bool IsResting(Entity body)
    {
        return !RowOf(body).IsListening;
    }

    /// <summary>Metres a second along its nose, less than 0 backwards.</summary>
    public float GetSpeed(Entity body)
    {
        Vector3 velocity = _physics.GetVelocity(body);
        Vector3 nose = Vector3.Transform(Vector3.UnitZ, _physics.GetRotation(body));
        return Vector3.Dot(velocity, nose);
    }

    public int GetWheelCount(Entity body)
    {
        return RowOf(body).WheelCount;
    }

    /// <summary>What each wheel does after the last step, in the order they were given, as many as <paramref name="states"/> holds.</summary>
    public void GetWheels(Entity body, Span<WheelState> states)
    {
        ref Row row = ref RowOf(body);
        int first = _map.GetRow(body) * MostWheels;
        int count = Math.Min(row.WheelCount, states.Length);
        for (int i = 0; i < count; i++)
        {
            Jolt.WheelWV wheel = _wheels[first + i];
            ref readonly WheelDescription description = ref _descriptions[first + i];
            ref WheelState state = ref states[i];
            state = new WheelState();
            Vector3 down = Down(in description);
            float length = wheel.SuspensionLength;
            state.Position = description.Position + down * (length - LeastLength - description.Travel);
            Quaternion steered = Quaternion.CreateFromAxisAngle(-down, wheel.SteerAngle);
            Quaternion rolled = Quaternion.CreateFromAxisAngle(Vector3.UnitX, wheel.RotationAngle);
            state.Rotation = steered * rolled;
            state.SpinSpeed = wheel.AngularVelocity;
            if (!wheel.HasContact)
            {
                continue;
            }

            state.HasContact = true;
            state.Ground = _physics.EntityOf(wheel.ContactBodyID.ID);
            state.ContactPoint = wheel.ContactPosition;
            state.ContactNormal = wheel.ContactNormal;
            state.Load = wheel.SuspensionLambda / PhysicsManager.StepSeconds;
            Vector3 passed = _physics.GetPointVelocity(body, state.ContactPoint) - wheel.ContactPointVelocity;
            state.SlipAlong = state.SpinSpeed * description.Radius - Vector3.Dot(passed, wheel.ContactLongitudinal);
            state.SlipAcross = Vector3.Dot(passed, wheel.ContactLateral);
        }
    }

    public void Dispose()
    {
        for (int row = 0; row < _map.Count; row++)
        {
            Free(ref _rows[row]);
        }
    }

    // After each step: what woke takes part in the next, what fell asleep on still ground no longer does.
    internal void Update()
    {
        _awakeCount = 0;
        ReadOnlySpan<Entity> bodies = _map.Entities;
        for (int i = 0; i < bodies.Length; i++)
        {
            ref Row row = ref _rows[i];
            if (!_physics.WasRead(bodies[i]))
            {
                if (row.IsListening && row.Input.X == 0 && StandsStill(i))
                {
                    Rest(ref row);
                }

                continue;
            }

            Listen(ref row);
            _awake[_awakeCount] = bodies[i];
            _awakeCount++;
            if (row.IsDirected)
            {
                Roll(bodies[i], i);
            }
            else if (row.Input.X == 0)
            {
                Idle(bodies[i], ref row);
            }
        }
    }

    private void Listen(ref Row row)
    {
        if (row.IsListening)
        {
            return;
        }

        row.IsListening = true;
        _listening++;
        row.Constraint.Enabled = true;
        _physics.System.AddStepListener(row.Constraint);
    }

    private void Rest(ref Row row)
    {
        row.IsListening = false;
        _listening--;
        row.Constraint.Enabled = false;
        _physics.System.RemoveStepListener(row.Constraint);
    }

    // An engine nobody asks for a pull turns on for seconds after its wheels stand, and Jolt lets no body sleep over one that does.
    private void Idle(Entity body, ref Row row)
    {
        Vector3 velocity = _physics.GetVelocity(body);
        if (velocity.LengthSquared() < StandingSpeed * StandingSpeed)
        {
            row.Engine.CurrentRPM = row.IdleRpm;
        }
    }

    // Whether no wheel stands on what may move: such ground wakes the body through its wheels, so they stay in the steps.
    private bool StandsStill(int row)
    {
        int first = row * MostWheels;
        for (int i = 0; i < _rows[row].WheelCount; i++)
        {
            Jolt.WheelWV wheel = _wheels[first + i];
            if (!wheel.HasContact)
            {
                continue;
            }

            Entity ground = _physics.EntityOf(wheel.ContactBodyID.ID);
            if (!ground.IsNone && _physics.GetKind(ground) != BodyKindType.Static)
            {
                return false;
            }
        }

        return true;
    }

    // Jolt does not roll the wheels of a body that is put on its way, so they are given the speed and the lock of the road passed.
    private void Roll(Entity body, int index)
    {
        ref Row row = ref _rows[index];
        float speed = GetSpeed(body);
        float right = row.Input.Y;
        if (MathF.Abs(speed) > SteersFrom && row.SteerAngle > 0)
        {
            float angle = MathF.Atan(row.Base * _physics.GetAngularVelocity(body).Y / speed);
            right = Within(-angle / row.SteerAngle, -1);
        }

        row.Input = new Vector4(0, right, 0, 0);
        row.Controller.SetDriverInput(0, right, 0, 0);
        int first = index * MostWheels;
        for (int i = 0; i < row.WheelCount; i++)
        {
            _wheels[first + i].AngularVelocity = speed / _descriptions[first + i].Radius;
        }
    }

    private static Jolt.VehicleConstraint Make(Jolt.Body body, in WheeledDescription description, ReadOnlySpan<WheelDescription> wheels)
    {
        Jolt.MotionProperties motion = body.MotionProperties;
        float mass = 1 / motion.InverseMassUnchecked;
        Quaternion back = Quaternion.Conjugate(body.Rotation);
        Vector3 middle = Vector3.Transform(body.CenterOfMassPosition - body.Position, back);
        Span<float> shares = stackalloc float[MostWheels];
        ShareMass(mass, middle.Z, wheels, shares);

        Jolt.VehicleConstraintSettings settings = new Jolt.VehicleConstraintSettings();
        Jolt.WheeledVehicleControllerSettings controller = MakeController(in description, in motion);
        Jolt.LinearCurve along = CurveAlong(description.Grip, description.SlideGrip);
        Jolt.LinearCurve across = CurveAcross(description.Grip, description.SlideGrip);
        Jolt.WheelSettings[] made = new Jolt.WheelSettings[wheels.Length];
        for (int i = 0; i < wheels.Length; i++)
        {
            made[i] = MakeWheel(in wheels[i], shares[i], along, across);
            if (description.LeanAngle > 0)
            {
                // A leaning tyre rolls on a line: on its whole width it stands off its middle, and Jolt pushes the body sideways to hold it.
                made[i].Width *= LeanTread;
            }
        }

        int drivenAxles = 0;
        List<Jolt.VehicleAntiRollBar> bars = new List<Jolt.VehicleAntiRollBar>();
        for (int i = 0; i < wheels.Length; i += AxleWheels(wheels, i))
        {
            int right = i + AxleWheels(wheels, i) - 1;
            int left = i;
            if (right == left)
            {
                left = -1;
            }
            else if (description.AntiRoll > 0)
            {
                Jolt.VehicleAntiRollBar bar = new Jolt.VehicleAntiRollBar();
                bar.LeftWheel = left;
                bar.RightWheel = right;
                bar.Stiffness = GetBarStiffness(description.AntiRoll, in wheels[left], shares[left]);
                bars.Add(bar);
            }

            if (wheels[right].Driven && description.Torque > 0)
            {
                controller.AddDifferential(left, right);
                drivenAxles++;
            }
        }

        for (int i = 0; i < drivenAxles; i++)
        {
            Jolt.VehicleDifferentialSettings differential = controller.GetDifferential(i);
            float radius = wheels[differential.RightWheel].Radius;
            differential.DifferentialRatio = description.RedlineRpm * MathF.PI / 30 * radius / (description.TopSpeed * PastTopSpeed);
            differential.EngineTorqueRatio = 1f / drivenAxles;
            // Jolt's limited slip gives all the pull to the wheel that turns less, and at a crawl throws it from one to the other.
            differential.LimitedSlipRatio = float.MaxValue;
            controller.SetDifferential(i, differential);
        }

        settings.Up = Vector3.UnitY;
        settings.Forward = Vector3.UnitZ;
        settings.Wheels = made;
        settings.AntiRollBars = bars.ToArray();
        settings.Controller = controller;
        if (description.LeanAngle > 0)
        {
            settings.MaxPitchRollAngle = MostLeanOver;
        }

        Jolt.VehicleConstraint constraint = new Jolt.VehicleConstraint(body, settings);
        for (int i = 0; i < made.Length; i++)
        {
            made[i].Dispose();
        }

        controller.Dispose();
        along.Dispose();
        across.Dispose();
        return constraint;
    }

    private static Jolt.WheeledVehicleControllerSettings MakeController(in WheeledDescription description, in Jolt.MotionProperties motion)
    {
        bool leans = description.LeanAngle > 0;
        Jolt.WheeledVehicleControllerSettings controller;
        if (leans)
        {
            // Jolt's own spring suits its own motorcycle and throws a lighter one over; this one is several times as stiff as the pull of
            // a corner, or the body would lean late and not far enough.
            float inertia = RollInertia(in motion);
            Jolt.MotorcycleControllerSettings leaning = new Jolt.MotorcycleControllerSettings();
            leaning.MaxLeanAngle = description.LeanAngle;
            leaning.LeanSpringConstant = LeanStiffness * inertia;
            leaning.LeanSpringDamping = LeanDamping * inertia;
            controller = leaning;
        }
        else
        {
            controller = new Jolt.WheeledVehicleControllerSettings();
        }

        ReadOnlySpan<Vector2> pull = description.TorqueCurve.Span;
        if (pull.IsEmpty)
        {
            pull = FlatPull;
        }

        Jolt.LinearCurve curve = new Jolt.LinearCurve();
        for (int i = 0; i < pull.Length; i++)
        {
            curve.AddPoint(in pull[i]);
        }

        Jolt.VehicleEngineSettings engine = controller.Engine;
        engine.MaxTorque = description.Torque;
        engine.MinRPM = description.IdleRpm;
        engine.MaxRPM = description.RedlineRpm;
        engine.NormalizedTorque = curve;
        engine.AngularDamping = 0.05f;
        engine.Inertia = leans ? 0.15f : 0.5f;
        controller.Engine = engine;
        curve.Dispose();

        Jolt.VehicleTransmissionSettings transmission = controller.Transmission;
        transmission.Mode = Jolt.TransmissionMode.Auto;
        transmission.GearRatios = new float[] { 1 };
        transmission.ReverseGearRatios = new float[] { -1 };
        transmission.SwitchTime = 0.1f;
        transmission.ClutchReleaseTime = 0.1f;
        transmission.SwitchLatency = 0;
        transmission.ShiftUpRPM = description.RedlineRpm * 0.7f;
        transmission.ShiftDownRPM = description.RedlineRpm * 0.35f;
        transmission.ClutchStrength = description.Torque / (ClutchSlip * description.RedlineRpm * MathF.PI / 30);
        controller.Transmission = transmission;
        return controller;
    }

    private static Jolt.WheelSettingsWV MakeWheel(in WheelDescription description, float mass, Jolt.LinearCurve along, Jolt.LinearCurve across)
    {
        float stiffness;
        float damping;
        GetSpring(in description, mass, out stiffness, out damping);
        Vector3 down = Down(in description);
        float rest = LeastLength + description.Travel;
        Jolt.WheelSettingsWV wheel = new Jolt.WheelSettingsWV();
        wheel.Position = description.Position - down * rest;
        wheel.SuspensionDirection = down;
        wheel.SteeringAxis = -down;
        wheel.WheelUp = Vector3.UnitY;
        wheel.WheelForward = Vector3.UnitZ;
        wheel.SuspensionMinLength = LeastLength;
        wheel.SuspensionMaxLength = rest + (Gravity * mass / stiffness);
        wheel.SuspensionPreloadLength = 0;
        wheel.SuspensionSpring = new Jolt.SpringSettings(Jolt.SpringMode.StiffnessAndDamping, stiffness, damping);
        wheel.Radius = description.Radius;
        wheel.Width = description.Width;
        wheel.Inertia = description.Inertia;
        wheel.MaxSteerAngle = description.SteerAngle;
        wheel.MaxBrakeTorque = description.BrakeTorque;
        wheel.MaxHandBrakeTorque = description.HandBrakeTorque;
        wheel.LongitudinalFriction = along;
        wheel.LateralFriction = across;
        return wheel;
    }

    private static void GetSpring(in WheelDescription description, float mass, out float stiffness, out float damping)
    {
        float turning = MathF.Tau * description.Frequency;
        stiffness = mass * turning * turning;
        damping = 2 * description.Damping * MathF.Sqrt(stiffness * mass);
    }

    // Jolt lays the bar's push on the wheel's spring as a speed, not as a force, so what it does grows with the spring's own
    // stiffness and damping over a step; divided by those it is the newtons a metre asked for.
    private static float GetBarStiffness(float antiRoll, in WheelDescription wheel, float mass)
    {
        float stiffness;
        float damping;
        GetSpring(in wheel, mass, out stiffness, out damping);
        return antiRoll / (PhysicsManager.StepSeconds * (damping + (PhysicsManager.StepSeconds * stiffness)));
    }

    // Jolt takes the geometric mean of the tyre's friction and the ground's, so the curves peak where ordinary ground gives the grip.
    private static Jolt.LinearCurve CurveAlong(float grip, float slide)
    {
        float peak = grip * grip / GroundFriction;
        Jolt.LinearCurve curve = new Jolt.LinearCurve();
        curve.AddPoint(0, 0);
        curve.AddPoint(0.06f, peak);
        curve.AddPoint(0.2f, peak * slide);
        return curve;
    }

    private static Jolt.LinearCurve CurveAcross(float grip, float slide)
    {
        float peak = grip * grip / GroundFriction;
        Jolt.LinearCurve curve = new Jolt.LinearCurve();
        curve.AddPoint(0, 0);
        curve.AddPoint(3, peak);
        curve.AddPoint(20, peak * slide);
        return curve;
    }

    // What each wheel carries at rest: the axles' shares are the least that hold the mass where its middle is, as a beam on springs
    // (two axles give the lever's rule), and an axle's wheels halve its share.
    private static void ShareMass(float mass, float middle, ReadOnlySpan<WheelDescription> wheels, Span<float> shares)
    {
        int axles = 0;
        float sum = 0;
        float squares = 0;
        for (int i = 0; i < wheels.Length; i += AxleWheels(wheels, i))
        {
            float along = wheels[i].Position.Z;
            axles++;
            sum += along;
            squares += along * along;
        }

        float spread = axles * squares - sum * sum;
        float level = mass / axles;
        float tilt = 0;
        if (spread > AxleTolerance)
        {
            tilt = mass * (axles * middle - sum) / spread;
            level = (mass - tilt * sum) / axles;
        }

        for (int i = 0; i < wheels.Length; i++)
        {
            int first = i;
            if (i > 0 && AxleWheels(wheels, i - 1) == 2)
            {
                first = i - 1;
            }

            float share = level + tilt * wheels[first].Position.Z;
            shares[i] = MathF.Max(share, mass * 0.01f) / AxleWheels(wheels, first);
        }
    }

    // 2 when the wheel at the index is the left one of a pair, else 1.
    private static int AxleWheels(ReadOnlySpan<WheelDescription> wheels, int index)
    {
        if (index + 1 == wheels.Length || (index > 0 && IsPair(in wheels[index - 1], in wheels[index])))
        {
            return 1;
        }

        return IsPair(in wheels[index], in wheels[index + 1]) ? 2 : 1;
    }

    private static bool IsPair(in WheelDescription left, in WheelDescription right)
    {
        return left.Position.X > 0 && right.Position.X < 0 && MathF.Abs(left.Position.Z - right.Position.Z) < AxleTolerance;
    }

    private static float RollInertia(in Jolt.MotionProperties motion)
    {
        Vector3 nose = Vector3.Transform(Vector3.UnitZ, Quaternion.Conjugate(motion.InertiaRotation));
        return 1 / Vector3.Dot(nose * nose, motion.InverseInertiaDiagonal);
    }

    private static Vector3 Down(in WheelDescription wheel)
    {
        return Vector3.Normalize(new Vector3(0, -1, MathF.Tan(wheel.Caster)));
    }

    private static float Within(float value, float least)
    {
        if (!Finite.Is(value))
        {
            return 0;
        }

        return Math.Clamp(value, least, 1);
    }

    private static void Check(in WheeledDescription description, ReadOnlySpan<WheelDescription> wheels)
    {
        if (wheels.Length == 0 || wheels.Length > MostWheels)
        {
            throw new ArgumentException("A body goes on 1 to 8 wheels.", nameof(wheels));
        }

        if (description.LeanAngle > 0 && wheels.Length != 2)
        {
            throw new ArgumentException("What leans has two wheels.", nameof(wheels));
        }

        if (!(description.TopSpeed > 0) || !(description.RedlineRpm > description.IdleRpm) || !(description.IdleRpm > 0) || !(description.Grip > 0))
        {
            throw new ArgumentException("A body on wheels has a top speed, a grip and a redline over its idle.", nameof(description));
        }

        for (int i = 0; i < wheels.Length; i++)
        {
            ref readonly WheelDescription wheel = ref wheels[i];
            if (!(wheel.Radius > 0) || !(wheel.Width > 0) || !(wheel.Travel > 0) || !(wheel.Frequency > 0) || !(wheel.Inertia > 0) || !Finite.Is(wheel.Position))
            {
                throw new ArgumentException("A wheel has a place, a radius, a width, a travel, a spring's frequency and an inertia.", nameof(wheels));
            }
        }
    }

    private static int CopyWithout(Entity[] entities, int count, Entity left)
    {
        int kept = 0;
        for (int i = 0; i < count; i++)
        {
            if (entities[i] != left)
            {
                entities[kept] = entities[i];
                kept++;
            }
        }

        return kept;
    }

    private void Free(ref Row row)
    {
        if (row.IsListening)
        {
            _listening--;
            _physics.System.RemoveStepListener(row.Constraint);
        }

        _physics.System.RemoveConstraint(row.Constraint);
        row.Constraint.Dispose();
        row.Tester.Dispose();
    }

    private ref Row RowOf(Entity body)
    {
        int row = _map.GetRow(body);
        if (row < 0)
        {
            throw new KeyNotFoundException("The entity's body is not on wheels.");
        }

        return ref _rows[row];
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Grow(int size)
    {
        Array.Resize(ref _rows, size);
        Array.Resize(ref _wheels, size * MostWheels);
        Array.Resize(ref _descriptions, size * MostWheels);
        Array.Resize(ref _awake, size);
    }

    // One struct a row, not an array a field: every pass over the rows looks at one flag, and the rest is read for the few awake.
    private struct Row
    {
        public Jolt.VehicleConstraint Constraint;
        public Jolt.WheeledVehicleController Controller;
        public Jolt.VehicleEngine Engine;
        public Jolt.VehicleCollisionTester Tester;
        public Vector4 Input;
        public int WheelCount;
        public float IdleRpm;
        public float SteerAngle;
        public float Base;
        public float Grip;
        public float SlideGrip;
        public float GripScale;
        public bool IsListening;
        public bool IsDirected;
    }
}
