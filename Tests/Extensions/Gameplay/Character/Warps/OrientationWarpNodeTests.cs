using System;
using System.IO;
using System.Numerics;
using Straylight.Extensions.Gameplay.Character.Warps;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Tests;
using Straylight.Framework.Gameplay.Animation.Tests.Procedural;

namespace Straylight.Extensions.Gameplay.Character.Tests.Warps;

public sealed class OrientationWarpNodeTests
{
    [Fact]
    public void TurnsTheLegsTowardTheDirection()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(30);

        ModelPose pose = builder.Run(instance);

        Yaw(pose, builder.Joint("thigh_l")).Should().BeApproximately(30, 1e-3f);
    }

    [Fact]
    public void KeepsTheUpperBodyFacingAhead()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(30);

        ModelPose pose = builder.Run(instance);

        Yaw(pose, builder.Joint("chest")).Should().BeApproximately(0, 1e-3f);
        Yaw(pose, builder.Joint("spine")).Should().BeApproximately(15, 1e-3f);
    }

    [Fact]
    public void TurnsNoFurtherThanItsLimit()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(150);

        ModelPose pose = builder.Run(instance);

        Yaw(pose, builder.Joint("thigh_l")).Should().BeApproximately(90, 1e-3f);
    }

    [Fact]
    public void EasesTowardANewDirection()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(0);
        builder.Run(instance);
        instance.SetParameter("Direction", 40);

        ModelPose pose = builder.Run(instance);

        Yaw(pose, builder.Joint("thigh_l")).Should().BeGreaterThan(0).And.BeLessThan(40);
    }

    [Fact]
    public void RefusesAPelvisTheSkeletonHasNot()
    {
        ProceduralNodeTestsBuilder builder = CharacterNodeTestsBuilder.Create().With(new OrientationWarpNode(CharacterNodeTestsBuilder.Trait) { Pelvis = "hips", Spine = [] });

        Action build = () => builder.BuildInstance();

        build.Should().Throw<InvalidDataException>().WithMessage("*hips*");
    }

    private static (ProceduralNodeTestsBuilder Builder, PoseGraphInstance Instance) Build(float direction)
    {
        ProceduralNodeTestsBuilder builder = CharacterNodeTestsBuilder.Create().With(new OrientationWarpNode(CharacterNodeTestsBuilder.Trait) { Spine = ["spine", "chest"] }).WithParameter("Direction");
        PoseGraphInstance instance = builder.BuildInstance();
        instance.SetParameter("Direction", direction);
        return (builder, instance);
    }

    private static float Yaw(ModelPose pose, int joint)
    {
        Vector3 forward = Vector3.Transform(Vector3.UnitZ, pose.GetRotation(joint));
        return float.RadiansToDegrees(MathF.Atan2(forward.X, forward.Z));
    }
}
