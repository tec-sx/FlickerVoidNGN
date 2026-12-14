using System.Text.Json.Nodes;

using FlickerVoid.EditorLegacy.Assets.Characters;
using FlickerVoid.EngineLegacy.Animation.Characters;

namespace FlickerVoid.EditorLegacy.Assets.Tests.Characters;

public sealed class CharacterIkViewModelTests : IDisposable
{
    private const string Hero = "Characters/Hero.fvcharacter";

    private readonly CharacterDocumentTestsBuilder _builder = new();

    [Fact]
    public void ALimbIsAddedWithItsRootEndAndSolver()
    {
        CharacterIkViewModel ik = _builder.WithHumanoidAndHero().OpenTool(Hero).Ik;

        ik.AddLimbCommand.Execute(null);
        ik.LimbRoot = "upperarm_l";
        ik.LimbEnd = "hand_l";
        ik.LimbSolver = IkSolver.ThreeBone;

        CharacterIkViewModel reopened = _builder.OpenTool(Hero).Ik;
        CharacterIkRow limb = reopened.Limbs.Single();
        limb.Name.Should().Be("Limb");
        limb.Detail.Should().Be("upperarm_l to hand_l");
        limb.Note.Should().Be("3-bone");
    }

    [Fact]
    public void TheFeetWaitForALimb()
    {
        CharacterIkViewModel ik = _builder.WithHumanoidAndHero().OpenTool(Hero).Ik;
        bool before = ik.HasLimbs;

        ik.AddLimbCommand.Execute(null);

        before.Should().BeFalse("the feet have no limb to name before one is added");
        ik.HasLimbs.Should().BeTrue();
    }

    [Fact]
    public void TheListsStayWhileTheyNameTheSameAndAChoiceTheyClearWritesNothing()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().OpenTool(Hero);
        CharacterIkViewModel ik = tool.Ik;
        ik.AddLimbCommand.Execute(null);
        ik.LimbRoot = "thigh_l";
        ik.FeetLeft = "Limb";
        IReadOnlyList<string> joints = tool.JointNames;
        IReadOnlyList<string> limbs = ik.LimbNames;

        ik.Yaw = 60;
        ik.FeetLeft = null!;
        ik.LimbRoot = null!;

        tool.JointNames.Should().BeSameAs(joints);
        ik.LimbNames.Should().BeSameAs(limbs);
        ik.FeetLeft.Should().Be("Limb");
        ik.LimbRoot.Should().Be("thigh_l");
    }

    [Fact]
    public void AnAnimationDrivenTargetTakesItsWeightFromAJointOrACurve()
    {
        CharacterIkViewModel ik = _builder.WithHumanoidAndHero().OpenTool(Hero).Ik;

        ik.AddTargetCommand.Execute(null);
        ik.Target = "ik_hand_l";
        ik.WeightFrom = DrivenWeight.Curve;
        ik.Weight = "IK.Arm.Left";

        CharacterDrivenTarget target = _builder.OpenTool(Hero).Document.File.Ik.AnimationDriven["Target"];
        target.Target.Should().Be("ik_hand_l");
        target.WeightFrom.Should().Be(DrivenWeight.Curve);
        target.Weight.Should().Be("IK.Arm.Left");
    }

    [Fact]
    public void LookAndFeetWriteOnlyWhatChanged()
    {
        CharacterIkViewModel ik = _builder.WithHumanoidAndHero().OpenTool(Hero).Ik;

        ik.Yaw = 70;
        ik.AddLookJoint("head");
        ik.LookJoints.Single().Share = 0.5f;
        ik.FeetLeft = "Leg.Left";
        ik.FeetFrontRight = "Leg.Left";
        ik.Lock = false;

        ik.IsFeetFrontRightChanged.Should().BeTrue();
        ik.IsFeetFrontLeftChanged.Should().BeFalse();
        CharacterIk saved = _builder.OpenTool(Hero).Document.File.Ik;
        saved.Look.Yaw.Should().Be(70);
        saved.Look.Pitch.Should().Be(45);
        saved.Look.Joints["head"].Should().Be(0.5f);
        saved.Feet.Left.Should().Be("Leg.Left");
        saved.Feet.FrontRight.Should().Be("Leg.Left");
        saved.Feet.FrontLeft.Should().BeEmpty();
        saved.Feet.Lock.Should().BeFalse();
        JsonObject look = _builder.ReadHeld(Hero)["ik"]!["look"]!.AsObject();
        look.ContainsKey("pitch").Should().BeFalse();
    }

    [Fact]
    public void AJiggleChainIsAddedWithItsJointsAndSpring()
    {
        CharacterJiggleViewModel jiggle = _builder.WithHumanoidAndHero().OpenTool(Hero).Jiggle;

        jiggle.AddChainCommand.Execute(null);
        jiggle.Joints = ["spine_05", "neck_01"];
        jiggle.Kind = JiggleKind.Hinge;
        jiggle.Stiffness = 80;
        jiggle.ConeAngle = 30;

        CharacterJiggle chain = _builder.OpenTool(Hero).Document.File.Jiggle["Chain"];
        chain.Joints.Should().Equal("spine_05", "neck_01");
        chain.Kind.Should().Be(JiggleKind.Hinge);
        chain.Stiffness.Should().Be(80);
        chain.ConeAngle.Should().Be(30);
        _builder.OpenTool(Hero).Jiggle.Chains.Single().Detail.Should().Be("2 joints");
    }

    [Fact]
    public void TheChosenEyesAreWrittenAsTheyAreChosen()
    {
        CharacterIkViewModel ik = _builder.WithHumanoidAndHero().OpenTool(Hero).Ik;
        IReadOnlyList<string> none = ik.EyeJoints;

        ik.EyeJoints = ["eye_l", "eye_r"];
        ik.EyeJoints = ["eye_r"];

        none.Should().BeEmpty();
        ik.EyeJoints.Should().Equal("eye_r");
        _builder.OpenTool(Hero).Document.File.Ik.Look.Eyes.Should().Equal("eye_r");
    }

    [Fact]
    public void ALimbsChainSetsItsRootAndEndAtOnce()
    {
        CharacterIkViewModel ik = _builder.WithHumanoidAndHero().OpenTool(Hero).Ik;
        ik.AddLimbCommand.Execute(null);

        ik.LimbChain = ["upperarm_l", "lowerarm_l", "hand_l"];

        ik.LimbRoot.Should().Be("upperarm_l");
        ik.LimbEnd.Should().Be("hand_l");
        ik.LimbChain.Should().Equal("upperarm_l", "hand_l");
        ik.IsLimbChainChanged.Should().BeTrue();
        _builder.OpenTool(Hero).Ik.Limbs.Single().Detail.Should().Be("upperarm_l to hand_l");
    }

    [Fact]
    public void TheWeightRowSaysWhereTheWeightComesFrom()
    {
        CharacterIkViewModel ik = _builder.WithHumanoidAndHero().OpenTool(Hero).Ik;
        ik.AddTargetCommand.Execute(null);
        string fromJoint = ik.WeightLabel;
        bool joint = ik.IsWeightJoint;

        ik.ChooseWeightFromCommand.Execute(DrivenWeight.Curve);

        fromJoint.Should().Be("Weight joint");
        joint.Should().BeTrue();
        ik.WeightLabel.Should().Be("Weight curve");
        ik.IsWeightCurve.Should().BeTrue();
    }

    [Fact]
    public void TheSolverIsChosenOnItsSegments()
    {
        CharacterIkViewModel ik = _builder.WithHumanoidAndHero().OpenTool(Hero).Ik;
        ik.AddLimbCommand.Execute(null);
        bool twoBone = ik.IsTwoBone;

        ik.ChooseSolverCommand.Execute(IkSolver.Chain);

        twoBone.Should().BeTrue();
        ik.IsChain.Should().BeTrue();
        ik.IsTwoBone.Should().BeFalse();
        ik.Limbs.Single().Note.Should().Be("chain");
    }

    [Fact]
    public void AValueTheFileSetsOverWhatItExtendsIsMarked()
    {
        _builder.WithHumanoidAndHero().Edit("Characters/Humanoid.fvcharacter", static json =>
            json["ik"] = JsonNode.Parse("""{ "look": { "yaw": 80, "pitch": 45 }, "limbs": { "Arm.Left": { "root": "upperarm_l", "end": "hand_l" } } }"""));
        CharacterIkViewModel ik = _builder.OpenTool(Hero).Ik;
        ik.SelectedLimb = ik.Limbs.Single();
        bool rootBefore = ik.IsLimbRootChanged;

        ik.Yaw = 60;
        ik.LimbEnd = "lowerarm_l";
        ik.SelectedLimb = ik.Limbs.Single();

        rootBefore.Should().BeFalse();
        ik.IsYawChanged.Should().BeTrue();
        ik.IsPitchChanged.Should().BeFalse();
        ik.IsLimbEndChanged.Should().BeTrue();
        ik.IsLimbRootChanged.Should().BeFalse();
    }

    [Fact]
    public void ALimbAndATargetAreRenamedAndRemoved()
    {
        CharacterIkViewModel ik = _builder.WithHumanoidAndHero().OpenTool(Hero).Ik;
        ik.AddLimbCommand.Execute(null);
        ik.LimbRoot = "thigh_l";
        ik.FeetLeft = "Limb";
        ik.FeetFrontLeft = "Limb";
        ik.AddTargetCommand.Execute(null);

        ik.RenameLimb("Leg.Left");
        ik.RemoveTargetCommand.Execute(null);

        CharacterIk saved = _builder.OpenTool(Hero).Document.File.Ik;
        saved.Limbs.Keys.Should().Equal("Leg.Left");
        saved.Limbs["Leg.Left"].Root.Should().Be("thigh_l");
        saved.Feet.Left.Should().Be("Leg.Left");
        saved.Feet.FrontLeft.Should().Be("Leg.Left");
        saved.AnimationDriven.Should().BeEmpty();
        ik.SelectedLimb!.Name.Should().Be("Leg.Left");
    }

    [Fact]
    public void TheChosenChainHoldsItsJointsAndItsLengthIsMixedWhileEachJointKeepsItsOwn()
    {
        CharacterJiggleViewModel jiggle = _builder.WithHumanoidAndHero().OpenTool(Hero).Jiggle;
        jiggle.AddChainCommand.Execute(null);
        jiggle.Joints = ["spine_04", "spine_05", "neck_01"];
        bool mixed = jiggle.IsLengthMixed;

        jiggle.Length = 0.2f;
        jiggle.ChooseKindCommand.Execute(JiggleKind.HalfCone);

        jiggle.Joints.Should().Equal("spine_04", "spine_05", "neck_01");
        jiggle.Chains.Single().Detail.Should().Be("3 joints");
        mixed.Should().BeTrue();
        jiggle.IsLengthMixed.Should().BeFalse();
        jiggle.IsHalfCone.Should().BeTrue();
        jiggle.Chains.Single().Note.Should().Be("Half");
    }

    [Fact]
    public void AChainCollidesWithTheProxiesTicked()
    {
        _builder.WithHumanoidAndHero().Edit("Characters/Hero.fvcharacter", static json =>
            json["parts"] = JsonNode.Parse("""
                {
                  "Back proxy": { "kind": "Proxy", "joint": "spine_03", "shape": "Capsule" },
                  "Head proxy": { "kind": "Proxy", "joint": "head", "shape": "Sphere" },
                  "Coat": { "kind": "Skin", "mesh": "Characters/Coat.glb" }
                }
                """));
        CharacterJiggleViewModel jiggle = _builder.OpenTool(Hero).Jiggle;
        jiggle.AddChainCommand.Execute(null);

        jiggle.Proxies[1].IsTicked = true;
        jiggle.Proxies[0].IsTicked = true;
        jiggle.Proxies[1].IsTicked = false;

        jiggle.Proxies.Select(static proxy => proxy.Name).Should().Equal("Back proxy", "Head proxy");
        jiggle.Proxies[0].Detail.Should().Be("capsule · spine_03");
        jiggle.Proxies[1].Detail.Should().Be("sphere · head");
        jiggle.CollidesNote.Should().Be("1 of 2");
        _builder.OpenTool(Hero).Document.File.Jiggle["Chain"].Collides.Should().Equal("Back proxy");
    }

    [Fact]
    public void AChainIsRenamedAndRemovedAndItsJointsChosenAgain()
    {
        CharacterJiggleViewModel jiggle = _builder.WithHumanoidAndHero().OpenTool(Hero).Jiggle;
        jiggle.AddChainCommand.Execute(null);
        jiggle.Joints = ["spine_04", "spine_05"];

        jiggle.RenameChain("Braid");
        jiggle.Joints = ["spine_05"];
        string kept = string.Join(',', _builder.OpenTool(Hero).Document.File.Jiggle["Braid"].Joints);
        jiggle.RemoveChainCommand.Execute(null);

        kept.Should().Be("spine_05");
        _builder.OpenTool(Hero).Document.File.Jiggle.Should().BeEmpty();
        jiggle.Selected.Should().BeNull();
    }

    public void Dispose() => _builder.Dispose();
}
