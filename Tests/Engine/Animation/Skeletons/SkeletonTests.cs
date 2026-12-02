using System.Numerics;

using FlickerVoid.Engine.Animation.Skeletons;

namespace FlickerVoid.Engine.Animation.Tests.Skeletons;

public class SkeletonTests
{
    private readonly SkeletonTestsBuilder _builder = new();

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
    public void TheHumanoidHasTheMannequinsJointsInParentFirstOrder()
    {
        Skeleton humanoid = SkeletonTestsBuilder.LoadHumanoid();

        string[] mannequin =
        [
            "root", "pelvis", "spine_01", "spine_02", "spine_03", "spine_04", "spine_05", "neck_01", "neck_02", "head",
            "clavicle_l", "upperarm_l", "lowerarm_l", "hand_l", "index_metacarpal_l", "index_01_l", "index_02_l", "index_03_l",
            "middle_metacarpal_l", "middle_03_l", "ring_metacarpal_l", "ring_03_l", "pinky_metacarpal_l", "pinky_03_l",
            "thumb_01_l", "thumb_02_l", "thumb_03_l", "lowerarm_twist_01_l", "lowerarm_twist_02_l", "upperarm_twist_01_l",
            "upperarm_twist_02_l", "clavicle_r", "hand_r", "thumb_03_r", "thigh_l", "calf_l", "foot_l", "ball_l", "calf_twist_01_l",
            "calf_twist_02_l", "thigh_twist_01_l", "thigh_twist_02_l", "thigh_r", "ball_r", "ik_foot_root", "ik_foot_l", "ik_foot_r",
            "ik_hand_root", "ik_hand_gun", "ik_hand_l", "ik_hand_r", "interaction", "center_of_mass",
        ];
        humanoid.Names.Should().Contain(mannequin);
        humanoid.JointCount.Should().Be(93);
        humanoid.Parents[humanoid.Find("ik_hand_l")].Should().Be(humanoid.Find("ik_hand_gun"));
        humanoid.Parents[humanoid.Find("ball_r")].Should().Be(humanoid.Find("foot_r"));
    }

    [Fact]
    public void TheHumanoidStandsOnTheGroundFacingForward()
    {
        Skeleton humanoid = SkeletonTestsBuilder.LoadHumanoid();

        Vector3 ball = humanoid.ModelRestPose[humanoid.Find("ball_l")].Translation;
        Vector3 head = humanoid.ModelRestPose[humanoid.Find("head")].Translation;
        Vector3 leftHand = humanoid.ModelRestPose[humanoid.Find("hand_l")].Translation;
        Vector3 ikLeftHand = humanoid.ModelRestPose[humanoid.Find("ik_hand_l")].Translation;

        ball.Y.Should().BeInRange(0, 0.05f);
        ball.Z.Should().BeGreaterThan(0.05f);
        head.Y.Should().BeInRange(1.5f, 1.7f);
        leftHand.X.Should().BeGreaterThan(0.4f);
        ikLeftHand.Should().BeApproximately(leftHand, 1e-4f);
    }

    [Fact]
    public void TheHumanoidMirrorsItsSidesAndHasItsMasks()
    {
        Skeleton humanoid = SkeletonTestsBuilder.LoadHumanoid();

        humanoid.Mirror[humanoid.Find("pinky_02_l")].Should().Be(humanoid.Find("pinky_02_r"));
        humanoid.Mirror[humanoid.Find("ik_hand_l_weight")].Should().Be(humanoid.Find("ik_hand_r_weight"));
        humanoid.Mirror[humanoid.Find("ik_hand_gun")].Should().Be(humanoid.Find("ik_hand_gun"));
        humanoid.Masks.Keys.Should().BeEquivalentTo(["Spine", "Arms", "Legs", "Fingers", "Twist", "IK", "UpperBody"]);
        humanoid.FindMask("UpperBody")![humanoid.Find("hand_r")].Should().Be(1);
        humanoid.FindMask("UpperBody")![humanoid.Find("spine_01")].Should().Be(0.25f);
        humanoid.FindMask("Fingers")![humanoid.Find("thumb_03_l")].Should().Be(1);
        humanoid.IsTranslated(humanoid.Find("ik_foot_l_weight")).Should().BeTrue();
        humanoid.IsTranslated(humanoid.Find("spine_03")).Should().BeFalse();
    }
}
