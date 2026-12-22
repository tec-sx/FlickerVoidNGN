using System.Text.Json.Nodes;

using Straylight.Editor.Assets.Characters.Prototypes;

namespace Straylight.Editor.Assets.Tests.Characters.Prototypes;

public sealed class PrototypeCharacterTests : IDisposable
{
    private readonly PrototypeCharacterTestsBuilder _builder = new();

    [Fact]
    public void MakesACharacterWithItsModelClipsAndBlendSpaceInAFolderOfItsOwn()
    {
        CharacterPrototype settings = new() { Kind = PrototypeKind.Quadruped, Size = 0.8f, Height = 0.45f };

        string path = PrototypeCharacter.Create(_builder.Content, "Characters", "Hound", settings);
        JsonObject character = _builder.ReadJson(path);

        path.Should().Be("Characters/Hound.slcharacter");
        _builder.ReadSettings(path).Height.Should().Be(0.45f);
        character["extends"]!.GetValue<string>().Should().Be("Kits/Creatures/Quadruped/Dog.slcharacter");
        character["skeleton"]!.GetValue<string>().Should().Be("Kits/Creatures/Quadruped/Quadruped.slskeleton");
        character["parts"]!["Body"]!["mesh"]!.GetValue<string>().Should().Be("Characters/Hound.glb");
        _builder.Exists("Characters/Hound.glb").Should().BeTrue();
        _builder.ReadJson("Characters/Hound.glb.slimport")["skeleton"]!.GetValue<string>().Should().Be("Kits/Creatures/Quadruped/Quadruped.slskeleton");
        _builder.ReadJson("Animations/Hound/Walk.slclip")["speed"]!.GetValue<float>().Should().BeGreaterThan(0.5f);
        _builder.ReadJson("Animations/Hound/Move.slblend")["examples"]!.AsArray().Should().HaveCount(3);
    }

    [Fact]
    public void AVolantsTakeOffAndLandingPlayOnce()
    {
        CharacterPrototype settings = new() { Kind = PrototypeKind.Volant, Size = 1.2f, WingSpan = 2.5f };

        PrototypeCharacter.Create(_builder.Content, "", "Drake", settings);

        _builder.ReadJson("Animations/Drake/TakeOff.slclip")["loop"]!.GetValue<bool>().Should().BeFalse();
        _builder.ReadJson("Animations/Drake/Land.slclip")["loop"]!.GetValue<bool>().Should().BeFalse();
        _builder.ReadJson("Animations/Drake/Fly.slclip")["loop"]!.GetValue<bool>().Should().BeTrue();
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
        JsonObject character = _builder.ReadJson(path);

        _builder.ReadBytes("Walker.glb").Should().NotEqual(before);
        character["sockets"]!["Hand.Right"]!["joint"]!.GetValue<string>().Should().Be("hand_r");
        _builder.ReadSettings(path).Height.Should().Be(2.1f);
    }

    [Fact]
    public void MakingItAgainKeepsTheModelsImportSettingsAndWhatTheClipsAndBlendSpaceSayBesides()
    {
        string path = PrototypeCharacter.Create(_builder.Content, "", "Walker", new CharacterPrototype());
        _builder.Edit("Walker.glb.slimport", static json => json["scale"] = 2);
        _builder.Edit("Animations/Walker/Walk.slclip", static json => json["events"] = new JsonArray(new JsonObject { ["name"] = "Foot.Left", ["time"] = 0.1 }));
        _builder.Edit("Animations/Walker/Move.slblend", static json => json["sync"] = "none");

        PrototypeCharacter.Make(_builder.Content, path);

        JsonObject import = _builder.ReadJson("Walker.glb.slimport");
        import["scale"]!.GetValue<float>().Should().Be(2);
        import["skeleton"]!.GetValue<string>().Should().Be("Kits/Creatures/Biped/Humanoid.slskeleton");
        JsonObject walk = _builder.ReadJson("Animations/Walker/Walk.slclip");
        walk["events"]!.AsArray().Should().HaveCount(1);
        walk["source"]!.GetValue<string>().Should().Be("Walker.glb#Walk");
        JsonObject move = _builder.ReadJson("Animations/Walker/Move.slblend");
        move["sync"]!.GetValue<string>().Should().Be("none");
        move["examples"]!.AsArray().Should().HaveCount(3);
    }

    [Fact]
    public void LeavesOutTheTakesSkippedAndWritesClipsWhereAsked()
    {
        CharacterPrototype settings = new() { Skipped = ["Run"], Clips = "Motion/Hero" };

        PrototypeCharacter.Create(_builder.Content, "", "Hero", settings);

        _builder.Exists("Motion/Hero/Walk.slclip").Should().BeTrue();
        _builder.Exists("Motion/Hero/Run.slclip").Should().BeFalse();
        _builder.ReadJson("Motion/Hero/Move.slblend")["examples"]!.AsArray().Should().HaveCount(2);
    }

    public void Dispose()
    {
        _builder.Dispose();
    }
}
