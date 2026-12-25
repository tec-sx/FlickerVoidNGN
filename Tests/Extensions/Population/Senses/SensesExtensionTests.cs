using System.Numerics;
using System.Text.Json;
using Straylight.Extensions.Senses.Awareness;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses.Tests;

/// <summary>The extension as a game has it: its settings file, its scene rows, its saves, and holding the senses.</summary>
public sealed class SensesExtensionTests : IDisposable
{
    private const string Scene = """
        { "entities": [
            { "id": "00000000000000a1", "name": "Keeper", "transform": { "position": [0, 0, 0] }, "perceiver": { "sightRange": 10, "sightAngle": 180, "eyeHeight": 1.6, "interval": 0.02 }, "senses": { "focusAngle": 180, "circle": "Circle.Inn" } },
            { "id": "00000000000000a2", "name": "Player", "transform": { "position": [0, 0, 3] }, "perceivable": { "height": 1.6, "kind": "Perceivable.Player" }, "footsteps": { } }
        ] }
        """;

    private readonly SensesExtensionTestsBuilder _builder = new SensesExtensionTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ASaveKeepsWhatEachHasInMindAndTellsNobodyAgain()
    {
        _builder.WithScene(Scene).Build();
        _builder.Run(4);
        Entity keeper = Find(0xa1);
        Entity player = Find(0xa2);
        _builder.Awareness.SetAcuity(keeper, 1, 0.5f);
        _builder.Mind(keeper, player).Stage.Should().Be(AwarenessType.Sure);
        _builder.Game.Saves.Write("One", Straylight.Framework.Saves.SaveKindType.Manual);
        _builder.Frame();

        _builder.Awareness.ForgetAll(keeper);
        _builder.Awareness.SetAcuity(keeper, 1, 1);
        _builder.Frame();
        _builder.Told.Clear();
        string problem;
        _builder.Game.Saves.Load("One", out problem).Should().BeTrue(problem);
        _builder.Frame();
        _builder.Frame();

        keeper = Find(0xa1);
        AwarenessRecord record = _builder.Mind(keeper, Find(0xa2));
        record.Stage.Should().Be(AwarenessType.Sure);
        record.IsKnown.Should().BeTrue();
        _builder.Awareness.GetHearingAcuity(keeper).Should().Be(0.5f);
        _builder.Count(AwarenessEventType.Rose, AwarenessType.Sure).Should().Be(0);
    }

    [Fact]
    public void HeldSensesNoticeNothingAndForgetNothing()
    {
        _builder.WithScene(Scene).Build();
        Tag dialogue = _builder.Tag("Hold.Dialogue");
        _builder.Senses.Hold(dialogue, true);
        _builder.Run(4);
        _builder.Awareness.GetRecords(Find(0xa1)).Length.Should().Be(0);

        _builder.Senses.Hold(dialogue, false);
        _builder.Run(4);
        float level = _builder.Mind(Find(0xa1), Find(0xa2)).Level;
        _builder.Senses.Hold(dialogue, true);
        _builder.Put(Find(0xa2), new Vector3(0, 0, -30));
        _builder.Run(10);
        _builder.Mind(Find(0xa1), Find(0xa2)).Level.Should().Be(level);
    }

    [Fact]
    public void WrongSettingsAreToldAndTheRestIsRead()
    {
        _builder.WithSettings("""{ "settings": { "stillSight": 1, "faint": 0.5, "clear": 0.2, "walkSpeed": "fast" }, "noises": [ { "kind": "Noise.Nowhere", "weight": 1 }, { "kind": "Noise.Shout", "weight": 0.9 } ] }""").Build();
        _builder.Frame();

        _builder.Senses.Settings.StillSight.Should().Be(1);
        _builder.Senses.Settings.Clear.Should().BeGreaterThan(_builder.Senses.Settings.Faint);
        SensesSettings.Find(_builder.Senses.Settings.Noises, _builder.Game.Tags, _builder.Tag("Noise.Shout"), 0).Should().Be(0.9f);
        _builder.Warnings().Count.Should().BeGreaterThanOrEqualTo(3);
    }

    [Fact]
    public void MoreWearThanASubjectHasRoomForIsToldAndLeftOut()
    {
        TagRegistry tags = new TagRegistry();
        List<string> rows = new List<string>();
        for (int i = 0; i < 65; i++)
        {
            tags.Declare("Worn.Hat" + i);
            rows.Add("{ \"tag\": \"Worn.Hat" + i + "\", \"sight\": 0.5 }");
        }

        using JsonDocument document = JsonDocument.Parse("{ \"wear\": [" + string.Join(", ", rows) + "] }");
        SensesSettings settings = new SensesSettings();
        List<string> problems = new List<string>();
        SensesFile.Read(document.RootElement, "Game.slsenses", tags, settings, problems);

        settings.Wear.Count.Should().Be(64);
        problems.Should().ContainSingle().Which.Should().Contain("wear 64");
    }

    [Fact]
    public void PeopleOfACircleTellEachOtherAndOthersDoNot()
    {
        _builder.Build();
        SensesDescription inn = SensesDescription.Default();
        inn.FocusAngle = MathF.Tau;
        inn.Circle = _builder.Tag("Circle.Inn");
        SensesDescription watch = inn;
        watch.Circle = _builder.Tag("Circle.Watch");
        Entity keeper = _builder.Keeper(Vector3.Zero, SensesExtensionTestsBuilder.Eyes(), in inn);
        Entity maid = _builder.Keeper(new Vector3(2, 0, -1), SensesExtensionTestsBuilder.Eyes(), in inn);
        Entity guard = _builder.Keeper(new Vector3(-2, 0, -1), SensesExtensionTestsBuilder.Eyes(), in watch);
        _builder.Game.Transforms.SetWorld(maid, new Vector3(2, 0, -1), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI));
        _builder.Game.Transforms.SetWorld(guard, new Vector3(-2, 0, -1), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI));
        Entity player = _builder.Player(new Vector3(0, 0, 4));
        _builder.Run(8);

        _builder.Awareness.GetStage(maid, player).Should().Be(AwarenessType.Suspicious);
        _builder.Mind(maid, player).Sense.Should().Be(SenseType.Told);
        _builder.Mind(maid, player).From.Should().Be(keeper);
        _builder.Awareness.TryGet(guard, player, out _).Should().BeFalse();
    }

    private Entity Find(ulong id)
    {
        return _builder.Game.Names.Find(new EntityId(id));
    }
}
