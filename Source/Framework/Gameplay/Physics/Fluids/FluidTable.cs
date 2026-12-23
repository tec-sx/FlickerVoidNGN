using System;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Bodies;
using Jolt = JoltPhysicsSharp;

namespace Straylight.Framework.Physics.Fluids;

/// <summary>
/// Dynamic bodies that stand in a fluid: each fixed step pushes the part of each under its fluid's surface up and drags it along with
/// the fluid, the same at every frame rate. One asleep is left alone; one that lies still in a still fluid for half a second sleeps.
/// </summary>
public sealed class FluidTable
{
    private const int StepsToSleep = 30;
    private const float StillSpeed = 0.03f;
    private const float StillHeight = 0.002f;
    private const float SettleStep = 1 - (1.5f * PhysicsManager.StepSeconds);

    private readonly PhysicsManager _physics;
    private readonly EntityMap _map = new EntityMap(16);
    private Row[] _rows;

    internal FluidTable(PhysicsManager physics)
    {
        _physics = physics;
        _rows = new Row[_map.Capacity];
    }

    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    public bool Has(Entity body)
    {
        return _map.Has(body);
    }

    /// <summary>
    /// Puts a dynamic body in a fluid, or changes the fluid it stands in: its surface near the body as a plane, how it moves (metres a
    /// second), how strongly it lifts the body (1 hangs, 2 floats half out of it) and how it drags its moving and its turning. Numbers
    /// that are none change nothing.
    /// </summary>
    public void Set(Entity body, Vector3 surfacePoint, Vector3 surfaceNormal, Vector3 velocity, float buoyancy, float linearDrag, float angularDrag)
    {
        if (_physics.GetKind(body) != BodyKindType.Dynamic)
        {
            throw new ArgumentException("Only a dynamic body floats.", nameof(body));
        }

        if (!Finite.Is(surfacePoint) || !Finite.Is(surfaceNormal) || !Finite.Is(velocity) || !Finite.Is(buoyancy + linearDrag + angularDrag))
        {
            return;
        }

        int row = _map.GetRow(body);
        if (row < 0)
        {
            row = _map.Add(body);
            if (_rows.Length < _map.Capacity)
            {
                Array.Resize(ref _rows, _map.Capacity);
            }

            _rows[row] = new Row();
            _rows[row].Id = _physics.IdOf(body);
            _rows[row].DampingStep = _physics.GetDescription(body).LinearDamping * PhysicsManager.StepSeconds;
        }

        ref Row kept = ref _rows[row];
        kept.Point = surfacePoint;
        kept.Normal = Vector3.Normalize(surfaceNormal);
        kept.Velocity = velocity;
        kept.Buoyancy = buoyancy;
        kept.LinearDrag = linearDrag;
        kept.AngularDrag = angularDrag;
    }

    public void Remove(Entity body)
    {
        int row;
        int moved;
        if (_map.Remove(body, out row, out moved) && row != moved)
        {
            _rows[row] = _rows[moved];
        }
    }

    internal unsafe void Push()
    {
        int count = _map.Count;
        Jolt.BodyInterface bodies = _physics.Bodies;
        Vector3 gravity = _physics.System.Gravity;
        for (int i = 0; i < count; i++)
        {
            ref Row row = ref _rows[i];
            Jolt.BodyID id = row.Id;
            if (!bodies.IsActive(in id))
            {
                row.StillSteps = 0;
                continue;
            }

            Vector3 speed = bodies.GetLinearVelocity(in id);
            Vector3 turning = bodies.GetAngularVelocity(in id);
            // Jolt starts a body's own count to sleep over each time it is pushed, so it is kept here.
            bool still = MathF.Abs(row.Point.Y - row.StillHeight) < StillHeight && row.Velocity.LengthSquared() < StillSpeed * StillSpeed;
            still = still && speed.LengthSquared() < StillSpeed * StillSpeed && turning.LengthSquared() < StillSpeed * StillSpeed;
            if (!still)
            {
                row.StillSteps = 0;
                row.StillHeight = row.Point.Y;
            }
            else
            {
                row.StillSteps++;
                if (row.StillSteps >= StepsToSleep)
                {
                    row.StillSteps = 0;
                    bodies.DeactivateBody(in id);
                    continue;
                }
            }

            if (row.Touches)
            {
                // The waves a bobbing body sends out take its bobbing and rocking away; Jolt's drag alone fades with the speed and never ends them.
                // Its own damping holds it back against the fluid, not against the world.
                speed.Y *= SettleStep;
                speed += row.Velocity * row.DampingStep;
                turning.X *= SettleStep;
                turning.Z *= SettleStep;
                bodies.SetLinearVelocity(in id, in speed);
                bodies.SetAngularVelocity(in id, in turning);
            }

            Vector3 point = row.Point;
            Vector3 normal = row.Normal;
            Vector3 velocity = row.Velocity;
            row.Touches = JoltCalls.JPH_BodyInterface_ApplyBuoyancyImpulse(
                bodies.Handle, id.ID, &point, &normal, row.Buoyancy, row.LinearDrag, row.AngularDrag, &velocity, &gravity, PhysicsManager.StepSeconds);
        }
    }

    private struct Row
    {
        public Jolt.BodyID Id;
        public Vector3 Point;
        public Vector3 Normal;
        public Vector3 Velocity;
        public float Buoyancy;
        public float LinearDrag;
        public float AngularDrag;
        public float DampingStep;
        public float StillHeight;
        public int StillSteps;
        public bool Touches;
    }
}
