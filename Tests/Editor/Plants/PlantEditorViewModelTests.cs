using System;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;

using Straylight.Editor.Assets;
using Straylight.Editor.Plants;
using Straylight.Extensions.Foliage.Plants;

namespace Straylight.Editor.Tests.Plants;

[Collection(GameCollection.Name)]
public sealed class PlantEditorViewModelTests : IDisposable
{
    private readonly PlantEditorViewModelTestsBuilder _builder = new PlantEditorViewModelTestsBuilder();

    [Fact]
    public void AFileShowsItsHabitsNumbersAndKeepsOnlyThoseEdited()
    {
        PlantEditorViewModel editor = _builder.Build("{ \"habit\": \"round\", \"seed\": 3 }");
        double before = editor.Height;

        editor.Height = 14;
        editor.LeafSize = 0.7;

        JsonObject file = _builder.ReadFile();
        before.Should().Be(9);
        editor.Height.Should().Be(14);
        file["height"]!.GetValue<double>().Should().Be(14);
        file["leaves"]!.AsObject().Should().ContainSingle("the rest stay the habit's");
        file.ContainsKey("branches").Should().BeFalse();
    }

    [Fact]
    public void AnOpenerCrownHasFewerClumpsAndAWiderOneLongerLimbs()
    {
        PlantEditorViewModel editor = _builder.Build("{ \"habit\": \"round\" }");
        double openness = editor.Openness;

        editor.Openness = 80;
        editor.Crown = 90;

        JsonObject file = _builder.ReadFile();
        openness.Should().Be(40);
        file["leaves"]!["clumps"]!.GetValue<int>().Should().Be(80);
        file["branches"]!["length"]!.AsArray().Should().HaveCount(3);
        file["branches"]!["length"]![0]!.GetValue<double>().Should().Be(0.9);
        editor.HasProblems.Should().BeFalse();
    }

    [Fact]
    public void AnotherHabitStartsAgainAndOneUndoBringsTheOldPlantBack()
    {
        PlantEditorViewModel editor = _builder.Build("{ \"habit\": \"round\", \"seed\": 3, \"species\": \"Plant.Oak\", \"height\": 14 }");

        editor.Habits[(int)PlantHabitType.Reed].ChooseCommand.Execute(null);
        JsonObject changed = _builder.ReadFile();
        bool isTuft = editor.IsTuft;
        _builder.Content.GetHistory(PlantEditorViewModelTestsBuilder.Path).Undo();

        changed["habit"]!.GetValue<string>().Should().Be("reed");
        changed["seed"]!.GetValue<int>().Should().Be(3);
        changed["species"]!.GetValue<string>().Should().Be("Plant.Oak");
        changed.ContainsKey("height").Should().BeFalse();
        isTuft.Should().BeTrue();
        editor.Height.Should().Be(14);
        editor.Habits[(int)PlantHabitType.Round].IsChosen.Should().BeTrue();
    }

    [Fact]
    public void AnAutumnColourIsInAMaterialOfThePlantsOwn()
    {
        PlantEditorViewModel editor = _builder.Build("{ \"habit\": \"slender\" }");

        editor.Autumn.R = 0.8;

        string path = _builder.ReadFile()["materials"]!["leaf"]!.GetValue<string>();
        string material = Encoding.UTF8.GetString(_builder.Content.Read(path));
        path.Should().Be("Foliage/Plant Leaf.slmat");
        material.Should().Contain("Extensions/Foliage/Materials/Leaf.slmat").And.Contain("0.8");
        editor.Turns.Should().BeTrue();
        editor.Autumn.R.Should().BeApproximately(0.8, 0.001);
    }

    [Fact]
    public void AnotherAutumnKeepsTheCommentsOfThePlantsMaterialThroughUndoAndRedo()
    {
        const string leaf = "{\n  \"parent\": \"Extensions/Foliage/Materials/Leaf.slmat\",\n  \"parameters\": {\n    \"autumn\": [0.5, 0.25, 0.05] // rust\n  }\n}\n";
        PlantEditorViewModel editor = _builder.WithFile("Foliage/Plant Leaf.slmat", leaf).Build("{ \"habit\": \"slender\", \"materials\": { \"leaf\": \"Foliage/Plant Leaf.slmat\" } }");

        editor.Autumn.R = 0.75;
        string changed = Encoding.UTF8.GetString(_builder.Content.Read("Foliage/Plant Leaf.slmat"));
        _builder.Content.GetHistory(PlantEditorViewModelTestsBuilder.Path).Undo();
        string undone = Encoding.UTF8.GetString(_builder.Content.Read("Foliage/Plant Leaf.slmat"));
        _builder.Content.GetHistory(PlantEditorViewModelTestsBuilder.Path).Redo();
        string redone = Encoding.UTF8.GetString(_builder.Content.Read("Foliage/Plant Leaf.slmat"));

        changed.Should().Be(leaf.Replace("[0.5,", "[0.75,"));
        undone.Should().Be(leaf);
        redone.Should().Be(changed);
    }

    [Fact]
    public void ThePlantAndTheHabitsAreDrawnAndTheSeasonBaresIt()
    {
        PlantEditorViewModel editor = _builder.Build("{ \"habit\": \"round\" }");

        editor.Draw(0, 120, 120);
        byte[] summer = editor.Picture!.Pixels;
        editor.Season = 100;
        editor.Draw(0, 120, 120);
        byte[] winter = editor.Picture.Pixels;

        editor.Habits[1].Picture.Should().NotBeNull();
        editor.Habits[2].Picture.Should().BeNull("a tile is drawn at a time");
        CountGreen(summer).Should().BeGreaterThan(CountGreen(winter) * 4);
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    private static int CountGreen(byte[] pixels)
    {
        int count = 0;
        for (int i = 0; i < pixels.Length; i += 4)
        {
            if (pixels[i + 1] > pixels[i] + 8 && pixels[i + 1] > pixels[i + 2] + 8)
            {
                count++;
            }
        }

        return count;
    }
}
