using System;
using System.Numerics;

using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;
using Straylight.Framework.Gameplay.Animation.Procedural;

namespace Straylight.Framework.Gameplay.Animation.Tests.Procedural;

public sealed class LookNodeTests
{
    private static readonly Vector3 Head = new(0, 1.7f, 0);

    [Fact]
    public void TurnsTheHeadToFaceTheTarget()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new LookNode());
        Vector3 target = new(1, 1.7f, 1);
        Look(instance, target);

        ModelPose pose = builder.Run(instance);

        AngleTo(pose, builder.Joint("head"), target).Should().BeLessThan(0.5f);
    }

    [Fact]
    public void SharesTheTurnAmongItsJoints()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new LookNode());
        Look(instance, new Vector3(1, 1.7f, 1));

        ModelPose pose = builder.Run(instance);

        Yaw(pose, builder.Joint("chest")).Should().BeApproximately(45 * 0.2f, 0.1f);
        Yaw(pose, builder.Joint("neck")).Should().BeApproximately(45 * 0.5f, 0.1f);
        Yaw(pose, builder.Joint("head")).Should().BeApproximately(45, 0.1f);
    }

    [Fact]
    public void TurnsNoFurtherThanItsYawLimit()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new LookNode());
        float radians = float.DegreesToRadians(100);
        Look(instance, Head + new Vector3(MathF.Sin(radians), 0, MathF.Cos(radians)));

        ModelPose pose = builder.Run(instance);

        Yaw(pose, builder.Joint("head")).Should().BeApproximately(80, 0.1f);
    }

    [Fact]
    public void LooksUpWithinItsPitch()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new LookNode());
        Vector3 target = new(0, 2.2f, 1);
        Look(instance, target);

        ModelPose pose = builder.Run(instance);

        Vector3 forward = Forward(pose, builder.Joint("head"));
        float pitch = float.RadiansToDegrees(MathF.Asin(forward.Y));
        pitch.Should().BeApproximately(float.RadiansToDegrees(MathF.Atan2(0.5f, 1)), 2);
    }

    [Fact]
    public void LetsGoOfATargetBehind()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new LookNode());
        Look(instance, new Vector3(0, 1.7f, -2));

        ModelPose pose = builder.Run(instance);

        Yaw(pose, builder.Joint("head")).Should().BeApproximately(0, 1e-3f);
    }

    [Fact]
    public void EasesTowardANewTarget()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new LookNode());
        Look(instance, new Vector3(1, 1.7f, 1));
        builder.Run(instance);
        Look(instance, new Vector3(-1, 1.7f, 1));

        ModelPose pose = builder.Run(instance);

        float yaw = Yaw(pose, builder.Joint("head"));
        yaw.Should().BeLessThan(45).And.BeGreaterThan(-45);
        yaw.Should().BeGreaterThan(30);
    }

    [Fact]
    public void AimsTheEyesStraightAtTheTarget()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new LookNode());
        Vector3 target = new(0.4f, 1.9f, 0.6f);
        Look(instance, target);

        ModelPose pose = builder.Run(instance);

        AngleTo(pose, builder.Joint("eye_l"), target).Should().BeLessThan(0.05f);
    }

    [Fact]
    public void LeavesThePoseWithoutATarget()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new LookNode());

        ModelPose pose = builder.Run(instance);

        pose.GetRotation(builder.Joint("head")).Should().BeApproximately(Quaternion.Identity, 1e-6f);
    }

    private static (ProceduralNodeTestsBuilder Builder, PoseGraphInstance Instance) Build(LookNode node)
    {
        ProceduralNodeTestsBuilder builder = new ProceduralNodeTestsBuilder().With(node);
        return (builder, builder.BuildInstance());
    }

    private static void Look(PoseGraphInstance instance, Vector3 target)
    {
        instance.Inputs.SetTarget(LookNode.DefaultTarget, new RigTarget(target, Quaternion.Identity, false, 1));
    }

    private static Vector3 Forward(ModelPose pose, int joint) => Vector3.Transform(Vector3.UnitZ, pose.GetRotation(joint));

    private static float Yaw(ModelPose pose, int joint)
    {
        Vector3 forward = Forward(pose, joint);
        return float.RadiansToDegrees(MathF.Atan2(forward.X, forward.Z));
    }

    private static float AngleTo(ModelPose pose, int joint, Vector3 target)
    {
        Vector3 forward = Forward(pose, joint);
        Vector3 wanted = Vector3.Normalize(target - pose.GetPosition(joint));
        float cosine = Math.Clamp(Vector3.Dot(forward, wanted), -1, 1);
        return float.RadiansToDegrees(MathF.Acos(cosine));
    }
}
