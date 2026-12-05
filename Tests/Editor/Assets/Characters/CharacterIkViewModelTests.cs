using System.Text.Json.Nodes;

using FlickerVoid.Editor.Assets.Characters;
using FlickerVoid.Engine.Animation.Characters;

namespace FlickerVoid.Editor.Assets.Tests.Characters;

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
        ik.Lock = false;

        CharacterIk saved = _builder.OpenTool(Hero).Document.File.Ik;
        saved.Look.Yaw.Should().Be(70);
        saved.Look.Pitch.Should().Be(45);
        saved.Look.Joints["head"].Should().Be(0.5f);
        saved.Feet.Left.Should().Be("Leg.Left");
        saved.Feet.Lock.Should().BeFalse();
        JsonObject look = _builder.ReadHeld(Hero)["ik"]!["look"]!.AsObject();
        look.ContainsKey("pitch").Should().BeFalse();
    }

    [Fact]
    public void AJiggleChainIsAddedWithItsJointsAndSpring()
    {
        CharacterJiggleViewModel jiggle = _builder.WithHumanoidAndHero().OpenTool(Hero).Jiggle;

        jiggle.AddChainCommand.Execute(null);
        jiggle.AddJoint("spine_05");
        jiggle.AddJoint("neck_01");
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

    public void Dispose() => _builder.Dispose();
}
