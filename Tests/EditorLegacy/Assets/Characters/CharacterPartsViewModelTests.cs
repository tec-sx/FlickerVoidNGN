using System.Numerics;
using System.Text.Json.Nodes;

using FlickerVoid.EditorLegacy.Assets.Characters;
using FlickerVoid.EngineLegacy.Animation.Characters;

namespace FlickerVoid.EditorLegacy.Assets.Tests.Characters;

public sealed class CharacterPartsViewModelTests : IDisposable
{
    private const string Hero = "Characters/Hero.fvcharacter";

    private readonly CharacterDocumentTestsBuilder _builder = new();

    [Fact]
    public void PartsListTheInheritedAndOwnPartsThenTheSockets()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().OpenTool(Hero);

        tool.Parts.AddSocketCommand.Execute(null);

        tool.Parts.Rows.Select(static row => row.Name).Should().Equal("Body", "Coat", "Socket");
        tool.Parts.Rows.Select(static row => row.Detail).Should().Equal("Skin", "Skin", "socket");
    }

    [Fact]
    public void AJointPartIsHungOnAJointWithAnOffsetAndATurnWritingOnlyItsOwnValues()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().OpenTool(Hero);
        CharacterPartsViewModel parts = tool.Parts;

        parts.AddPartCommand.Execute(null);
        parts.Rename("Lantern");
        parts.ChooseKindCommand.Execute(CharacterPartKind.Joint);
        parts.Mesh = "Props/Lantern.glb";
        parts.Joint = "hand_l";
        parts.OffsetY = -0.08f;
        parts.RotationY = 90;

        CharacterToolViewModel reopened = _builder.OpenTool(Hero);
        CharacterPart lantern = reopened.Document.File.Parts["Lantern"];
        lantern.Kind.Should().Be(CharacterPartKind.Joint);
        lantern.Mesh.Should().Be("Props/Lantern.glb");
        lantern.Joint.Should().Be("hand_l");
        lantern.Offset.Should().Be(new Vector3(0, -0.08f, 0));
        Vector3 turned = Vector3.Transform(Vector3.UnitZ, lantern.Rotation);
        turned.X.Should().BeApproximately(1, 1e-5f);
        reopened.Parts.Selected = reopened.Parts.Rows.Single(static row => row.Name == "Lantern");
        reopened.Parts.RotationY.Should().BeApproximately(90, 1e-3f);
        reopened.Parts.IsJoint.Should().BeTrue();
        JsonObject own = _builder.ReadHeld(Hero);
        own["parts"]!.AsObject().Select(static part => part.Key).Should().Equal("Coat", "Lantern");
    }

    [Fact]
    public void AProxyIsACapsuleOrASphereWithARadiusAndALength()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().OpenTool(Hero);
        CharacterPartsViewModel parts = tool.Parts;

        parts.AddPartCommand.Execute(null);
        parts.ChooseKindCommand.Execute(CharacterPartKind.Proxy);
        parts.Joint = "spine_03";
        parts.Radius = 0.16f;
        parts.Length = 0.42f;
        parts.ChooseShapeCommand.Execute(ProxyShape.Sphere);

        CharacterPart proxy = _builder.OpenTool(Hero).Document.File.Parts["Part"];
        proxy.Kind.Should().Be(CharacterPartKind.Proxy);
        proxy.Shape.Should().Be(ProxyShape.Sphere);
        proxy.Radius.Should().Be(0.16f);
        proxy.Length.Should().Be(0.42f);
    }

    [Fact]
    public void ASocketIsNamedOnAJointAndRemoved()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().OpenTool(Hero);
        CharacterPartsViewModel parts = tool.Parts;

        parts.AddSocketCommand.Execute(null);
        parts.IsSocket.Should().BeTrue();
        parts.Rename("Hand.Right");
        parts.Joint = "hand_r";
        parts.OffsetX = 0.02f;
        _builder.OpenTool(Hero).Document.File.Sockets["Hand.Right"].Joint.Should().Be("hand_r");

        parts.RemoveCommand.Execute(null);

        _builder.OpenTool(Hero).Document.File.Sockets.Should().BeEmpty();
        parts.Selected.Should().BeNull();
    }

    [Fact]
    public void ChoosingAPartShowsItInPlaceOfTheCategoryUntilACategoryIsChosen()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().OpenTool(Hero);

        tool.Parts.Selected = tool.Parts.Rows[1];

        tool.ShowsPart.Should().BeTrue();
        tool.IsFiles.Should().BeFalse();
        tool.Category.Should().BeNull();

        tool.Category = CharacterCategory.Skinning;

        tool.ShowsPart.Should().BeFalse();
        tool.Parts.Selected.Should().BeNull();
        tool.IsSkinning.Should().BeTrue();
    }

    [Fact]
    public void AnInheritedPartKeepsItsNameAndAnOwnPartTakesItsLevelsMeshesAlong()
    {
        _builder.WithHumanoidAndHero().Edit(Hero, static own =>
        {
            own["parts"]!["Body"] = new JsonObject { ["hides"] = new JsonArray("Feet") };
            own["lods"] = new JsonArray(new JsonObject { ["meshes"] = new JsonObject { ["Coat"] = new JsonObject { ["keep"] = 0.5 } } });
        });
        CharacterToolViewModel tool = _builder.OpenTool(Hero);
        CharacterPartsViewModel parts = tool.Parts;

        parts.Selected = parts.Rows[0];
        parts.Rename("Torso");
        parts.Selected = parts.Rows.Single(static row => row.Name == "Coat");
        parts.Rename("Cloak");
        JsonObject renamed = _builder.ReadHeld(Hero);
        parts.RemoveCommand.Execute(null);

        renamed["parts"]!.AsObject().Select(static part => part.Key).Should().Equal("Body", "Cloak");
        renamed["lods"]![0]!["meshes"]!.AsObject().Select(static mesh => mesh.Key).Should().Equal("Cloak");
        _builder.ReadHeld(Hero)["lods"]![0]!["meshes"]!.AsObject().Should().BeEmpty();
        parts.Rows.Select(static row => row.Name).Should().Equal("Body");
    }

    public void Dispose() => _builder.Dispose();
}
