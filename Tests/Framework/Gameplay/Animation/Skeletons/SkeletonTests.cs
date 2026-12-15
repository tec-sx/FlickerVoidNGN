using System;
using System.Numerics;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Tests.Skeletons;

public class SkeletonTests
{
    private readonly SkeletonTestsBuilder _builder = new SkeletonTestsBuilder();

    [Fact]
    public void KeepsTheJointsInTheirOrderWithTheirParents()
    {
        Skeleton skeleton = _builder.WithBody().Build();

        skeleton.JointCount.Should().Be(9);
        skeleton.Find("hand_l").Should().Be(4);
        skeleton.Parents[4].Should().Be(skeleton.Find("arm_l"));
        skeleton.Parents[0].Should().Be(-1);
        skeleton.Find("tail").Should().Be(-1);
    }

    [Fact]
    public void PlacesEveryJointInTheSkeletonsSpaceThroughItsParents()
    {
        Skeleton skeleton = _builder.WithBody().Build();

        int hand = skeleton.Find("hand_l");

        skeleton.ModelRestPose[hand].Translation.Should().BeApproximately(new Vector3(0.7f, 1.5f, 0), 1e-5f);
    }

    [Fact]
    public void TurnsAChildWithItsParent()
    {
        Quaternion quarter = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2);
        Skeleton skeleton = _builder.WithJoint("root", null, Vector3.Zero, quarter).WithJoint("tip", "root", new Vector3(1, 0, 0)).Build();

        skeleton.ModelRestPose[1].Translation.Should().BeApproximately(new Vector3(0, 0, -1), 1e-5f);
    }

    [Fact]
    public void RefusesAJointListedBeforeItsParent()
    {
        _builder.WithJoint("root", null, Vector3.Zero).WithJoint("hand", "arm", Vector3.One).WithJoint("arm", "root", Vector3.One);

        Action build = () => _builder.Build();

        build.Should().Throw<InvalidDataException>().WithMessage("*hand*arm*");
    }

    [Fact]
    public void RefusesTwoJointsOfOneName()
    {
        _builder.WithJoint("root", null, Vector3.Zero).WithJoint("root", "root", Vector3.One);

        Action build = () => _builder.Build();

        build.Should().Throw<InvalidDataException>().WithMessage("*root twice*");
    }

    [Fact]
    public void ABranchWeighsAJointAndEverythingUnderIt()
    {
        Skeleton skeleton = _builder.WithBody().WithBranch("UpperBody", "spine", 1).Build();

        JointMask mask = skeleton.FindMask("UpperBody")!;

        mask[skeleton.Find("hand_r")].Should().Be(1);
        mask[skeleton.Find("spine")].Should().Be(1);
        mask[skeleton.Find("pelvis")].Should().Be(0);
        mask[skeleton.Find("leg_l")].Should().Be(0);
    }

    [Fact]
    public void ADeeperBranchWinsAndSingleJointsWinOverBranches()
    {
        Skeleton skeleton = _builder.WithBody()
            .WithBranch("Soft", "spine", 0.5f)
            .WithBranch("Soft", "arm_l", 1)
            .WithMaskJoint("Soft", "hand_r", 0.1f)
            .Build();

        JointMask mask = skeleton.FindMask("Soft")!;

        mask[skeleton.Find("spine")].Should().Be(0.5f);
        mask[skeleton.Find("hand_l")].Should().Be(1);
        mask[skeleton.Find("arm_r")].Should().Be(0.5f);
        mask[skeleton.Find("hand_r")].Should().Be(0.1f);
    }

    [Fact]
    public void RefusesAMaskNamingAJointItDoesNotHave()
    {
        _builder.WithBody().WithBranch("Tail", "tail_01", 1);

        Action build = () => _builder.Build();

        build.Should().Throw<InvalidDataException>().WithMessage("*mask Tail*tail_01*");
    }

    [Fact]
    public void PairsJointsWhoseNamesDifferByTheirSide()
    {
        Skeleton skeleton = _builder.WithBody().Build();

        skeleton.Mirror[skeleton.Find("hand_l")].Should().Be(skeleton.Find("hand_r"));
        skeleton.Mirror[skeleton.Find("leg_r")].Should().Be(skeleton.Find("leg_l"));
        skeleton.Mirror[skeleton.Find("spine")].Should().Be(skeleton.Find("spine"));
    }

    [Fact]
    public void PairsJointsNamedByHand()
    {
        Skeleton skeleton = _builder.WithBody().WithJoint("ear_a", "spine", Vector3.One).WithJoint("ear_b", "spine", Vector3.One).WithMirrorPair("ear_a", "ear_b").Build();

        skeleton.Mirror[skeleton.Find("ear_b")].Should().Be(skeleton.Find("ear_a"));
    }

    [Fact]
    public void TranslatesTheJointsItsPatternsName()
    {
        Skeleton skeleton = _builder.WithBody().WithTranslated("pelvis", "arm_*").Build();

        skeleton.IsTranslated(skeleton.Find("pelvis")).Should().BeTrue();
        skeleton.IsTranslated(skeleton.Find("arm_r")).Should().BeTrue();
        skeleton.IsTranslated(skeleton.Find("hand_r")).Should().BeFalse();
        skeleton.IsTranslated(skeleton.Find("root")).Should().BeFalse();
    }

    [Fact]
    public void AModelsOwnRigTranslatesEveryJoint()
    {
        Skeleton skeleton = Skeleton.FromRig(["Hips", "Tail"], [-1, 0], [JointTransform.Identity, JointTransform.Identity]);

        skeleton.IsTranslated(0).Should().BeTrue();
        skeleton.IsTranslated(1).Should().BeTrue();
    }

    [Fact]
    public void APairByHandLeavesTheCounterpartsByNameMirroringThemselves()
    {
        Skeleton skeleton = _builder.WithBody().WithJoint("ear_a", "spine", Vector3.One).WithMirrorPair("hand_l", "ear_a").Build();

        skeleton.Mirror[skeleton.Find("hand_l")].Should().Be(skeleton.Find("ear_a"));
        skeleton.Mirror[skeleton.Find("ear_a")].Should().Be(skeleton.Find("hand_l"));
        skeleton.Mirror[skeleton.Find("hand_r")].Should().Be(skeleton.Find("hand_r"), "every joint's mirror's mirror is the joint itself");
    }
}
