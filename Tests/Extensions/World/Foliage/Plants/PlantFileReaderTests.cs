using System.Numerics;
using System.Text.Json;
using Straylight.Extensions.Foliage.Plants;

namespace Straylight.Extensions.Foliage.Tests.Plants;

public sealed class PlantFileReaderTests
{
    private readonly List<string> _problems = new List<string>();

    [Fact]
    public void AnEmptyFileIsARoundTreeWithoutAWord()
    {
        PlantFile file = Read("{}");

        file.Habit.Should().Be(PlantHabitType.Round);
        file.Height.Should().Be(9);
        file.OrderCount.Should().Be(4);
        _problems.Should().BeEmpty();
    }

    [Fact]
    public void WhatTheFileNamesStandsInPlaceOfItsHabits()
    {
        PlantFile file = Read("""
            { "habit": "Conifer", "seed": 9, "height": 14, "branches": { "count": [20, 2], "shape": "Flame" },
              "leaves": { "clumps": 40, "blossom": 0.25 }, "colors": { "leaf": [0.1, 0.2, 0.3] }, "wind": { "bend": 0.5 } }
            """);

        file.Seed.Should().Be(9);
        file.Height.Should().Be(14);
        file.Orders[1].Count.Should().Be(20);
        file.Orders[2].Count.Should().Be(2);
        file.Orders[1].Angle.Should().Be(100);
        file.Crown.Should().Be(CrownShapeType.Flame);
        file.Leaves.Clumps.Should().Be(40);
        file.Leaves.Stroke.Should().Be(StrokeType.Needle);
        file.LeafColor.Should().Be(new Vector3(0.1f, 0.2f, 0.3f));
        file.Bend.Should().Be(0.5f);
        _problems.Should().BeEmpty();
    }

    [Theory]
    [InlineData("""{ "height": 100 }""", "height")]
    [InlineData("""{ "habit": "Cactus" }""", "habit")]
    [InlineData("""{ "colour": 1 }""", "colour")]
    [InlineData("""{ "scale": [2, 1] }""", "scale")]
    [InlineData("""{ "branches": { "angle": [200, 10, 10] } }""", "angle")]
    [InlineData("""{ "colors": { "leaf": [2, 0, 0] } }""", "leaf")]
    [InlineData("""{ "branches": { "levels": 0 } }""", "clumps")]
    public void WhatIsWrongIsToldByNameAndLeftUsable(string json, string named)
    {
        PlantFile file = Read(json);

        _problems.Should().ContainSingle().Which.Should().Contain(named).And.Contain("Oak.slfoliage");
        file.Height.Should().BeInRange(0.05f, 40);
        file.ScaleLeast.Should().BeLessThanOrEqualTo(file.ScaleMost);
    }

    [Fact]
    public void EveryHabitIsWithinWhatAFileMaySay()
    {
        foreach (PlantHabitType habit in Enum.GetValues<PlantHabitType>())
        {
            Read("{ \"habit\": \"" + habit + "\" }").Habit.Should().Be(habit);
        }

        _problems.Should().BeEmpty();
    }

    private PlantFile Read(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        return PlantFileReader.Read(document.RootElement, "Foliage/Oak.slfoliage", _problems);
    }
}
