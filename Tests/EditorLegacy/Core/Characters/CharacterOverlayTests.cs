using System.Numerics;

using FlickerVoid.EditorLegacy.Core.Characters;
using FlickerVoid.EditorLegacy.Core.Overlays;
using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EditorLegacy.Core.Tests.Characters;

public sealed class CharacterOverlayTests
{
    private readonly CharacterOverlayTestsBuilder _builder = new();

    [Fact]
    public void JointsDrawABoneToEachParentAndADotOnEachJoint()
    {
        int joints = _builder.Draw().Vertices.Length;

        _builder.Overlay.ShowsJoints = false;
        _builder.Overlay.ShowsFootprints = false;
        int none = _builder.Draw().Vertices.Length;

        none.Should().Be(0);
        joints.Should().BeGreaterThan(5 * 6, "five bones of two triangles each, and the dots");
    }

    [Fact]
    public void NamesLabelEveryJointWhereThePlaceStandsIt()
    {
        _builder.Overlay.ShowsNames = true;
        _builder.Place = new Transform { Position = new Vector3(2, 0, 0) };

        _builder.Draw();

        _builder.Overlay.Labels.Select(static label => label.Text).Should().Equal("pelvis", "spine", "head", "hand_r", "foot_l", "foot_r");
        Vector3 head = _builder.Overlay.Labels[2].Point;
        head.X.Should().BeApproximately(2, 1e-5f);
        head.Y.Should().BeApproximately(1.6f, 1e-5f);
    }

    [Fact]
    public void ADrivenTargetsWeightIsKeptBetweenNoneAndWholeAndIsNoneWithoutItsJointAsTheIkReadsIt()
    {
        _builder.File.Ik.Limbs["Arm.Right"] = new CharacterLimb { Root = "spine", End = "hand_r" };
        _builder.File.Ik.AnimationDriven["Arm.Right"] = new CharacterDrivenTarget { Target = "hand_r", WeightFrom = DrivenWeight.Joint, Weight = "hand_r" };

        _builder.Draw();

        _builder.Overlay.Labels.Single(static label => label.Kind == CharacterLabelKind.Target).Note.Should().Be("weight 0.00", "the hand sits 0.4 to the -X");

        _builder.File.Ik.AnimationDriven["Arm.Right"].Weight = "tail";
        _builder.Draw();

        _builder.Overlay.Labels.Single(static label => label.Kind == CharacterLabelKind.Target).Note.Should().Be("weight 0.00");
    }

    [Fact]
    public void ASocketIsLabelledAtItsOffsetFromItsJointAndADrivenTargetWithTheWeightItsJointGives()
    {
        _builder.File.Sockets["Hand.Right"] = new CharacterSocket { Joint = "hand_r", Offset = new Vector3(0, 0, 0.1f) };
        _builder.File.Ik.Limbs["Arm.Right"] = new CharacterLimb { Root = "spine", End = "hand_r" };
        _builder.File.Ik.AnimationDriven["Arm.Right"] = new CharacterDrivenTarget { Target = "hand_r", WeightFrom = DrivenWeight.Joint, Weight = "foot_l" };

        _builder.Draw();

        CharacterLabel socket = _builder.Overlay.Labels.Single(static label => label.Kind == CharacterLabelKind.Socket);
        socket.Text.Should().Be("Hand.Right");
        socket.Point.Should().Be(new Vector3(-0.4f, 1.3f, 0.1f));
        CharacterLabel target = _builder.Overlay.Labels.Single(static label => label.Kind == CharacterLabelKind.Target);
        target.Text.Should().Be("hand_r");
        target.Note.Should().Be("weight 0.10", "the weight joint's own offset along X");
        target.Point.Should().Be(new Vector3(-0.4f, 1.3f, 0));

        _builder.Overlay.ShowsSockets = false;
        _builder.Overlay.ShowsIkTargets = false;
        _builder.Draw();
        _builder.Overlay.Labels.Should().BeEmpty();
    }

    [Fact]
    public void TheChosenLimbIsDrawnFromItsRootToItsEndAndNamedWithItsSolverBesideItsMiddle()
    {
        _builder.Overlay.ShowsJoints = false;
        _builder.Overlay.ShowsFootprints = false;
        _builder.File.Ik.Limbs["Arm.Right"] = new CharacterLimb { Root = "pelvis", End = "hand_r", Solver = IkSolver.ThreeBone };
        int unchosen = _builder.Draw().Vertices.Length;

        _builder.Overlay.ChosenLimb = "Arm.Right";
        int chosen = _builder.Draw().Vertices.Length;

        unchosen.Should().Be(0);
        chosen.Should().BeGreaterThan(0);
        CharacterLabel limb = _builder.Overlay.Labels.Single(static label => label.Kind == CharacterLabelKind.Limb);
        limb.Text.Should().Be("Arm.Right");
        limb.Note.Should().Be("3-bone");
        limb.Point.Should().Be(new Vector3(0, 1.3f, 0), "the spine, the middle of pelvis, spine and hand");
    }

    [Fact]
    public void TheLookIsAFanOfItsLimitsAboutItsLastJointAndEachFootIsNamedWithWhatItDoes()
    {
        _builder.Overlay.ShowsJoints = false;
        _builder.Overlay.ShowsFootprints = false;
        _builder.File.Ik.Look.Joints["spine"] = 0.4f;
        _builder.File.Ik.Look.Joints["head"] = 0.6f;
        _builder.File.Ik.Limbs["Leg.Left"] = new CharacterLimb { Root = "pelvis", End = "foot_l" };
        _builder.File.Ik.Feet.Left = "Leg.Left";
        _builder.File.Ik.Feet.Pelvis = false;
        int hidden = _builder.Draw().Vertices.Length;

        _builder.Overlay.ShowsLook = true;
        int shown = _builder.Draw().Vertices.Length;

        hidden.Should().Be(0);
        shown.Should().BeGreaterThan(0);
        CharacterLabel look = _builder.Overlay.Labels.Single(static label => label.Kind == CharacterLabelKind.Look);
        look.Text.Should().Be("Look");
        look.Note.Should().Be("80° · 45°");
        look.Point.Y.Should().BeApproximately(1.6f, 1e-5f);
        CharacterLabel foot = _builder.Overlay.Labels.Single(static label => label.Kind == CharacterLabelKind.Feet);
        foot.Text.Should().Be("Leg.Left");
        foot.Note.Should().Be("lock · align");
        foot.Point.X.Should().BeApproximately(0.1f, 1e-5f);
    }

    [Fact]
    public void TheChosenChainIsNamedByItsJointsAndKindAndEachProxyByItsName()
    {
        _builder.Overlay.ShowsJoints = false;
        _builder.Overlay.ShowsFootprints = false;
        _builder.Overlay.ShowsJiggle = true;
        _builder.File.Jiggle["Hair"] = new CharacterJiggle { Joints = ["spine", "head"], Kind = JiggleKind.HalfCone, ConeAngle = 30 };
        _builder.File.Parts["Chest"] = new CharacterPart { Kind = CharacterPartKind.Proxy, Joint = "spine", Shape = ProxyShape.Sphere, Radius = 0.2f };
        int unchosen = _builder.Draw().Vertices.Length;
        bool named = _builder.Overlay.Labels.Any(static label => label.Kind == CharacterLabelKind.Chain);

        _builder.Overlay.ChosenChain = "Hair";
        int chosen = _builder.Draw().Vertices.Length;

        named.Should().BeFalse();
        chosen.Should().BeGreaterThan(unchosen, "the chosen chain's bones are drawn over");
        CharacterLabel chain = _builder.Overlay.Labels.Single(static label => label.Kind == CharacterLabelKind.Chain);
        chain.Text.Should().Be("2 joints");
        chain.Note.Should().Be("half 30°");
        CharacterLabel proxy = _builder.Overlay.Labels.Single(static label => label.Kind == CharacterLabelKind.Proxy);
        proxy.Text.Should().Be("Chest");
        proxy.Point.Should().Be(new Vector3(0.2f, 1.3f, 0), "beside the sphere, at its radius");
    }

    [Fact]
    public void APlantedFootprintIsFilledAndOneLiftedIsOutlined()
    {
        _builder.Overlay.ShowsJoints = false;
        int lifted = _builder.Draw().Vertices.Length;

        _builder.Planted = new CharacterFeetPlanted(Left: true, Right: false);
        int planted = _builder.Draw().Vertices.Length;

        lifted.Should().Be(2 * 4 * 6, "two outlines of four lines");
        planted.Should().Be(lifted + 6, "the planted one filled with two triangles");
    }

    [Fact]
    public void EachFootTheFileNamesGetsItsLimbsEndMarkedAndAFootprintForelegsToo()
    {
        _builder.Overlay.ShowsJoints = false;
        _builder.File.Ik.Limbs["Leg.Left"] = new CharacterLimb { Root = "pelvis", End = "foot_l" };
        _builder.File.Ik.Limbs["Leg.Right"] = new CharacterLimb { Root = "pelvis", End = "foot_r" };
        _builder.File.Ik.Limbs["Fore.Left"] = new CharacterLimb { Root = "spine", End = "head" };
        _builder.File.Ik.Limbs["Fore.Right"] = new CharacterLimb { Root = "spine", End = "hand_r" };
        _builder.File.Ik.Feet = new CharacterFeet { Left = "Leg.Left", Right = "Leg.Right", FrontLeft = "Fore.Left", FrontRight = "Fore.Right" };

        int footprints = _builder.Draw().Vertices.Length;
        _builder.Overlay.ShowsFootprints = false;
        _builder.Overlay.ShowsLook = true;
        _builder.Draw();

        footprints.Should().Be(4 * 4 * 6, "four outlines of four lines");
        _builder.Overlay.Labels.Where(static label => label.Kind == CharacterLabelKind.Feet).Select(static label => label.Text)
            .Should().Equal("Leg.Left", "Leg.Right", "Fore.Left", "Fore.Right");
    }

    [Theory]
    [InlineData(JiggleKind.HalfCone)]
    [InlineData(JiggleKind.Hinge)]
    [InlineData(JiggleKind.Spring)]
    public void EachKindOfJiggleDrawsItsOwnShapeNotTheCone(JiggleKind kind)
    {
        _builder.Overlay.ShowsJoints = false;
        _builder.Overlay.ShowsFootprints = false;
        _builder.Overlay.ShowsJiggle = true;
        _builder.File.Jiggle["Head"] = new CharacterJiggle { Joints = ["spine", "head"], ConeAngle = 30 };
        OverlayVertex[] cone = _builder.Draw().Vertices.ToArray();

        _builder.File.Jiggle["Head"].Kind = kind;
        OverlayVertex[] shape = _builder.Draw().Vertices.ToArray();

        shape.Should().NotBeEmpty();
        shape.Select(static vertex => vertex.Position).Should().NotEqual(cone.Select(static vertex => vertex.Position));
    }

    [Fact]
    public void AHingeSwingsFlatAcrossItsJointsSideAxis()
    {
        _builder.Overlay.ShowsJoints = false;
        _builder.Overlay.ShowsFootprints = false;
        _builder.Overlay.ShowsJiggle = true;
        _builder.File.Jiggle["Head"] = new CharacterJiggle { Joints = ["spine", "head"], Kind = JiggleKind.Hinge, ConeAngle = 30 };

        OverlayVertex[] hinge = _builder.Draw().Vertices.ToArray();

        float spread = hinge.Max(static vertex => vertex.Position.Z) - hinge.Min(static vertex => vertex.Position.Z);
        float across = hinge.Max(static vertex => vertex.Position.X) - hinge.Min(static vertex => vertex.Position.X);
        spread.Should().BeGreaterThan(0.1f, "the head swings forward and back about the joint's side (X) axis");
        across.Should().BeLessThan(spread, "a hinge's fan is flat across its axis but for its pin and the lines' widths");
    }

    [Fact]
    public void JiggleChainsShowTheirConesProxiesTheirShapesAndBoundsTheirBox()
    {
        _builder.Overlay.ShowsJoints = false;
        _builder.Overlay.ShowsFootprints = false;
        _builder.File.Jiggle["Head"] = new CharacterJiggle { Joints = ["spine", "head"] };
        _builder.File.Parts["Chest"] = new CharacterPart { Kind = CharacterPartKind.Proxy, Joint = "spine", Shape = ProxyShape.Sphere };
        _builder.Overlay.ShowsJiggle = true;
        int jiggle = _builder.Draw().Vertices.Length;

        _builder.Overlay.ShowsJiggle = false;
        _builder.Overlay.ShowsBounds = true;
        _builder.File.Bounds.Extend = new Vector3(0.1f);
        int bounds = _builder.Draw().Vertices.Length;

        jiggle.Should().BeGreaterThan(0);
        bounds.Should().Be(12 * 6, "twelve edges");
    }

    [Fact]
    public void TheLevelAndSkinningChosenAreTheMeshPreviewAndTheFileGivesTheirChoices()
    {
        _builder.File.Lods.Add(new CharacterLod());
        _builder.File.Lods.Add(new CharacterLod());
        _builder.File.Skinning.Method = SkinMethod.Linear;

        _builder.Overlay.Choose(_builder.File);

        _builder.Overlay.Levels.Should().Equal("Auto", "0", "1", "2");
        _builder.Overlay.Preview.Should().Be(new MeshPreview(-1, SkinMethod.Linear));
        _builder.Overlay.LevelIndex = 2;
        _builder.Overlay.MethodIndex = 0;
        _builder.Overlay.Preview.Should().Be(new MeshPreview(1, SkinMethod.DualQuaternion));
    }
}
