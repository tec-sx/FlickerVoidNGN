using FlickerVoid.EditorLegacy.Core.Characters;
using FlickerVoid.EngineLegacy.Animation.Characters;

namespace FlickerVoid.EditorLegacy.Core.Tests.Characters;

public sealed class CharacterLightsTests
{
    private readonly CharacterOverlayTestsBuilder _builder = new();

    [Fact]
    public void ALimbLightsItsBonesFromRootToEnd()
    {
        _builder.File.Ik.Limbs["Arm.Right"] = new CharacterLimb { Root = "spine", End = "hand_r" };

        IReadOnlyList<int> joints = CharacterLights.FindJoints(new CharacterLight(CharacterSetupSection.Limbs, ["Arm.Right"]), _builder.File, _builder.Skeleton);

        joints.Select(joint => _builder.Skeleton.Names[joint]).Should().Equal("spine", "hand_r");
    }

    [Fact]
    public void TheLookFeetChainsAndImpulsesLightTheJointsTheyName()
    {
        CharacterFile file = _builder.File;
        file.Ik.Limbs["Leg.Left"] = new CharacterLimb { Root = "pelvis", End = "foot_l" };
        file.Ik.Feet.Left = "Leg.Left";
        file.Ik.Look.Joints["spine"] = 0.3f;
        file.Ik.Look.Joints["head"] = 0.7f;
        file.Jiggle["Tail"] = new CharacterJiggle { Joints = ["foot_r"] };
        file.Impulses["Hit"] = new CharacterImpulse { Joints = [new CharacterImpulseJoint { Joint = "hand_r" }] };

        string[] look = Names(new CharacterLight(CharacterSetupSection.Look, []));
        string[] feet = Names(new CharacterLight(CharacterSetupSection.Feet, []));
        string[] chain = Names(new CharacterLight(CharacterSetupSection.Chains, ["Tail"]));
        string[] impulses = Names(new CharacterLight(CharacterSetupSection.Impulses, []));

        look.Should().Equal("spine", "head");
        feet.Should().Equal("pelvis", "foot_l");
        chain.Should().Equal("foot_r");
        impulses.Should().Equal("hand_r");
    }

    [Fact]
    public void AJointLightsTheChainOrLimbItBelongsToFirstThenTheLook()
    {
        CharacterFile file = _builder.File;
        file.Ik.Limbs["Arm.Right"] = new CharacterLimb { Root = "spine", End = "hand_r" };
        file.Ik.Look.Joints["head"] = 1;
        file.Jiggle["Tail"] = new CharacterJiggle { Joints = ["foot_r"] };

        CharacterLight? hand = CharacterLights.FindAt(file, _builder.Skeleton, "hand_r");
        CharacterLight? tail = CharacterLights.FindAt(file, _builder.Skeleton, "foot_r");
        CharacterLight? head = CharacterLights.FindAt(file, _builder.Skeleton, "head");
        CharacterLight? none = CharacterLights.FindAt(file, _builder.Skeleton, "foot_l");

        hand.Should().Be(new CharacterLight(CharacterSetupSection.Limbs, ["Arm.Right"]));
        tail.Should().Be(new CharacterLight(CharacterSetupSection.Chains, ["Tail"]));
        head.Should().Be(new CharacterLight(CharacterSetupSection.Look, []));
        none.Should().BeNull();
    }

    [Fact]
    public void TheOverlayDrawsTheLitBonesNamed()
    {
        _builder.File.Ik.Limbs["Arm.Right"] = new CharacterLimb { Root = "spine", End = "hand_r" };
        _builder.Overlay.ShowsFootprints = false;
        int unlit = _builder.Draw().Vertices.Length;

        _builder.Overlay.Light = new CharacterLight(CharacterSetupSection.Limbs, ["Arm.Right"]);
        int lit = _builder.Draw().Vertices.Length;

        lit.Should().BeGreaterThan(unlit);
        _builder.Overlay.Labels.Should().Contain(static label => label.Text == "Arm.Right" && label.Kind == CharacterLabelKind.Limb);
    }

    private string[] Names(CharacterLight light)
    {
        IReadOnlyList<int> joints = CharacterLights.FindJoints(light, _builder.File, _builder.Skeleton);
        return [.. joints.Select(joint => _builder.Skeleton.Names[joint])];
    }
}
