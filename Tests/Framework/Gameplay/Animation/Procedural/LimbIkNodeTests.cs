using System.Numerics;

using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;
using Straylight.Framework.Gameplay.Animation.Procedural;

namespace Straylight.Framework.Gameplay.Animation.Tests.Procedural;

public sealed class LimbIkNodeTests
{
    [Fact]
    public void BringsTheLimbsEndToTheGamesTarget()
    {
        ProceduralNodeTestsBuilder builder = new ProceduralNodeTestsBuilder().With(new LimbIkNode { Limb = "Arm.Left" });
        PoseGraphInstance instance = builder.BuildInstance();
        Vector3 target = new(0.55f, 1.2f, 0.3f);
        instance.Inputs.SetTarget("Arm.Left", new RigTarget(target, Quaternion.Identity, false, 1));

        ModelPose pose = builder.Run(instance);

        pose.GetPosition(builder.Joint("hand_l")).Should().BeApproximately(target, 1e-3f);
        pose.GetPosition(builder.Joint("upperarm_l")).Should().BeApproximately(new Vector3(0.2f, 1.5f, 0), 1e-5f);
    }

    [Fact]
    public void ReachesAsFarAsItsWeight()
    {
        ProceduralNodeTestsBuilder builder = new ProceduralNodeTestsBuilder().With(new LimbIkNode { Limb = "Arm.Left", Weight = 0.5f });
        PoseGraphInstance instance = builder.BuildInstance();
        Vector3 target = new(0.55f, 1.2f, 0.3f);
        instance.Inputs.SetTarget("Arm.Left", new RigTarget(target, Quaternion.Identity, false, 1));

        ModelPose pose = builder.Run(instance);

        Vector3 halfway = Vector3.Lerp(new Vector3(0.8f, 1.5f, 0), target, 0.5f);
        pose.GetPosition(builder.Joint("hand_l")).Should().BeApproximately(halfway, 1e-3f);
    }

    [Fact]
    public void TurnsTheEndWithATargetThatHasARotation()
    {
        ProceduralNodeTestsBuilder builder = new ProceduralNodeTestsBuilder().With(new LimbIkNode { Limb = "Arm.Left", Target = "Door" });
        PoseGraphInstance instance = builder.BuildInstance();
        Quaternion turned = Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.7f);
        instance.Inputs.SetTarget("Door", new RigTarget(new Vector3(0.6f, 1.4f, 0.2f), turned, true, 1));

        ModelPose pose = builder.Run(instance);

        pose.GetRotation(builder.Joint("hand_l")).Should().BeApproximately(turned, 1e-4f);
        pose.GetPosition(builder.Joint("hand_l")).Should().BeApproximately(new Vector3(0.6f, 1.4f, 0.2f), 1e-3f);
    }

    [Fact]
    public void ReachesTheAnimationDrivenTargetByTheWeightJoint()
    {
        Vector3 driven = new(0.6f, 1.3f, 0.2f);
        ProceduralNodeTestsBuilder builder = new ProceduralNodeTestsBuilder().WithDrivenTarget(driven, 1).With(new LimbIkNode { Limb = "Arm.Left" });
        PoseGraphInstance instance = builder.BuildInstance();

        ModelPose pose = builder.Run(instance);

        pose.GetPosition(builder.Joint("hand_l")).Should().BeApproximately(driven, 1e-3f);
        pose.GetRotation(builder.Joint("hand_l")).Should().BeApproximately(pose.GetRotation(builder.Joint("ik_hand_l")), 1e-4f);
    }

    [Fact]
    public void LeavesTheLimbWhileTheWeightJointIsAtItsParent()
    {
        ProceduralNodeTestsBuilder builder = new ProceduralNodeTestsBuilder().WithDrivenTarget(new Vector3(0.6f, 1.3f, 0.2f), 0).With(new LimbIkNode { Limb = "Arm.Left" });
        PoseGraphInstance instance = builder.BuildInstance();

        ModelPose pose = builder.Run(instance);

        pose.GetPosition(builder.Joint("hand_l")).Should().BeApproximately(new Vector3(0.8f, 1.5f, 0), 1e-5f);
    }

    [Fact]
    public void BendsThreeBonesHoldingTheLastBend()
    {
        ProceduralNodeTestsBuilder builder = new ProceduralNodeTestsBuilder().With(new LimbIkNode { Limb = "Leg.Long" });
        PoseGraphInstance instance = builder.BuildInstance();
        Vector3 target = new(0.1f, 0.25f, 0.3f);
        instance.Inputs.SetTarget("Leg.Long", new RigTarget(target, Quaternion.Identity, false, 1));
        ModelPose rest = builder.Rest();

        ModelPose pose = builder.Run(instance);

        int foot = builder.Joint("foot_l");
        pose.GetPosition(builder.Joint("ball_l")).Should().BeApproximately(target, 1e-3f);
        pose.Local.GetJoint(foot).Rotation.Should().BeApproximately(rest.Local.GetJoint(foot).Rotation, 1e-5f);
    }

    [Fact]
    public void BendsAChainToItsTarget()
    {
        ProceduralNodeTestsBuilder builder = new ProceduralNodeTestsBuilder().With(new LimbIkNode { Limb = "Spine" });
        PoseGraphInstance instance = builder.BuildInstance();
        Vector3 target = new(0.15f, 1.55f, 0.2f);
        instance.Inputs.SetTarget("Spine", new RigTarget(target, Quaternion.Identity, false, 1));

        ModelPose pose = builder.Run(instance);

        pose.GetPosition(builder.Joint("head")).Should().BeApproximately(target, 2e-3f);
        pose.GetPosition(builder.Joint("spine")).Should().BeApproximately(new Vector3(0, 1.15f, 0), 1e-5f);
    }

    [Theory]
    [InlineData("Tail")]
    [InlineData("Arm.Left")]
    public void PassesThePoseOnWithoutALimbOrATarget(string limb)
    {
        ProceduralNodeTestsBuilder builder = new ProceduralNodeTestsBuilder().WithDrivenTarget(new Vector3(0.6f, 1.3f, 0.2f), 0).With(new LimbIkNode { Limb = limb });
        PoseGraphInstance instance = builder.BuildInstance();
        instance.Inputs.SetTarget("Tail", new RigTarget(Vector3.Zero, Quaternion.Identity, false, 1));

        ModelPose pose = builder.Run(instance);

        pose.GetPosition(builder.Joint("hand_l")).Should().BeApproximately(new Vector3(0.8f, 1.5f, 0), 1e-5f);
    }

    [Fact]
    public void PassesThePoseOnForACharacterWithoutARig()
    {
        ProceduralNodeTestsBuilder builder = new ProceduralNodeTestsBuilder().With(new LimbIkNode { Limb = "Arm.Left" });
        PoseGraphInstance instance = builder.BuildInstance();
        instance.Rig = null;
        instance.Inputs.SetTarget("Arm.Left", new RigTarget(new Vector3(0.5f, 1.2f, 0.3f), Quaternion.Identity, false, 1));

        ModelPose pose = builder.Run(instance);

        pose.GetPosition(builder.Joint("hand_l")).Should().BeApproximately(new Vector3(0.8f, 1.5f, 0), 1e-5f);
    }
}
