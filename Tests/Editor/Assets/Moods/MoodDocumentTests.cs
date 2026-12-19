using System;
using System.Text;
using System.Text.Json.Nodes;

using Straylight.Editor.Assets.Moods;

namespace Straylight.Editor.Assets.Tests.Moods;

public sealed class MoodDocumentTests : IDisposable
{
    private readonly MoodDocumentTestsBuilder _builder = new MoodDocumentTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ReadsTheMoodFile()
    {
        MoodDocument document = _builder.Build();

        document.Path.Should().Be(MoodDocumentTestsBuilder.Night);
        document.Mood["exposure"]!.GetValue<float>().Should().Be(0.5f);
    }

    [Fact]
    public void HoldsEditsUnsavedUntilTheyAreSaved()
    {
        MoodDocument document = _builder.Build();

        document.Mood["exposure"] = 2;
        document.Hold();

        _builder.Content.IsUnsaved(MoodDocumentTestsBuilder.Night).Should().BeTrue();
        _builder.Load()["exposure"]!.GetValue<float>().Should().Be(2);
        _builder.ReadFile().Should().NotContain("\"exposure\": 2");
        _builder.Content.Save(MoodDocumentTestsBuilder.Night);
        _builder.ReadFile().Should().Contain("\"exposure\": 2");
    }

    [Fact]
    public void KeepsTheSchemaTheFileNames()
    {
        MoodDocument document = _builder.Build();

        document.Hold();
        _builder.Content.Save(MoodDocumentTestsBuilder.Night);

        _builder.ReadFile().Should().Contain("\"$schema\": \"../.schemas/mood.schema.json\"");
    }

    [Fact]
    public void EditsAMoodOfItsOwnNotOneLoadedBefore()
    {
        JsonObject loaded = _builder.Load();
        MoodDocument document = _builder.Build();

        document.Mood["exposure"] = 3;

        document.Mood.Should().NotBeSameAs(loaded);
        loaded["exposure"]!.GetValue<float>().Should().Be(0.5f);
    }

    [Fact]
    public void ShowsTheUnsavedEditsTheFileAlreadyHolds()
    {
        byte[] edited = Encoding.UTF8.GetBytes("{ \"exposure\": 4 }");
        _builder.Content.Edit(MoodDocumentTestsBuilder.Night, edited);

        MoodDocument document = _builder.Build();

        document.Mood["exposure"]!.GetValue<float>().Should().Be(4);
    }
}
