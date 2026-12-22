using System.Numerics;
using Straylight.Extensions.Gameplay.Character.Warps;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Tests;
using Straylight.Framework.Gameplay.Animation.Tests.Procedural;

namespace Straylight.Extensions.Gameplay.Character.Tests.Warps;

public sealed class StrideWarpNodeTests
{
    [Fact]
    public void LengthensTheStrideByTheSpeedOverTheAuthoredSpeed()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new StrideWarpNode(CharacterNodeTestsBuilder.Trait) { AuthoredSpeed = 1, Speed = 1.5f });
        ModelPose before = Stepped(builder);

        ModelPose pose = builder.Run(instance);

        Ahead(pose, builder, "foot_l").Should().BeApproximately(Ahead(before, builder, "foot_l") * 1.5f, 1e-3f);
        Ahead(pose, builder, "foot_r").Should().BeApproximately(Ahead(before, builder, "foot_r") * 1.5f, 1e-3f);
        pose.GetPosition(builder.Joint("pelvis")).Y.Should().BeLessThan(1);
    }

    [Fact]
    public void ShortensTheStrideOfASlowerWalk()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new StrideWarpNode(CharacterNodeTestsBuilder.Trait) { AuthoredSpeed = 1, Speed = 0.6f });
        ModelPose before = Stepped(builder);

        ModelPose pose = builder.Run(instance);

        Ahead(pose, builder, "foot_l").Should().BeApproximately(Ahead(before, builder, "foot_l") * 0.6f, 1e-3f);
        pose.GetPosition(builder.Joint("pelvis")).Y.Should().BeApproximately(1, 1e-5f);
    }

    [Fact]
    public void KeepsWithinItsLimits()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new StrideWarpNode(CharacterNodeTestsBuilder.Trait) { AuthoredSpeed = 1, Speed = 0.1f });
        ModelPose before = Stepped(builder);

        ModelPose pose = builder.Run(instance);

        Ahead(pose, builder, "foot_l").Should().BeApproximately(Ahead(before, builder, "foot_l") * 0.5f, 1e-3f);
    }

    [Fact]
    public void LeavesTheStrideAtTheAuthoredSpeed()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new StrideWarpNode(CharacterNodeTestsBuilder.Trait) { AuthoredSpeed = 1, Speed = 1 });
        ModelPose before = Stepped(builder);

        ModelPose pose = builder.Run(instance);

        pose.GetPosition(builder.Joint("foot_l")).Should().BeApproximately(before.GetPosition(builder.Joint("foot_l")), 1e-6f);
    }

    private static (ProceduralNodeTestsBuilder Builder, PoseGraphInstance Instance) Build(StrideWarpNode node)
    {
        ProceduralNodeTestsBuilder builder = Stepping().With(node);
        PoseGraphInstance instance = builder.BuildInstance();
        instance.Inputs.Velocity = new Vector3(0, 0, 1);
        return (builder, instance);
    }

    /// <summary>The body mid-stride, its left leg forward and its right back.</summary>
    private static ProceduralNodeTestsBuilder Stepping()
    {
        Quaternion forward = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -0.4f);
        Quaternion back = Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.4f);
        return CharacterNodeTestsBuilder.Create().WithTurn("thigh_l", forward).WithTurn("thigh_r", back);
    }

    private static ModelPose Stepped(ProceduralNodeTestsBuilder _)
    {
        ProceduralNodeTestsBuilder builder = Stepping().With(new StrideWarpNode(CharacterNodeTestsBuilder.Trait) { Weight = 0 });
        PoseGraphInstance instance = builder.BuildInstance();
        return builder.Run(instance);
    }

    private static float Ahead(ModelPose pose, ProceduralNodeTestsBuilder builder, string foot) => pose.GetPosition(builder.Joint(foot)).Z;
}
