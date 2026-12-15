using System;
using System.Numerics;

using Straylight.Framework.Gameplay.Animation.Characters;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;
using Straylight.Framework.Gameplay.Animation.Procedural;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Tests.Procedural;

public sealed class JiggleNodeTests
{
    private static readonly Vector3 Head = new(0, 1.7f, 0);

    [Fact]
    public void HangsWhereTheAnimationPutsItWhileTheBodyStandsStill()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build();

        ModelPose pose = RunFrames(builder, instance, 30);

        pose.GetPosition(builder.Joint("braid_03")).Should().BeApproximately(new Vector3(0, 1.45f, -0.1f), 1e-4f);
    }

    [Fact]
    public void LagsBehindTheBodysMove()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build();
        RunFrames(builder, instance, 2);

        ModelPose pose = Move(builder, instance, new Vector3(0.05f, 0, 0), 10);

        pose.GetPosition(builder.Joint("braid_03")).X.Should().BeLessThan(-0.01f);
    }

    [Fact]
    public void StartsAgainWhereTheAnimationPutsItAfterATimeIsSet()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build();
        RunFrames(builder, instance, 2);
        Move(builder, instance, new Vector3(0.05f, 0, 0), 10);

        instance.SetTime(ProceduralNodeTestsBuilder.Scope, 0);
        ModelPose pose = RunFrames(builder, instance, 1);

        pose.GetPosition(builder.Joint("braid_03")).Should().BeApproximately(new Vector3(0, 1.45f, -0.1f), 1e-3f, "a set time is a cut");
    }

    [Fact]
    public void SettlesBackOnceTheBodyStops()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build();
        RunFrames(builder, instance, 2);
        Move(builder, instance, new Vector3(0.05f, 0, 0), 10);

        ModelPose pose = RunFrames(builder, instance, 600);

        pose.GetPosition(builder.Joint("braid_03")).Should().BeApproximately(new Vector3(0, 1.45f, -0.1f), 0.01f);
    }

    [Fact]
    public void SwingsNoFurtherThanItsCone()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(chain => chain.ConeAngle = 20);
        RunFrames(builder, instance, 2);

        ModelPose pose = Move(builder, instance, new Vector3(0.3f, 0, 0), 10);

        Vector3 bone = pose.GetPosition(builder.Joint("braid_02")) - pose.GetPosition(builder.Joint("braid_01"));
        float angle = AngleBetween(bone, -Vector3.UnitY);
        angle.Should().BeLessThanOrEqualTo(20.5f);
    }

    [Fact]
    public void StaysOutOfTheProxiesItCollidesWith()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(chain => chain.ConeAngle = 90);
        RunFrames(builder, instance, 2);

        ModelPose pose = Move(builder, instance, new Vector3(0, 0, -0.3f), 12);

        Vector3 tip = pose.GetPosition(builder.Joint("braid_02"));
        Vector3.Distance(tip, Head).Should().BeGreaterThanOrEqualTo(0.119f);
    }

    [Fact]
    public void SwingsAHingeOnlyAboutItsAxis()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(chain => chain.Kind = JiggleKind.Hinge);
        RunFrames(builder, instance, 2);

        ModelPose sideways = Move(builder, instance, new Vector3(0.05f, 0, 0), 10);

        sideways.GetPosition(builder.Joint("braid_03")).X.Should().BeApproximately(0, 1e-4f);
    }

    [Fact]
    public void MovesASpringsJointsWithoutTurningThem()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(chain => chain.Kind = JiggleKind.Spring);
        RunFrames(builder, instance, 2);

        ModelPose pose = Move(builder, instance, new Vector3(0.05f, 0, 0), 10);

        int braid = builder.Joint("braid_01");
        pose.GetPosition(braid).X.Should().BeLessThan(-0.01f);
        Vector3.Distance(pose.GetPosition(braid), new Vector3(0, 1.75f, -0.1f)).Should().BeLessThanOrEqualTo(0.1001f);
        pose.GetRotation(braid).Should().BeApproximately(Quaternion.Identity, 1e-5f);
    }

    [Fact]
    public void StartsAgainAfterAJump()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build();
        RunFrames(builder, instance, 2);

        ModelPose pose = Move(builder, instance, new Vector3(5, 0, 0), 1);

        pose.GetPosition(builder.Joint("braid_03")).Should().BeApproximately(new Vector3(0, 1.45f, -0.1f), 1e-4f);
    }

    private static (ProceduralNodeTestsBuilder Builder, PoseGraphInstance Instance) Build(Action<CharacterJiggle>? change = null)
    {
        ProceduralNodeTestsBuilder builder = new();
        change?.Invoke(builder.Character.Jiggle["Braid"]);
        builder.With(new JiggleNode());
        return (builder, builder.BuildInstance());
    }

    private static ModelPose RunFrames(ProceduralNodeTestsBuilder builder, PoseGraphInstance instance, int frames)
    {
        ModelPose pose = builder.Run(instance);
        for (int frame = 1; frame < frames; frame++)
        {
            pose = builder.Run(instance);
        }

        return pose;
    }

    private static ModelPose Move(ProceduralNodeTestsBuilder builder, PoseGraphInstance instance, Vector3 step, int frames)
    {
        ModelPose pose = builder.Rest();
        for (int frame = 0; frame < frames; frame++)
        {
            JointTransform place = instance.Inputs.Place;
            instance.Inputs.Place = new JointTransform(place.Rotation, place.Translation + step, place.Scale);
            pose = builder.Run(instance);
        }

        return pose;
    }

    private static float AngleBetween(Vector3 first, Vector3 second)
    {
        float cosine = Vector3.Dot(Vector3.Normalize(first), Vector3.Normalize(second));
        return float.RadiansToDegrees(MathF.Acos(Math.Clamp(cosine, -1, 1)));
    }
}
