using System.Text.Json.Nodes;

using FlickerVoid.EditorLegacy.Assets.Characters.Prototypes;
using FlickerVoid.EngineLegacy.Animation.Characters;

namespace FlickerVoid.EditorLegacy.Assets.Tests.Characters.Prototypes;

public sealed class PrototypeCharacterTests : IDisposable
{
    private readonly PrototypeCharacterTestsBuilder _builder = new();

    [Fact]
    public void MakesACharacterWithItsModelClipsAndBlendSpaceInAFolderOfItsOwn()
    {
        CharacterPrototype settings = new() { Kind = PrototypeKind.Quadruped, Size = 0.8f, Height = 0.45f };

        string path = PrototypeCharacter.Create(_builder.Content, "Characters", "Hound", settings);
        CharacterFile character = _builder.Read(path);

        path.Should().Be("Characters/Hound.fvcharacter");
        character.Prototype!.Height.Should().Be(0.45f);
        character.Skeleton.Should().Be("Engine/Animation/Quadruped.fvskeleton");
        character.Parts["Body"].Mesh.Should().Be("Characters/Hound.glb");
        _builder.Exists("Characters/Hound.glb").Should().BeTrue();
        _builder.ReadJson("Characters/Hound.glb.fvimport")["skeleton"]!.GetValue<string>().Should().Be("Engine/Animation/Quadruped.fvskeleton");
        _builder.ReadJson("Animations/Hound/Walk.fvclip")["speed"]!.GetValue<float>().Should().BeGreaterThan(0.5f);
        _builder.ReadJson("Animations/Hound/Move.fvblend")["examples"]!.AsArray().Should().HaveCount(3);
    }

    [Fact]
    public void AVolantsTakeOffAndLandingPlayOnce()
    {
        CharacterPrototype settings = new() { Kind = PrototypeKind.Volant, Size = 1.2f, WingSpan = 2.5f };

        PrototypeCharacter.Create(_builder.Content, "", "Drake", settings);

        _builder.ReadJson("Animations/Drake/TakeOff.fvclip")["loop"]!.GetValue<bool>().Should().BeFalse();
        _builder.ReadJson("Animations/Drake/Land.fvclip")["loop"]!.GetValue<bool>().Should().BeFalse();
        _builder.ReadJson("Animations/Drake/Fly.fvclip")["loop"]!.GetValue<bool>().Should().BeTrue();
    }

    [Fact]
    public void MakingItAgainFollowsChangedSettingsAndKeepsWhatElseTheFileSays()
    {
        string path = PrototypeCharacter.Create(_builder.Content, "", "Walker", new CharacterPrototype { Height = 1.7f });
        byte[] before = _builder.ReadBytes("Walker.glb");
        _builder.Edit(path, static json =>
        {
            json["prototype"]!["height"] = 2.1f;
            json["sockets"] = new JsonObject { ["Hand.Right"] = new JsonObject { ["joint"] = "hand_r" } };
        });

        PrototypeCharacter.Make(_builder.Content, path);
        CharacterFile character = _builder.Read(path);

        _builder.ReadBytes("Walker.glb").Should().NotEqual(before);
        character.Sockets["Hand.Right"].Joint.Should().Be("hand_r");
        character.Prototype!.Height.Should().Be(2.1f);
    }

    [Fact]
    public void MakingItAgainKeepsTheModelsImportSettingsAndWhatTheClipsAndBlendSpaceSayBesides()
    {
        string path = PrototypeCharacter.Create(_builder.Content, "", "Walker", new CharacterPrototype());
        _builder.Edit("Walker.glb.fvimport", static json => json["scale"] = 2);
        _builder.Edit("Animations/Walker/Walk.fvclip", static json => json["events"] = new JsonArray(new JsonObject { ["name"] = "Foot.Left", ["time"] = 0.1 }));
        _builder.Edit("Animations/Walker/Move.fvblend", static json => json["sync"] = "none");

        PrototypeCharacter.Make(_builder.Content, path);

        JsonObject import = _builder.ReadJson("Walker.glb.fvimport");
        import["scale"]!.GetValue<float>().Should().Be(2);
        import["skeleton"]!.GetValue<string>().Should().Be("Engine/Animation/Humanoid.fvskeleton");
        JsonObject walk = _builder.ReadJson("Animations/Walker/Walk.fvclip");
        walk["events"]!.AsArray().Should().HaveCount(1);
        walk["source"]!.GetValue<string>().Should().Be("Walker.glb#Walk");
        JsonObject move = _builder.ReadJson("Animations/Walker/Move.fvblend");
        move["sync"]!.GetValue<string>().Should().Be("none");
        move["examples"]!.AsArray().Should().HaveCount(3);
    }

    [Fact]
    public void LeavesOutTheTakesSkippedAndWritesClipsWhereAsked()
    {
        CharacterPrototype settings = new() { Skipped = ["Run"], Clips = "Motion/Hero" };

        PrototypeCharacter.Create(_builder.Content, "", "Hero", settings);

        _builder.Exists("Motion/Hero/Walk.fvclip").Should().BeTrue();
        _builder.Exists("Motion/Hero/Run.fvclip").Should().BeFalse();
        _builder.ReadJson("Motion/Hero/Move.fvblend")["examples"]!.AsArray().Should().HaveCount(2);
    }

    public void Dispose()
    {
        _builder.Dispose();
    }
}
