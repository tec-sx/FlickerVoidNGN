using System.Numerics;
using Straylight.Extensions.Character.Feet;
using Straylight.Framework.Animation.Actors;
using Straylight.Framework.Animation.Graphs;
using Straylight.Framework.Animation.Procedural;
using Straylight.Framework.Animation.Skeletons;
using Straylight.Framework.Animation.Tests;
using Straylight.Framework.Animation.Tests.Procedural;

namespace Straylight.Extensions.Character.Tests.Feet;

public sealed class FeetNodeTests
{
    private static readonly Vector3 LeftFoot = new(0.1f, 0.1f, 0);
    private static readonly Vector3 RightFoot = new(-0.1f, 0.1f, 0);
    private static readonly Vector3 LeftForefoot = new(0.12f, 0.1f, 0.3f);
    private static readonly Vector3 RightForefoot = new(-0.12f, 0.1f, 0.3f);
    private static readonly Vector3 Chest = new(0, 1.35f, 0);

    [Fact]
    public void StandsAFootOnAStep()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build();
        Ground(instance, 0.2f, 0);

        ModelPose pose = builder.Run(instance);

        pose.GetPosition(builder.Joint("foot_l")).Should().BeApproximately(LeftFoot + new Vector3(0, 0.2f, 0), 1e-3f);
        pose.GetPosition(builder.Joint("foot_r")).Should().BeApproximately(RightFoot, 1e-3f);
        pose.GetPosition(builder.Joint("pelvis")).Should().BeApproximately(new Vector3(0, 1, 0), 1e-5f);
    }

    [Fact]
    public void StandsAFootOnAStepAboveAFloorBelowTheOrigin()
    {
        ProceduralNodeTestsBuilder builder = CharacterNodeTestsBuilder.Create(floor: -0.5f).With(new FeetNode(CharacterNodeTestsBuilder.Trait));
        PoseGraphInstance instance = builder.BuildInstance();
        Ground(instance, -0.3f, -0.5f);

        ModelPose pose = builder.Run(instance);

        pose.GetPosition(builder.Joint("foot_l")).Should().BeApproximately(LeftFoot + new Vector3(0, 0.2f, 0), 1e-3f, "the step is 0.2 m above the floor its clips stand on");
        pose.GetPosition(builder.Joint("foot_r")).Should().BeApproximately(RightFoot, 1e-3f);
        pose.GetPosition(builder.Joint("pelvis")).Should().BeApproximately(new Vector3(0, 1, 0), 1e-5f);
    }

    [Fact]
    public void LowersThePelvisForAFootBelowTheFloor()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build();
        Ground(instance, -0.2f, 0);

        ModelPose pose = builder.Run(instance);

        pose.GetPosition(builder.Joint("pelvis")).Should().BeApproximately(new Vector3(0, 0.8f, 0), 1e-5f);
        pose.GetPosition(builder.Joint("foot_l")).Should().BeApproximately(LeftFoot - new Vector3(0, 0.2f, 0), 1e-3f);
        pose.GetPosition(builder.Joint("foot_r")).Should().BeApproximately(RightFoot, 1e-3f);
    }

    [Fact]
    public void LowersThePelvisForAFootBelowTheFloorOnLegsThatAreChainsOfTwoJoints()
    {
        ProceduralNodeTestsBuilder builder = CharacterNodeTestsBuilder.Create().With(new FeetNode(CharacterNodeTestsBuilder.Trait));
        builder.Actor.Ik.Limbs["Leg.Left"] = new ActorLimb { Root = "calf_l", End = "foot_l", Solver = IkSolver.Chain };
        builder.Actor.Ik.Limbs["Leg.Right"] = new ActorLimb { Root = "calf_r", End = "foot_r", Solver = IkSolver.Chain };
        PoseGraphInstance instance = builder.BuildInstance();
        Ground(instance, -0.2f, 0);

        ModelPose pose = builder.Run(instance);

        pose.GetPosition(builder.Joint("pelvis")).Y.Should().BeApproximately(0.8f, 0.01f, "a chain reaches as far as all its bones from its root");
        pose.GetPosition(builder.Joint("foot_l")).Should().BeApproximately(LeftFoot - new Vector3(0, 0.2f, 0), 0.01f);
    }

    [Fact]
    public void IgnoresGroundFartherThanAStep()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build();
        Ground(instance, 0.8f, 0);

        ModelPose pose = builder.Run(instance);

        pose.GetPosition(builder.Joint("foot_l")).Should().BeApproximately(LeftFoot, 1e-3f);
    }

    [Fact]
    public void TiltsAPlantedFootWithTheSlope()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build();
        Vector3 normal = Vector3.Transform(Vector3.UnitY, Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.35f));
        CharacterNodeTestsBuilder.Feet(instance).Ground[FeetState.Left] = new GroundHit(true, new Vector3(0.1f, 0, 0), normal);

        ModelPose pose = builder.Run(instance);

        Vector3 up = Vector3.Transform(Vector3.UnitY, pose.GetRotation(builder.Joint("foot_l")));
        up.Should().BeApproximately(normal, 1e-4f);
    }

    [Fact]
    public void HoldsAPlantedFootInTheWorldWhileTheBodyMoves()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build();
        Ground(instance, 0, 0);
        builder.Run(instance);
        instance.Inputs.Place = new JointTransform(Quaternion.Identity, new Vector3(0, 0, 0.1f), Vector3.One);

        ModelPose pose = builder.Run(instance);

        pose.GetPosition(builder.Joint("foot_l")).Should().BeApproximately(LeftFoot - new Vector3(0, 0, 0.1f), 1e-3f);
    }

    [Fact]
    public void LowersThePelvisForALockedFootOutOfReach()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build();
        Ground(instance, 0, 0);
        builder.Run(instance);
        instance.Inputs.Place = new JointTransform(Quaternion.Identity, new Vector3(0, 0, 0.25f), Vector3.One);

        ModelPose pose = builder.Run(instance);

        pose.GetPosition(builder.Joint("foot_l")).Should().BeApproximately(LeftFoot - new Vector3(0, 0, 0.25f), 1e-3f);
        pose.GetPosition(builder.Joint("pelvis")).Y.Should().BeLessThan(1);
    }

    [Fact]
    public void LetsALockedFootGoWhenItDriftsTooFar()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build();
        Ground(instance, 0, 0);
        builder.Run(instance);
        instance.Inputs.Place = new JointTransform(Quaternion.Identity, new Vector3(0, 0, 0.5f), Vector3.One);

        float first = LeftFoot.Z - builder.Run(instance, 0.02f).GetPosition(builder.Joint("foot_l")).Z;
        float second = LeftFoot.Z - builder.Run(instance, 0.02f).GetPosition(builder.Joint("foot_l")).Z;
        ModelPose there = builder.Run(instance, 0.1f);

        first.Should().BeInRange(0.15f, 0.3f, "it takes a quick step and does not jump, nor is it left farther behind than it may drift");
        second.Should().BeInRange(0.05f, first - 0.05f);
        there.GetPosition(builder.Joint("foot_l")).Should().BeApproximately(LeftFoot, 1e-3f);
    }

    [Fact]
    public void EasesTowardNewGround()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build();
        Ground(instance, 0, 0);
        builder.Run(instance);
        Ground(instance, 0.2f, 0);

        ModelPose pose = builder.Run(instance);

        float height = pose.GetPosition(builder.Joint("foot_l")).Y;
        height.Should().BeGreaterThan(0.1f).And.BeLessThan(0.2f);
    }

    [Fact]
    public void EasesTheFeetOutWhenTheyAreOffAndBackInWhenOn()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build();
        Ground(instance, 0.2f, 0);
        builder.Run(instance);
        CharacterNodeTestsBuilder.Feet(instance).Off = true;

        ModelPose easing = builder.Run(instance, 0.1f);
        float easingHeight = easing.GetPosition(builder.Joint("foot_l")).Y;
        ModelPose off = builder.Run(instance, 1);
        float offHeight = off.GetPosition(builder.Joint("foot_l")).Y;
        CharacterNodeTestsBuilder.Feet(instance).Off = false;
        ModelPose back = builder.Run(instance, 0.1f);
        float backHeight = back.GetPosition(builder.Joint("foot_l")).Y;

        easingHeight.Should().BeGreaterThan(LeftFoot.Y + 0.01f).And.BeLessThan(LeftFoot.Y + 0.19f, "the feet ease out over a moment");
        offHeight.Should().BeApproximately(LeftFoot.Y, 1e-4f, "off, the foot stands where the animation puts it");
        backHeight.Should().BeGreaterThan(LeftFoot.Y + 0.01f).And.BeLessThan(LeftFoot.Y + 0.19f, "and eases back in");
    }

    [Fact]
    public void LeavesWhereTheFeetEndedForTheNextRays()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build();
        Ground(instance, 0.2f, 0);

        builder.Run(instance);

        CharacterNodeTestsBuilder.Feet(instance).HasFeet.Should().BeTrue();
        CharacterNodeTestsBuilder.Feet(instance).Feet[FeetState.Left].Should().BeApproximately(LeftFoot + new Vector3(0, 0.2f, 0), 1e-3f);
        CharacterNodeTestsBuilder.Feet(instance).Feet[FeetState.Right].Should().BeApproximately(RightFoot, 1e-3f);
    }

    [Fact]
    public void StandsAFourLeggedCharactersForefeetOnTheGroundUnderThem()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = BuildFourLegged();
        Ground(instance, 0, 0);
        GroundFront(instance, 0.2f, 0);

        ModelPose pose = builder.Run(instance);

        pose.GetPosition(builder.Joint("forefoot_l")).Should().BeApproximately(LeftForefoot + new Vector3(0, 0.2f, 0), 1e-3f);
        pose.GetPosition(builder.Joint("forefoot_r")).Should().BeApproximately(RightForefoot, 1e-3f);
        pose.GetPosition(builder.Joint("chest")).Should().BeApproximately(Chest, 1e-5f);
        CharacterNodeTestsBuilder.Feet(instance).Feet[FeetState.FrontLeft].Should().BeApproximately(LeftForefoot + new Vector3(0, 0.2f, 0), 1e-3f);
    }

    [Fact]
    public void LowersTheChestForAForefootBelowTheFloorAndLeavesThePelvis()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = BuildFourLegged();
        Ground(instance, 0, 0);
        GroundFront(instance, -0.15f, -0.1f);

        ModelPose pose = builder.Run(instance);

        pose.GetPosition(builder.Joint("chest")).Should().BeApproximately(Chest - new Vector3(0, 0.15f, 0), 1e-5f);
        pose.GetPosition(builder.Joint("pelvis")).Should().BeApproximately(new Vector3(0, 1, 0), 1e-5f);
        pose.GetPosition(builder.Joint("forefoot_l")).Should().BeApproximately(LeftForefoot - new Vector3(0, 0.15f, 0), 1e-3f);
        pose.GetPosition(builder.Joint("forefoot_r")).Should().BeApproximately(RightForefoot - new Vector3(0, 0.1f, 0), 1e-3f);
    }

    [Fact]
    public void LowersTheChestOnlyAsFarAsThePelvisHasNotAlready()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = BuildFourLegged();
        Ground(instance, -0.2f, -0.2f);
        GroundFront(instance, -0.2f, -0.2f);

        ModelPose pose = builder.Run(instance);

        pose.GetPosition(builder.Joint("pelvis")).Should().BeApproximately(new Vector3(0, 0.8f, 0), 1e-5f);
        pose.GetPosition(builder.Joint("chest")).Should().BeApproximately(Chest - new Vector3(0, 0.2f, 0), 1e-5f);
    }

    [Fact]
    public void LeavesTheForelegsToTheAnimationOfATwoLeggedCharacter()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build();
        Ground(instance, 0, 0);
        GroundFront(instance, 0.2f, 0.2f);

        ModelPose pose = builder.Run(instance);

        pose.GetPosition(builder.Joint("forefoot_l")).Should().BeApproximately(LeftForefoot, 1e-4f);
    }

    private static (ProceduralNodeTestsBuilder Builder, PoseGraphInstance Instance) BuildFourLegged()
    {
        ProceduralNodeTestsBuilder builder = CharacterNodeTestsBuilder.Create(forelegs: true).With(new FeetNode(CharacterNodeTestsBuilder.Trait));
        return (builder, builder.BuildInstance());
    }

    private static void GroundFront(PoseGraphInstance instance, float left, float right)
    {
        CharacterNodeTestsBuilder.Feet(instance).Ground[FeetState.FrontLeft] = new GroundHit(true, new Vector3(0.12f, left, 0.3f), Vector3.UnitY);
        CharacterNodeTestsBuilder.Feet(instance).Ground[FeetState.FrontRight] = new GroundHit(true, new Vector3(-0.12f, right, 0.3f), Vector3.UnitY);
    }

    private static (ProceduralNodeTestsBuilder Builder, PoseGraphInstance Instance) Build(FeetNode? node = null)
    {
        ProceduralNodeTestsBuilder builder = CharacterNodeTestsBuilder.Create().With(node ?? new FeetNode(CharacterNodeTestsBuilder.Trait));
        return (builder, builder.BuildInstance());
    }

    private static void Ground(PoseGraphInstance instance, float left, float right)
    {
        CharacterNodeTestsBuilder.Feet(instance).Ground[FeetState.Left] = new GroundHit(true, new Vector3(0.1f, left, 0), Vector3.UnitY);
        CharacterNodeTestsBuilder.Feet(instance).Ground[FeetState.Right] = new GroundHit(true, new Vector3(-0.1f, right, 0), Vector3.UnitY);
    }

    [Fact]
    public void TiltsAFootFullyWhenItsAlignHeightIsNone()
    {
        (ProceduralNodeTestsBuilder builder, PoseGraphInstance instance) = Build(new FeetNode(CharacterNodeTestsBuilder.Trait) { AlignHeight = 0 });
        Vector3 normal = Vector3.Transform(Vector3.UnitY, Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.2f));
        CharacterNodeTestsBuilder.Feet(instance).Ground[FeetState.Left] = new GroundHit(true, new Vector3(0.1f, 0, 0), normal);

        ModelPose pose = builder.Run(instance);

        Vector3 up = Vector3.Transform(Vector3.UnitY, pose.GetRotation(builder.Joint("foot_l")));
        up.Should().BeApproximately(normal, 1e-4f);
    }
}
