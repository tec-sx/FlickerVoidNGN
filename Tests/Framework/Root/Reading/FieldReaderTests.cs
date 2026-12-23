using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;
using Straylight.Framework.Tests.Sweeps;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Tests.Reading;

public sealed class FieldReaderTests : IDisposable
{
    private readonly FieldReaderTestsBuilder _builder = new FieldReaderTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ReadsWhatIsWrittenAndTheDefaultForWhatIsLeftOutWithoutAWord()
    {
        FieldReader fields = _builder.Read("""{ "range": 4.5, "loops": true, "name": "Door", "place": [1, 2, 3], "count": 7 }""");

        fields.Number("range"u8, 1).Should().Be(4.5f);
        fields.Switch("loops"u8, false).Should().BeTrue();
        fields.Text("name"u8, "").Should().Be("Door");
        fields.Vector("place"u8, Vector3.Zero).Should().Be(new Vector3(1, 2, 3));
        fields.Int("count"u8, 0).Should().Be(7);
        fields.Number("missing"u8, 2).Should().Be(2);
        fields.Text("missing"u8).Should().BeNull();
        _builder.Problems.Should().BeEmpty();
    }

    [Theory]
    [InlineData("""{ "range": "x" }""", "range is a text, not a number, so 10 is used.")]
    [InlineData("""{ "range": [1] }""", "range is a list, not a number, so 10 is used.")]
    [InlineData("""{ "range": true }""", "range is true or false, not a number, so 10 is used.")]
    [InlineData("""{ "range": 1e60 }""", "range 1E+60 is beyond what it holds, so 10 is used.")]
    public void TellsAWrongValueWithTheFileAndTheFieldAndUsesTheDefault(string json, string told)
    {
        FieldReader fields = _builder.Read(json);

        float range = fields.Number("range"u8, 10);

        range.Should().Be(10);
        _builder.Problems.Should().Equal("Moods/Dusk.slmood: " + told);
    }

    [Fact]
    public void HoldsANumberInsideItsRangeAndSaysSo()
    {
        FieldReader fields = _builder.Read("""{ "exposure": -1, "density": 5 }""");

        float exposure = fields.Number("exposure"u8, 1, 0, 16);
        float density = fields.Number("density"u8, 1, 0, 1);

        exposure.Should().Be(0);
        density.Should().Be(1);
        _builder.Problems.Should().Equal(
            "Moods/Dusk.slmood: exposure -1 is outside what it takes (from 0 to 16), so 0 is used.",
            "Moods/Dusk.slmood: density 5 is outside what it takes (from 0 to 1), so 1 is used.");
    }

    [Fact]
    public void TellsOtherWrongKindsOfValue()
    {
        FieldReader fields = _builder.Read("""{ "loops": 5, "name": 3, "place": [1, "a", 3], "count": 2.5, "target": "nope" }""");

        fields.Switch("loops"u8, false).Should().BeFalse();
        fields.Text("name"u8, "Door").Should().Be("Door");
        fields.Vector("place"u8, Vector3.One).Should().Be(Vector3.One);
        fields.Int("count"u8, 1).Should().Be(1);
        fields.Id("target"u8).Should().Be(EntityId.None);

        _builder.Problems.Should().Equal(
            "Moods/Dusk.slmood: loops is a number, not true or false, so false is used.",
            "Moods/Dusk.slmood: name is a number, not a text, so it is left out.",
            "Moods/Dusk.slmood: place is a list, not a list of 3 finite numbers, so its default is used.",
            "Moods/Dusk.slmood: count is a number, not a whole number, so 1 is used.",
            "Moods/Dusk.slmood: target 'nope' is not an entity's id, so it names none.");
    }

    [Fact]
    public void ReadsAnObjectInsideAFieldAsPartOfIt()
    {
        FieldReader fields = _builder.Read("""{ "fog": { "density": "thick" } }""");

        FieldReader fog = fields.Inside("fog"u8);
        float density = fog.Number("density"u8, 0.1f);

        density.Should().Be(0.1f);
        _builder.Problems.Should().Equal("Moods/Dusk.slmood's fog: density is a text, not a number, so 0.1 is used.");
    }

    [Fact]
    public void ASilentReaderTellsNothing()
    {
        FieldReader fields = _builder.ReadSilently("""{ "range": "x", "id": "nope" }""");

        fields.Number("range"u8, 3).Should().Be(3);
        fields.Id("id"u8).Should().Be(EntityId.None);
        _builder.Problems.Should().BeEmpty();
    }

    [Fact]
    public void ASweepOfWrongValuesThrowsNothingAndTellsEveryValueOfTheWrongKind()
    {
        const string sample = """{ "range": 4.5, "loops": true, "name": "Door", "place": [1, 2, 3], "count": 7, "shake": { "position": 0.5 } }""";

        SweepResult result = Sweep.Run(sample, ReadEverything, TimeSpan.FromSeconds(5));

        result.Cases.Should().Be(7 * 20);
        result.Thrown.Should().BeEmpty(result.ToString());
        result.Hung.Should().BeEmpty(result.ToString());
        result.SilentWrongKinds.Should().BeEmpty(result.ToString());
    }

    private static bool ReadEverything(SweepCase item)
    {
        using FieldReaderTestsBuilder builder = new FieldReaderTestsBuilder();
        FieldReader fields = builder.Read(item.Json);
        fields.Number("range"u8, 1, 0, 100);
        fields.Switch("loops"u8, false);
        fields.Text("name"u8, "");
        fields.Vector("place"u8, Vector3.Zero);
        fields.Int("count"u8, 0, 0, 16);
        FieldReader shake = fields.Inside("shake"u8);
        shake.Number("position"u8, 0);
        fields.TellUnread();
        return builder.Problems.Count > 0;
    }

    [Theory]
    [InlineData("""{ "outline": [[0, 1], [2, 3], [4, 5]] }""", "")]
    [InlineData("""{ "outline": [[0, 1], [2, 3]] }""", "Moods/Dusk.slmood has 2 points and not 3 to 4, so it is left out.")]
    [InlineData("""{ "outline": [[0, 1], [2, 3], [4, 5], [6, 7], [8, 9]] }""", "Moods/Dusk.slmood has 5 points and not 3 to 4, so it is left out.")]
    [InlineData("""{ "outline": [[0, 1], [2, 3, 9], [4, 5]] }""", "Moods/Dusk.slmood has a point 1 that is not 2 numbers, so it is left out.")]
    [InlineData("""{ "outline": 3 }""", "Moods/Dusk.slmood: outline is a number, not a list, so it is left out.")]
    public void ReadsListsOfNumbersWholeOrNotAtAll(string json, string problem)
    {
        FieldReader fields = _builder.Read(json);

        float[]? numbers = fields.Lists("outline"u8, 2, 3, 4);

        if (problem.Length == 0)
        {
            numbers.Should().Equal(0, 1, 2, 3, 4, 5);
            _builder.Problems.Should().BeEmpty();
            return;
        }

        numbers.Should().BeNull();
        _builder.Problems.Should().Contain(problem);
    }

    [Fact]
    public void AWordIsItsPlaceAmongThoseKnownAndAnotherIsTold()
    {
        FieldReader fields = _builder.Read("""{ "look": "ALONG", "drive": "engine" }""");
        string[] looks = new string[] { "target", "along" };

        fields.Word("look"u8, looks, 0).Should().Be(1);
        fields.Word("missing"u8, looks, 1).Should().Be(1);
        fields.Word("drive"u8, looks, 0).Should().Be(0);

        _builder.Problems.Should().Equal("Moods/Dusk.slmood: drive 'engine' is none of target, along, so target is used.");
    }

    [Fact]
    public void ARuleThrowsAtItsFirstWrongValueNamingItselfAndTheField()
    {
        Action read = () => _builder.ReadRule("""{ "seconds": "long" }""", "shakeCamera").Number("seconds"u8, 1);
        Action inside = () => _builder.ReadRule("""{ "transition": { "seconds": -1 } }""", "switchCamera").Inside("transition"u8).Number("seconds"u8, 1, 0, 60);

        read.Should().Throw<JsonException>().WithMessage("shakeCamera's seconds is a text, not a number*");
        inside.Should().Throw<JsonException>().WithMessage("switchCamera's transition's seconds -1 is outside*");
    }

    [Fact]
    public void TellsEachFieldNothingAskedForWithTheWayToIt()
    {
        FieldReader fields = _builder.Read("""
            { "range": 1, "rage": 2, "$note": "for people", "drawnAt": 3, "nothing": null, "loops": null,
              "shape": { "box": 1, "ball": 2 }, "parts": [ { "name": "Door" }, { "name": "Wall", "nme": 1 } ], "free": { "Any": { "thing": 1 } } }
            """);
        fields.Number("range"u8, 0);
        fields.Switch("loops"u8, false);
        fields.Skip("drawnAt"u8);
        fields.Inside("shape"u8).Number("box"u8, 0);
        JsonElement value;
        fields.TryGet("free"u8, out value);
        fields.TryGetList("parts"u8, out value);
        foreach (JsonElement part in value.EnumerateArray())
        {
            fields.Over(part, "part").Text("name"u8);
        }

        fields.TellUnread();

        _builder.Problems.Should().Equal(
            "Moods/Dusk.slmood has a field 'rage' that nothing reads.",
            "Moods/Dusk.slmood has a field 'nothing' that nothing reads.",
            "Moods/Dusk.slmood has a field 'shape.ball' that nothing reads.",
            "Moods/Dusk.slmood has a field 'parts[1].nme' that nothing reads.");
    }

    [Fact]
    public void AnObjectAskedOnlyForWhatItDoesNotHaveIsToldToo()
    {
        FieldReader fields = _builder.Read("""{ "rnge": 1 }""");
        fields.Number("range"u8, 0);

        fields.TellUnread();

        _builder.Problems.Should().ContainSingle().Which.Should().Contain("'rnge'");
    }

    [Fact]
    public void TellsNoUnreadFieldWhereSomethingElseIsWrongAsTheRestMayNotHaveBeenRead()
    {
        FieldReader fields = _builder.Read("""{ "range": "far", "rage": 2 }""");
        fields.Number("range"u8, 0);

        fields.TellUnread();

        _builder.Problems.Should().ContainSingle().Which.Should().Contain("range is a text");
    }

    [Fact]
    public void ARuleWithAFieldNothingReadsThrows()
    {
        Action tell = () => _builder.ReadRule("""{ "secnds": 1 }""", "shakeCamera").TellUnread();
        Action read = () =>
        {
            FieldReader fields = _builder.ReadRule("""{ "seconds": 1, "secnds": 1 }""", "shakeCamera");
            fields.Number("seconds"u8, 1);
            fields.TellUnread();
        };

        tell.Should().NotThrow("nobody read it by name");
        read.Should().Throw<JsonException>().WithMessage("shakeCamera has a field 'secnds' that nothing reads.");
    }

    [Fact]
    public void AKeyedTextTellsItsWrongFields()
    {
        FieldReader fields = _builder.Read("""{ "label": { "key": "Map.Inn", "text": 5 }, "needs": "a key" }""");

        LocalizedText label = fields.Localized("label"u8);
        LocalizedText needs = fields.Localized("needs"u8);

        label.Key.Should().Be("Map.Inn");
        label.Text.Should().BeEmpty();
        needs.IsEmpty.Should().BeTrue();
        _builder.Problems.Should().HaveCount(2);
    }

    [Fact]
    public void RulesThatCannotBeReadAreToldKeptAsWrittenAndDoNothing()
    {
        FieldReader fields = _builder.Read("""{ "when": [ { "type": "isRaining" } ], "do": [ { "type": "addFact" } ] }""");
        RuleTypes rules = new RuleTypes(new TagRegistry());

        string? when;
        string? done;
        ConditionSet conditions = fields.Conditions("when"u8, rules, out when);
        EffectList effects = fields.Effects("do"u8, rules, out done);

        conditions.Conditions.Should().BeEmpty();
        effects.Effects.Should().BeEmpty();
        when.Should().Contain("isRaining");
        done.Should().Contain("addFact");
        _builder.Problems.Should().HaveCount(2);
        _builder.Problems[0].Should().Contain("isRaining");
        _builder.Problems[1].Should().Contain("fact is left out");
    }

    [Fact]
    public void ATagThatIsNoNameAndOneNobodyDeclaredAreTold()
    {
        FieldReader fields = _builder.Read("""{ "tag": "Status..Drunk", "known": "Nobody.Said" }""");
        TagRegistry tags = new TagRegistry();

        fields.Tag("tag"u8, tags).IsNone.Should().BeTrue();
        fields.KnownTag("known"u8, tags).IsNone.Should().BeTrue();

        _builder.Problems.Should().HaveCount(2);
    }

    [Fact]
    public void AnItemOfAListThatIsNoObjectIsTold()
    {
        FieldReader fields = _builder.Read("""{ "layers": [ 5 ] }""");
        JsonElement list;
        fields.TryGetList("layers"u8, out list).Should().BeTrue();

        FieldReader item = fields.Over(list[0], "the layer");

        item.IsObject.Should().BeFalse();
        _builder.Problems.Should().Equal("the layer is a number, not an object, so it is left out.");
    }
}
