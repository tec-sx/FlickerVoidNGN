using System.Numerics;
using System.Text.Json;
using Straylight.Extensions.Senses.Awareness;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses.Tests.Rules;

/// <summary>How rules read the senses and move them.</summary>
public sealed class SensesRulesTests : IDisposable
{
    private readonly SensesExtensionTestsBuilder _builder = new SensesExtensionTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AwareHoldsFromTheStageAndByTheSense()
    {
        _builder.Build();
        Entity keeper = _builder.Keeper(Vector3.Zero);
        Entity player = _builder.Player(new Vector3(0, 0, 3));
        Holds("""{ "type": "aware" }""", keeper, player).Should().BeFalse();

        _builder.Run(4);

        Holds("""{ "type": "aware" }""", keeper, player).Should().BeTrue();
        Holds("""{ "type": "aware", "atLeast": "sure", "sense": "sight", "known": true }""", keeper, player).Should().BeTrue();
        Holds("""{ "type": "aware", "sense": "hearing" }""", keeper, player).Should().BeFalse();
        Holds("""{ "type": "aware" }""", player, keeper).Should().BeFalse();
    }

    [Fact]
    public void AQuestWithNobodyAtHandNamesTheKeeperAndTheKind()
    {
        _builder.Build();
        Entity keeper = _builder.Keeper(Vector3.Zero);
        string id = _builder.Game.Names.GetId(keeper).ToString();
        string condition = "{ \"type\": \"aware\", \"who\": \"" + id + "\", \"of\": \"Perceivable.Player\", \"atLeast\": \"sure\" }";
        Holds(condition, Entity.None, Entity.None).Should().BeFalse();

        _builder.Player(new Vector3(0, 0, 3));
        _builder.Run(4);

        Holds(condition, Entity.None, Entity.None).Should().BeTrue();
    }

    [Fact]
    public void ATheftIsUnnoticedUntilSomebodySeesTheThief()
    {
        _builder.Build();
        SensesDescription senses = SensesDescription.Default();
        senses.Circle = _builder.Tag("Circle.Inn");
        _builder.Keeper(Vector3.Zero, SensesExtensionTestsBuilder.Eyes(), in senses);
        Entity thief = _builder.Player(new Vector3(0, 0, -4));
        _builder.Run(1);
        Holds("""{ "type": "unnoticed" }""", thief, Entity.None).Should().BeTrue();

        _builder.Put(thief, new Vector3(0, 0, 3));
        _builder.Run(4);

        Holds("""{ "type": "unnoticed" }""", thief, Entity.None).Should().BeFalse();
        Holds("""{ "type": "unnoticed", "by": "Circle.Inn" }""", thief, Entity.None).Should().BeFalse();
        Holds("""{ "type": "unnoticed", "by": "Circle.Watch" }""", thief, Entity.None).Should().BeTrue();
    }

    [Fact]
    public void AMarkShownIsWitnessedAndKeptAfterItIsHidden()
    {
        _builder.WithSettings("""{ "settings": { "stillSight": 1 }, "marks": [ { "tag": "Mark.Stealing", "range": 8 } ] }""").Build();
        Entity keeper = _builder.Keeper(Vector3.Zero);
        Entity thief = _builder.Player(new Vector3(0, 0, 3));
        Entity chest = _builder.Place(new Vector3(0, 0, 4));
        _builder.Run(4);
        const string witnessed = """{ "type": "witnessed", "mark": "Mark.Stealing" }""";
        Holds(witnessed, keeper, thief).Should().BeFalse();

        Apply("""{ "type": "showMark", "mark": "Mark.Stealing", "seconds": 1 }""", thief, chest);
        _builder.Run(2);

        Holds(witnessed, keeper, thief).Should().BeTrue();
        _builder.Witnessed.Should().ContainSingle();
        _builder.Witnessed[0].About.Should().Be(chest);
        _builder.Game.EntityTags.Has(thief, _builder.Tag("Mark.Stealing")).Should().BeFalse();
    }

    [Fact]
    public void TheEffectsInformTellForgetAndDeafen()
    {
        _builder.Build();
        Entity keeper = _builder.Keeper(Vector3.Zero);
        Entity other = _builder.Keeper(new Vector3(30, 0, 0));
        Entity player = _builder.Player(new Vector3(0, 0, -30));

        Apply("""{ "type": "inform", "stage": "sure", "known": true }""", keeper, player);
        _builder.Awareness.GetStage(keeper, player).Should().Be(AwarenessType.None, "stages are told at the next pass");
        _builder.Frame();
        _builder.Awareness.GetStage(keeper, player).Should().Be(AwarenessType.Sure);

        string id = _builder.Game.Names.GetId(other).ToString();
        Apply("{ \"type\": \"tell\", \"listener\": \"" + id + "\" }", keeper, player);
        _builder.Frame();
        _builder.Awareness.GetStage(other, player).Should().Be(AwarenessType.Suspicious);
        _builder.Mind(other, player).From.Should().Be(keeper);

        Apply("""{ "type": "forget" }""", keeper, player);
        _builder.Awareness.TryGet(keeper, player, out _).Should().BeFalse();

        Apply("""{ "type": "setAcuity", "sight": 0, "hearing": 0 }""", keeper, player);
        Apply("""{ "type": "noise", "kind": "Noise.Shout", "loudness": 4 }""", player, keeper);
        _builder.Run(0.1f);
        _builder.Awareness.TryGet(keeper, player, out _).Should().BeFalse();
        _builder.Warnings().Should().BeEmpty();
    }

    [Fact]
    public void LitTellsLightFromDark()
    {
        _builder.WithLight(0.2f).Build();
        Entity player = _builder.Player(Vector3.Zero);
        _builder.Run(0.1f);

        Holds("""{ "type": "lit", "atLeast": 0.5 }""", player, Entity.None).Should().BeFalse();
        Straylight.Engine.Graphics.Scene.PointLight light = Straylight.Engine.Graphics.Scene.PointLight.Default();
        light.Intensity = 5;
        Entity lamp = _builder.Place(new Vector3(0, 3, 0));
        _builder.Game.Lighting.Lights.AddPoint(lamp, in light);
        _builder.Run(0.1f);

        Holds("""{ "type": "lit", "atLeast": 0.5 }""", player, Entity.None).Should().BeTrue();
    }

    private bool Holds(string condition, Entity instigator, Entity target)
    {
        using JsonDocument document = JsonDocument.Parse(condition);
        RuleContext context = Context(instigator, target);
        return _builder.Game.Rules.ReadCondition(document.RootElement).Evaluate(in context);
    }

    private void Apply(string effect, Entity instigator, Entity target)
    {
        using JsonDocument document = JsonDocument.Parse(effect);
        RuleContext context = Context(instigator, target);
        _builder.Game.Rules.ReadEffect(document.RootElement).Apply(in context);
    }

    private RuleContext Context(Entity instigator, Entity target)
    {
        return new RuleContext(instigator, target, _builder.Game.Facts, _builder.Game.EntityTags, _builder.Game.Entities);
    }
}
