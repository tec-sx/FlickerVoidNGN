using System.Text.Json.Nodes;

using FlickerVoid.Editor.Assets.Characters.Prototypes;
using FlickerVoid.Engine.Animation.Characters;

namespace FlickerVoid.Editor.Assets.Tests.Characters.Prototypes;

public sealed class PrototypeCharacterTests : IDisposable
{
    private readonly PrototypeCharacterTestsBuilder _builder = new();

    [Fact]
    public void MakesACharacterWithItsModelClipsAndBlendSpaceInAFolderOfItsOwn()
    {
        CharacterPrototype settings = new() { Kind = PrototypeKind.Quadruped, Size = 0.5f, Height = 0.45f };

        string path = PrototypeCharacter.Create(_builder.Content, "Characters", "Hound", settings);
        CharacterFile character = _builder.Read(path);

        path.Should().Be("Characters/Hound/Hound.fvcharacter");
        character.Prototype!.Height.Should().Be(0.45f);
        character.Skeleton.Should().Be("Engine/Animation/Quadruped.fvskeleton");
        character.Parts["Body"].Mesh.Should().Be("Characters/Hound/Hound.glb");
        _builder.Exists("Characters/Hound/Hound.glb").Should().BeTrue();
        _builder.ReadJson("Characters/Hound/Hound.glb.fvimport")["skeleton"]!.GetValue<string>().Should().Be("Engine/Animation/Quadruped.fvskeleton");
        _builder.ReadJson("Characters/Hound/Clips/Walk.fvclip")["speed"]!.GetValue<float>().Should().BeGreaterThan(0.5f);
        _builder.ReadJson("Characters/Hound/Move.fvblend")["examples"]!.AsArray().Should().HaveCount(3);
    }

    [Fact]
    public void AVolantsTakeOffAndLandingPlayOnce()
    {
        CharacterPrototype settings = new() { Kind = PrototypeKind.Volant, Size = 0.4f, WingSpan = 2.5f };

        PrototypeCharacter.Create(_builder.Content, "", "Drake", settings);

        _builder.ReadJson("Drake/Clips/TakeOff.fvclip")["loop"]!.GetValue<bool>().Should().BeFalse();
        _builder.ReadJson("Drake/Clips/Land.fvclip")["loop"]!.GetValue<bool>().Should().BeFalse();
        _builder.ReadJson("Drake/Clips/Fly.fvclip")["loop"]!.GetValue<bool>().Should().BeTrue();
    }

    [Fact]
    public void MakingItAgainFollowsChangedSettingsAndKeepsWhatElseTheFileSays()
    {
        string path = PrototypeCharacter.Create(_builder.Content, "", "Walker", new CharacterPrototype { Height = 1.7f });
        byte[] before = _builder.ReadBytes("Walker/Walker.glb");
        _builder.Edit(path, static json =>
        {
            json["prototype"]!["height"] = 2.1f;
            json["sockets"] = new JsonObject { ["Hand.Right"] = new JsonObject { ["joint"] = "hand_r" } };
        });

        PrototypeCharacter.Make(_builder.Content, path);
        CharacterFile character = _builder.Read(path);

        _builder.ReadBytes("Walker/Walker.glb").Should().NotEqual(before);
        character.Sockets["Hand.Right"].Joint.Should().Be("hand_r");
        character.Prototype!.Height.Should().Be(2.1f);
    }

    public void Dispose()
    {
        _builder.Dispose();
    }
}
