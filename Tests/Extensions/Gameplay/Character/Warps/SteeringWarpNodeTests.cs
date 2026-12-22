using System;
using System.Numerics;
using Straylight.Extensions.Gameplay.Character.Warps;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Tests;
using Straylight.Framework.Gameplay.Animation.Tests.Procedural;

namespace Straylight.Extensions.Gameplay.Character.Tests.Warps;

public sealed class SteeringWarpNodeTests
{
    [Fact]
    public void BendsTheStrideAlongTheCurveOfATurnToTheLeft()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new SteeringWarpNode(CharacterNodeTestsBuilder.Trait), turnRate: 1);
        ModelPose straight = Straight();

        ModelPose pose = builder.Run(instance);

        foreach (string foot in (string[])["foot_l", "foot_r"])
        {
            Vector3 before = straight.GetPosition(builder.Joint(foot));
            Vector3 expected = OnCircle(before, curvature: 1);
            pose.GetPosition(builder.Joint(foot)).Should().BeApproximately(expected, 1e-3f);
        }
    }

    [Fact]
    public void TurnsEachFootAsFarAsTheCurveHasTurnedWhereItStands()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new SteeringWarpNode(CharacterNodeTestsBuilder.Trait), turnRate: 1);
        ModelPose straight = Straight();

        ModelPose pose = builder.Run(instance);

        float ahead = straight.GetPosition(builder.Joint("foot_l")).Z;
        float behind = straight.GetPosition(builder.Joint("foot_r")).Z;
        Yaw(pose, builder.Joint("foot_l")).Should().BeApproximately(float.RadiansToDegrees(ahead), 0.05f);
        Yaw(pose, builder.Joint("foot_r")).Should().BeApproximately(float.RadiansToDegrees(behind), 0.05f);
    }

    [Fact]
    public void LeavesAStraightWalkStraight()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new SteeringWarpNode(CharacterNodeTestsBuilder.Trait), turnRate: 0);
        ModelPose straight = Straight();

        ModelPose pose = builder.Run(instance);

        pose.GetPosition(builder.Joint("foot_l")).Should().BeApproximately(straight.GetPosition(builder.Joint("foot_l")), 1e-6f);
    }

    [Fact]
    public void LeavesATurnOnTheSpotAlone()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new SteeringWarpNode(CharacterNodeTestsBuilder.Trait), turnRate: 2);
        instance.Inputs.Velocity = Vector3.Zero;
        ModelPose straight = Straight();

        ModelPose pose = builder.Run(instance);

        pose.GetPosition(builder.Joint("foot_l")).Should().BeApproximately(straight.GetPosition(builder.Joint("foot_l")), 1e-6f);
    }

    [Fact]
    public void BendsNoFurtherThanItsLimit()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new SteeringWarpNode(CharacterNodeTestsBuilder.Trait) { MaxAngle = 5 }, turnRate: 3);

        ModelPose pose = builder.Run(instance);

        Yaw(pose, builder.Joint("foot_l")).Should().BeApproximately(5, 0.05f);
        Yaw(pose, builder.Joint("foot_r")).Should().BeApproximately(-5, 0.05f);
    }

    private static (ProceduralNodeTestsBuilder Builder, PoseGraphInstance Instance) Build(SteeringWarpNode node, float turnRate)
    {
        ProceduralNodeTestsBuilder builder = Stepping().With(node);
        PoseGraphInstance instance = builder.BuildInstance();
        instance.Inputs.Velocity = new Vector3(0, 0, 1);
        instance.Inputs.TurnRate = turnRate;
        return (builder, instance);
    }

    /// <summary>The body mid-stride, its left leg forward and its right back.</summary>
    private static ProceduralNodeTestsBuilder Stepping()
    {
        Quaternion forward = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -0.4f);
        Quaternion back = Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.4f);
        return CharacterNodeTestsBuilder.Create().WithTurn("thigh_l", forward).WithTurn("thigh_r", back);
    }

    private static ModelPose Straight()
    {
        ProceduralNodeTestsBuilder builder = Stepping().With(new SteeringWarpNode(CharacterNodeTestsBuilder.Trait) { Weight = 0 });
        PoseGraphInstance instance = builder.BuildInstance();
        return builder.Run(instance);
    }

    /// <summary>
    /// Where a foot at <paramref name="straight"/>, beside a straight path along +Z through the pelvis, stands beside a circle of
    /// that curvature turning left: as far along the circle and as far to its side.
    /// </summary>
    private static Vector3 OnCircle(Vector3 straight, float curvature)
    {
        float angle = straight.Z * curvature;
        float along = MathF.Sin(angle) / curvature;
        float aside = (1 - MathF.Cos(angle)) / curvature;
        float x = aside + (straight.X * MathF.Cos(angle));
        float z = along - (straight.X * MathF.Sin(angle));
        return new Vector3(x, straight.Y, z);
    }

    private static float Yaw(ModelPose pose, int joint)
    {
        Vector3 forward = Vector3.Transform(Vector3.UnitZ, pose.GetRotation(joint));
        return float.RadiansToDegrees(MathF.Atan2(forward.X, forward.Z));
    }
}
