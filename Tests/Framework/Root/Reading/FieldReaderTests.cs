using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Tests.Sweeps;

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

        result.Cases.Should().Be(7 * 19);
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
        return builder.Problems.Count > 0;
    }
}
