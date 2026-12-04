using System.Numerics;

using FlickerVoid.Editor.Core.Characters;
using FlickerVoid.Engine.Animation.Characters;
using FlickerVoid.Engine.Rendering.Meshes;
using FlickerVoid.Engine.Runtime.Components;

namespace FlickerVoid.Editor.Core.Tests.Characters;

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
    public void ASocketIsLabelledAtItsOffsetFromItsJointAndAnIkTargetAtTheLimbsEnd()
    {
        _builder.File.Sockets["Hand.Right"] = new CharacterSocket { Joint = "hand_r", Offset = new Vector3(0, 0, 0.1f) };
        _builder.File.Ik.Limbs["Arm.Right"] = new CharacterLimb { Root = "spine", End = "hand_r" };

        _builder.Draw();

        CharacterLabel socket = _builder.Overlay.Labels.Single(static label => label.Kind == CharacterLabelKind.Socket);
        socket.Text.Should().Be("Hand.Right");
        socket.Point.Should().Be(new Vector3(-0.4f, 1.3f, 0.1f));
        CharacterLabel target = _builder.Overlay.Labels.Single(static label => label.Kind == CharacterLabelKind.Target);
        target.Text.Should().Be("Arm.Right");
        target.Point.Should().Be(new Vector3(-0.4f, 1.3f, 0));

        _builder.Overlay.ShowsSockets = false;
        _builder.Overlay.ShowsIkTargets = false;
        _builder.Draw();
        _builder.Overlay.Labels.Should().BeEmpty();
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
