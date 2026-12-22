using System.Numerics;
using Straylight.Extensions.Gameplay.Character.Stances;
using Straylight.Framework.Gameplay.Animation.Actors;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Gameplay.Animation.Tests.Clips;
using Straylight.Framework.Gameplay.Animation.Tests.Procedural;
using Straylight.Framework.Gameplay.Animation.Tests.Skeletons;
using Straylight.Framework.Gameplay.Animation.Timelines;

namespace Straylight.Extensions.Gameplay.Character.Tests.Stances;

/// <summary>
/// Builds what the stance solver reads, in plain numbers: a body (the fox's by default: a right foreleg 0.509 m long from a shoulder
/// 0.57 m up, 0.24 m ahead and 0.08 m to its right, its head 0.45 m ahead), a target (a point 0.6 m up at the origin by default)
/// and where the character comes from (two metres along +X by default, facing back toward -X).
/// </summary>
internal sealed class StanceSolverTestsBuilder
{
    public static readonly StanceBody Fox = new(0.509f, 0.57f, 0.24f, -0.08f, 0.45f);

    public static readonly StanceBody Person = new(0.6f, 1.45f, 0.05f, -0.2f, 0.15f);

    private StanceBody _body = Fox;
    private StanceTarget _target = new() { Reach = new Vector3(0, 0.6f, 0) };
    private Vector3 _from = new(2, 0, 0);
    private Vector3 _back = Vector3.UnitX;
    private float _fallback = 1.2f;

    public StanceSolverTestsBuilder WithBody(StanceBody body)
    {
        _body = body;
        return this;
    }

    public StanceSolverTestsBuilder WithPoint(Vector3 reach, float span = 0)
    {
        _target.Reach = reach;
        _target.Span = span;
        return this;
    }

    public StanceSolverTestsBuilder WithFace(Vector3 face, bool twoSided)
    {
        _target.Face = face;
        _target.TwoSided = twoSided;
        return this;
    }

    /// <summary>A leaf hinged at <paramref name="pivot"/>, sweeping the side its face points to when <paramref name="front"/>.</summary>
    public StanceSolverTestsBuilder WithSweep(Vector3 pivot, float radius, bool front)
    {
        _target.HasSweep = true;
        _target.Pivot = pivot;
        _target.Radius = radius;
        _target.SweepsFront = front;
        return this;
    }

    public StanceSolverTestsBuilder WithStand(Vector3 stand)
    {
        _target.Stand = stand;
        _target.HasStand = true;
        return this;
    }

    public StanceSolverTestsBuilder From(Vector3 from, Vector3? back = null)
    {
        _from = from;
        _back = back ?? _back;
        return this;
    }

    public StanceSolverTestsBuilder WithFallback(float distance)
    {
        _fallback = distance;
        return this;
    }

    public Stance Solve() => StanceSolver.Solve(in _body, in _target, _from, _back, _fallback);

    /// <summary>Where the body's shoulder is when it stands in the stance.</summary>
    public Vector3 Shoulder(Stance stance)
    {
        Vector3 local = new(_body.ShoulderAside, _body.ShoulderUp, _body.ShoulderAhead);
        Vector3 turned = Vector3.Transform(local, stance.Rotation);
        return stance.Position + turned;
    }

    /// <summary>
    /// The fox's numbers as a rig measures them: a skeleton with a three-joint right foreleg in the units of a model drawn at
    /// <paramref name="scale"/>, measured at that scale.
    /// </summary>
    public static StanceBody Measure(float scale)
    {
        float units = 1 / scale;
        Skeleton skeleton = new SkeletonTestsBuilder()
            .WithJoint("root", null, Vector3.Zero)
            .WithJoint("chest", "root", new Vector3(0, 0.57f, 0.1f) * units)
            .WithJoint("shoulder_r", "chest", new Vector3(-0.08f, 0, 0.14f) * units)
            .WithJoint("elbow_r", "shoulder_r", new Vector3(0, -0.25f, 0.02f) * units)
            .WithJoint("paw_r", "elbow_r", new Vector3(0, -0.259f, 0) * units)
            .WithJoint("head", "chest", new Vector3(0, 0.1f, 0.35f) * units)
            .Build();
        ActorFile file = new() { Ik = new ActorIk { Limbs = { ["Foreleg.Right"] = new ActorLimb { Root = "shoulder_r", End = "paw_r" } } } };
        Body body = new(skeleton);
        ActorRig rig = ActorRig.Build(file, body);
        return StanceBody.Measure(rig, skeleton, "Foreleg.Right", scale);
    }
}
