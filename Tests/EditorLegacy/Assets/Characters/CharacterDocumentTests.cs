using System.Text.Json.Nodes;

using FlickerVoid.EditorLegacy.Assets.Characters;
using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Rendering.Meshes;

namespace FlickerVoid.EditorLegacy.Assets.Tests.Characters;

public sealed class CharacterDocumentTests : IDisposable
{
    private const string Hero = "Characters/Hero.fvcharacter";

    private readonly CharacterDocumentTestsBuilder _builder = new();

    [Fact]
    public void ReadsTheCharacterWithWhatItExtends()
    {
        CharacterDocument document = _builder.WithHumanoidAndHero().Open(Hero);

        document.File.Skinning.MaxWeights.Should().Be(8);
        document.File.Parts.Keys.Should().BeEquivalentTo("Body", "Coat");
        document.Extends.Should().Be("Characters/Humanoid.fvcharacter");
        document.Changes.Select(static change => change.ToString()).Should().Equal("parts · Coat");
    }

    [Fact]
    public void AnEditKeepsOnlyTheFilesOwnValuesUnsavedAsOneUndoStep()
    {
        CharacterDocument document = _builder.WithHumanoidAndHero().Open(Hero);

        document.Edit(static own => own["skinning"] = new JsonObject { ["maxWeights"] = 4 });

        document.File.Skinning.MaxWeights.Should().Be(4);
        document.File.Skinning.Method.Should().Be(SkinMethod.DualQuaternion);
        JsonObject held = _builder.ReadHeld(Hero);
        held.ContainsKey("skeleton").Should().BeFalse();
        held["skinning"]!["maxWeights"]!.GetValue<int>().Should().Be(4);
        _builder.Content.IsUnsaved(Hero).Should().BeTrue();
        _builder.Content.GetHistory(Hero).CanUndo.Should().BeTrue();
        document.Changes.Select(static change => change.ToString()).Should().Contain("skinning · maxWeights");
    }

    [Fact]
    public void ResetTakesTheParentsValueAgain()
    {
        CharacterDocument document = _builder.WithHumanoidAndHero().Open(Hero);
        document.Edit(static own => own["skinning"] = new JsonObject { ["maxWeights"] = 4 });
        CharacterChange weights = document.Changes.Single(static change => change.ToString() == "skinning · maxWeights");

        document.Reset(weights);

        document.File.Skinning.MaxWeights.Should().Be(8);
        document.Changes.Select(static change => change.ToString()).Should().Equal("parts · Coat");
    }

    [Fact]
    public void ReloadShowsTheFileAfterAnUndo()
    {
        CharacterDocument document = _builder.WithHumanoidAndHero().Open(Hero);
        document.Edit(static own => own["skinning"] = new JsonObject { ["maxWeights"] = 4 });

        _builder.Content.GetHistory(Hero).Undo();
        document.Reload();

        document.File.Skinning.MaxWeights.Should().Be(8);
    }

    [Theory]
    [InlineData("[ 1 ]")]
    [InlineData("""{ "extends": 3 }""")]
    [InlineData("""{ "parts": 3 }""")]
    [InlineData("""{ "skinning": { "maxWeights": "many" } }""")]
    public void AFileOfTheWrongShapeIsReportedAsUnreadable(string text)
    {
        _builder.WithFile("Characters/Broken.fvcharacter", text);

        Func<CharacterDocument> opening = () => _builder.Open("Characters/Broken.fvcharacter");

        opening.Should().Throw<Exception>().Which.Should().Match(static exception => exception is InvalidDataException || exception is IOException);
    }

    public void Dispose() => _builder.Dispose();
}
