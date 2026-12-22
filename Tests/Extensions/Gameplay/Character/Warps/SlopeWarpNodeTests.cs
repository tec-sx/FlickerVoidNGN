using System;
using System.Numerics;
using Straylight.Extensions.Gameplay.Character.Feet;
using Straylight.Extensions.Gameplay.Character.Warps;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Tests;
using Straylight.Framework.Gameplay.Animation.Tests.Procedural;

namespace Straylight.Extensions.Gameplay.Character.Tests.Warps;

public sealed class SlopeWarpNodeTests
{
    [Fact]
    public void StandsTheFeetOnASlopeRisingToTheLeft()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new SlopeWarpNode(CharacterNodeTestsBuilder.Trait));
        Vector3 normal = Tilted(0.2f);
        OnGround(instance, normal);

        ModelPose pose = builder.Run(instance);

        float rise = MathF.Tan(0.2f) * 0.1f;
        pose.GetPosition(builder.Joint("foot_l")).Y.Should().BeApproximately(0.1f + rise, 1e-4f);
        pose.GetPosition(builder.Joint("foot_r")).Y.Should().BeApproximately(0.1f - rise, 1e-4f);
        pose.GetPosition(builder.Joint("pelvis")).Y.Should().BeLessThan(1);
        Vector3 up = Vector3.Transform(Vector3.UnitY, pose.GetRotation(builder.Joint("foot_l")));
        up.Should().BeApproximately(normal, 1e-4f);
    }

    [Fact]
    public void LeavesTheFeetOnFlatGround()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new SlopeWarpNode(CharacterNodeTestsBuilder.Trait));
        OnGround(instance, Vector3.UnitY);

        ModelPose pose = builder.Run(instance);

        ModelPose rest = builder.Rest();
        pose.GetPosition(builder.Joint("foot_l")).Should().BeApproximately(rest.GetPosition(builder.Joint("foot_l")), 1e-5f);
        pose.GetPosition(builder.Joint("pelvis")).Should().BeApproximately(rest.GetPosition(builder.Joint("pelvis")), 1e-5f);
    }

    [Fact]
    public void LeavesTheFeetWhereNoGroundWasFound()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new SlopeWarpNode(CharacterNodeTestsBuilder.Trait));

        ModelPose pose = builder.Run(instance);

        ModelPose rest = builder.Rest();
        pose.GetPosition(builder.Joint("foot_l")).Should().BeApproximately(rest.GetPosition(builder.Joint("foot_l")), 1e-5f);
    }

    [Fact]
    public void WarpsNoSteeperThanItsLimit()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new SlopeWarpNode(CharacterNodeTestsBuilder.Trait) { MaxAngle = 10 });
        OnGround(instance, Tilted(0.6f));

        ModelPose pose = builder.Run(instance);

        float rise = MathF.Tan(float.DegreesToRadians(10)) * 0.1f;
        pose.GetPosition(builder.Joint("foot_l")).Y.Should().BeApproximately(0.1f + rise, 1e-4f);
    }

    [Fact]
    public void EasesIntoANewSlope()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new SlopeWarpNode(CharacterNodeTestsBuilder.Trait) { Smoothing = 0.2f });
        OnGround(instance, Vector3.UnitY);
        builder.Run(instance);
        OnGround(instance, Tilted(0.2f));

        ModelPose pose = builder.Run(instance);

        float rise = MathF.Tan(0.2f) * 0.1f;
        float raised = pose.GetPosition(builder.Joint("foot_l")).Y - 0.1f;
        raised.Should().BeGreaterThan(0).And.BeLessThan(rise * 0.5f);
    }

    private static (ProceduralNodeTestsBuilder Builder, PoseGraphInstance Instance) Build(SlopeWarpNode node)
    {
        ProceduralNodeTestsBuilder builder = CharacterNodeTestsBuilder.Create().With(node);
        PoseGraphInstance instance = builder.BuildInstance();
        return (builder, instance);
    }

    /// <summary>The up axis tilted about the way ahead, so the ground rises to the left by <paramref name="angle"/> radians.</summary>
    private static Vector3 Tilted(float angle)
    {
        Quaternion tilt = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, angle);
        return Vector3.Transform(Vector3.UnitY, tilt);
    }

    private static void OnGround(PoseGraphInstance instance, Vector3 normal)
    {
        CharacterNodeTestsBuilder.Feet(instance).Ground[FeetState.Left] = new GroundHit(true, Vector3.Zero, normal);
        CharacterNodeTestsBuilder.Feet(instance).Ground[FeetState.Right] = new GroundHit(true, Vector3.Zero, normal);
    }
}
