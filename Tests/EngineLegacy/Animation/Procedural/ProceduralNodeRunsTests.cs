using System.Numerics;

using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;
using FlickerVoid.EngineLegacy.Animation.Procedural;

namespace FlickerVoid.EngineLegacy.Animation.Tests.Procedural;

public sealed class ProceduralNodeRunsTests
{
    private static readonly Vector3 Target = new(1, 1.7f, 1);

    [Fact]
    public void PassesThePoseOnBeyondItsFarthestLevelOfDetail()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new LookNode { FarthestLod = 1 });
        instance.Lod = 2;

        ModelPose far = builder.Run(instance);
        instance.Lod = 1;
        ModelPose near = builder.Run(instance);

        Yaw(far, builder.Joint("head")).Should().BeApproximately(0, 1e-3f);
        Yaw(near, builder.Joint("head")).Should().BeApproximately(45, 0.1f);
    }

    [Fact]
    public void PassesThePoseOnOffScreenOnlyWhenItSkipsThere()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance skipping) = Build(new LookNode { SkipOffScreen = true });
        (_, PoseGraphInstance running) = Build(new LookNode());
        skipping.OnScreen = false;
        running.OnScreen = false;

        ModelPose skipped = builder.Run(skipping);
        ModelPose ran = builder.Run(running);
        skipping.OnScreen = true;
        ModelPose shown = builder.Run(skipping);

        Yaw(skipped, builder.Joint("head")).Should().BeApproximately(0, 1e-3f);
        Yaw(ran, builder.Joint("head")).Should().BeApproximately(45, 0.1f);
        Yaw(shown, builder.Joint("head")).Should().BeApproximately(45, 0.1f);
    }

    [Fact]
    public void ChangesOnlyTheJointsItsMaskWeighs()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new LookNode { Mask = "Head" });

        ModelPose pose = builder.Run(instance);

        Yaw(pose, builder.Joint("chest")).Should().BeApproximately(0, 1e-3f);
        Yaw(pose, builder.Joint("neck")).Should().BeApproximately(0, 1e-3f);
        Yaw(pose, builder.Joint("head")).Should().BeApproximately(45 * 0.5f, 0.1f);
    }

    [Fact]
    public void FailsToCompileWithAMaskTheSkeletonHasnt()
    {
        ProceduralNodeTestsBuilder builder = new ProceduralNodeTestsBuilder().With(new LookNode { Mask = "Tail" });

        Action build = () => builder.BuildInstance();

        build.Should().Throw<InvalidDataException>().WithMessage("*Tail*");
    }

    [Fact]
    public void ReportsHowFarItTurnedAndTheJointsItChanged()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new LookNode());
        instance.MeasuresCost = true;
        NodeReport report = new();

        builder.Run(instance);
        instance.Report("node", report);

        report.Summary.Should().Be("yaw 45\u00B0");
        report.Writes.Should().Be(4, "the chest, neck, head and eye turn");
        report.Readings.Should().Contain(new NodeReading("Weight", "1.00"));
    }

    [Fact]
    public void ReportsItselfIdleWhereItSkips()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new LookNode { SkipOffScreen = true });
        instance.OnScreen = false;
        NodeReport report = new();

        builder.Run(instance);
        instance.Report("node", report);

        report.Idle.Should().BeTrue();
        report.Summary.Should().BeEmpty();
    }

    private static (ProceduralNodeTestsBuilder Builder, PoseGraphInstance Instance) Build(LookNode node)
    {
        ProceduralNodeTestsBuilder builder = new ProceduralNodeTestsBuilder().With(node);
        PoseGraphInstance instance = builder.BuildInstance();
        instance.Inputs.SetTarget(LookNode.DefaultTarget, new RigTarget(Target, Quaternion.Identity, false, 1));
        return (builder, instance);
    }

    private static float Yaw(ModelPose pose, int joint)
    {
        Vector3 forward = Vector3.Transform(Vector3.UnitZ, pose.GetRotation(joint));
        return float.RadiansToDegrees(MathF.Atan2(forward.X, forward.Z));
    }
}
