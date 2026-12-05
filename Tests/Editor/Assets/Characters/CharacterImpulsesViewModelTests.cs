using System.Numerics;
using System.Text.Json.Nodes;

using FlickerVoid.Editor.Assets.Characters;

namespace FlickerVoid.Editor.Assets.Tests.Characters;

public sealed class CharacterImpulsesViewModelTests : IDisposable
{
    private const string Hero = "Characters/Hero.fvcharacter";

    private readonly CharacterDocumentTestsBuilder _builder = new();

    [Fact]
    public void AnImpulseIsAddedNamedAndGivenJointsWithWeightsAndDelays()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().OpenTool(Hero);
        CharacterImpulsesViewModel impulses = tool.Impulses;

        impulses.AddImpulseCommand.Execute(null);
        impulses.Selected!.Name.Should().Be("Impulse");
        impulses.Rename("Hit.Front");
        impulses.AddJoint("spine_03");
        impulses.AddJoint("head");
        impulses.Joints[1].Weight = 0.25f;
        impulses.Joints[1].DelayMs = 80;

        CharacterToolViewModel reopened = _builder.OpenTool(Hero);
        CharacterImpulseRow hit = reopened.Impulses.Rows.Single();
        hit.Name.Should().Be("Hit.Front");
        hit.Detail.Should().Be("2 joints");
        reopened.Impulses.Selected = hit;
        reopened.Impulses.Joints.Select(static joint => joint.Joint).Should().Equal("spine_03", "head");
        reopened.Impulses.Joints[1].Weight.Should().Be(0.25f);
        reopened.Impulses.Joints[1].DelayMs.Should().Be(80);
        reopened.Document.File.Impulses["Hit.Front"].Joints[1].Delay.Should().BeApproximately(0.08f, 1e-5f);
    }

    [Fact]
    public void BoundsIncludeJointsAndExtendPastThem()
    {
        CharacterToolViewModel tool = _builder.WithHumanoidAndHero().OpenTool(Hero);

        tool.Bounds.AddJoint("head");
        tool.Bounds.AddJoint("hand_l");
        tool.Bounds.RemoveJointCommand.Execute("head");
        tool.Bounds.ExtendY = 0.2f;

        CharacterToolViewModel reopened = _builder.OpenTool(Hero);
        reopened.Bounds.Include.Should().Equal("hand_l");
        reopened.Document.File.Bounds.Extend.Should().Be(new Vector3(0, 0.2f, 0));
    }

    [Fact]
    public void AnInheritedImpulseKeepsItsName()
    {
        _builder.WithHumanoidAndHero().Edit("Characters/Humanoid.fvcharacter", static own => own["impulses"] = new JsonObject { ["Hit"] = new JsonObject { ["joints"] = new JsonArray() } });
        CharacterToolViewModel tool = _builder.OpenTool("Characters/Hero.fvcharacter");
        CharacterImpulsesViewModel impulses = tool.Impulses;

        impulses.Selected = impulses.Rows[0];
        impulses.Rename("Knock");

        impulses.Rows.Select(static row => row.Name).Should().Equal("Hit");
    }

    public void Dispose() => _builder.Dispose();
}
