using System;
using System.Numerics;

using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;
using Straylight.Framework.Gameplay.Animation.Procedural;

namespace Straylight.Framework.Gameplay.Animation.Tests.Procedural;

public sealed class ImpulseNodeTests
{
    [Fact]
    public void TipsTheBodyTheWayItPushes()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build();
        Push(instance, "Flinch");

        ModelPose pose = RunFor(builder, instance, 0.1f);

        pose.GetPosition(builder.Joint("chest")).Z.Should().BeGreaterThan(0.01f);
    }

    [Fact]
    public void ReachesEachJointAfterItsDelay()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build();
        Push(instance, "Flinch");

        ModelPose pose = RunFor(builder, instance, 0.05f);

        int neck = builder.Joint("neck");
        int spine = builder.Joint("spine");
        pose.Local.GetJoint(neck).Rotation.Should().BeApproximately(Quaternion.Identity, 1e-6f);
        pose.Local.GetJoint(spine).Rotation.W.Should().BeLessThan(0.9999f);
    }

    [Fact]
    public void DiesAway()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build();
        Push(instance, "Flinch");

        ModelPose pose = RunFor(builder, instance, 3);

        pose.GetPosition(builder.Joint("head")).Should().BeApproximately(new Vector3(0, 1.7f, 0), 1e-5f);
    }

    [Fact]
    public void IgnoresAnImpulseTheCharacterHasNot()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build();
        Push(instance, "Stagger");

        ModelPose pose = RunFor(builder, instance, 0.1f);

        pose.GetPosition(builder.Joint("head")).Should().BeApproximately(new Vector3(0, 1.7f, 0), 1e-6f);
    }

    private static (ProceduralNodeTestsBuilder Builder, PoseGraphInstance Instance) Build()
    {
        ProceduralNodeTestsBuilder builder = new ProceduralNodeTestsBuilder().With(new ImpulseNode());
        return (builder, builder.BuildInstance());
    }

    private static void Push(PoseGraphInstance instance, string name)
    {
        instance.Inputs.Impulses.Add(new StartedImpulse(name, Vector3.UnitZ, 1));
    }

    /// <summary>Runs frames of a sixtieth of a second for the time, the impulses started only in the first.</summary>
    private static ModelPose RunFor(ProceduralNodeTestsBuilder builder, PoseGraphInstance instance, float seconds)
    {
        int frames = (int)MathF.Round(seconds * 60);
        ModelPose pose = builder.Run(instance);
        instance.Inputs.Impulses.Clear();
        for (int frame = 1; frame < frames; frame++)
        {
            pose = builder.Run(instance);
        }

        return pose;
    }
}
