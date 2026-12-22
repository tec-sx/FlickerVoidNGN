using System;
using System.Numerics;
using Straylight.Extensions.Gameplay.Character.Feet;
using Straylight.Extensions.Gameplay.Character.Warps;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Tests;
using Straylight.Framework.Gameplay.Animation.Tests.Procedural;

namespace Straylight.Extensions.Gameplay.Character.Tests.Warps;

public sealed class LeanNodeTests
{
    [Fact]
    public void LeansIntoATurn()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build();
        instance.Inputs.Velocity = new Vector3(0, 0, 2);
        instance.Inputs.TurnRate = 1;

        ModelPose pose = builder.Run(instance);

        float expected = float.RadiansToDegrees(MathF.Atan(2 / 9.81f));
        Roll(pose, builder.Joint("pelvis")).Should().BeApproximately(expected, 0.01f);
    }

    [Fact]
    public void LeansNoFurtherThanItsLimit()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build();
        instance.Inputs.Velocity = new Vector3(0, 0, 6);
        instance.Inputs.TurnRate = -2;

        ModelPose pose = builder.Run(instance);

        Roll(pose, builder.Joint("pelvis")).Should().BeApproximately(-12, 0.01f);
    }

    [Fact]
    public void LeansForwardUpASlope()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build();
        Vector3 normal = Vector3.Transform(Vector3.UnitY, Quaternion.CreateFromAxisAngle(Vector3.UnitX, -0.3f));
        CharacterNodeTestsBuilder.Feet(instance).Ground[FeetState.Left] = new GroundHit(true, Vector3.Zero, normal);
        CharacterNodeTestsBuilder.Feet(instance).Ground[FeetState.Right] = new GroundHit(true, Vector3.Zero, normal);

        ModelPose pose = builder.Run(instance);

        Vector3 up = Vector3.Transform(Vector3.UnitY, pose.GetRotation(builder.Joint("pelvis")));
        float pitch = float.RadiansToDegrees(MathF.Asin(up.Z));
        pitch.Should().BeApproximately(float.RadiansToDegrees(0.15f), 0.01f);
    }

    [Fact]
    public void StandsUpright()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build();

        ModelPose pose = builder.Run(instance);

        pose.GetRotation(builder.Joint("pelvis")).Should().BeApproximately(Quaternion.Identity, 1e-6f);
    }

    private static (ProceduralNodeTestsBuilder Builder, PoseGraphInstance Instance) Build()
    {
        ProceduralNodeTestsBuilder builder = CharacterNodeTestsBuilder.Create().With(new LeanNode(CharacterNodeTestsBuilder.Trait));
        return (builder, builder.BuildInstance());
    }

    /// <summary>How far the joint's up leans to the character's left, in degrees.</summary>
    private static float Roll(ModelPose pose, int joint)
    {
        Vector3 up = Vector3.Transform(Vector3.UnitY, pose.GetRotation(joint));
        return float.RadiansToDegrees(MathF.Asin(up.X));
    }
}
