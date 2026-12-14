using System.Text.Json;

using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Services.Tests.Resources;

public class JsonFilesTests
{
    [Fact]
    public void LaysOneValueOverAnotherPropertyByProperty()
    {
        using JsonDocument under = JsonDocument.Parse("""{ "a": 1, "b": { "c": 2, "d": 3 } }""");
        using JsonDocument over = JsonDocument.Parse("""{ "b": { "d": 4 }, "e": 5 }""");

        JsonElement merged = JsonFiles.Merge(under.RootElement, over.RootElement);

        merged.GetRawText().Should().Be("""{"a":1,"b":{"c":2,"d":4},"e":5}""");
    }

    [Fact]
    public void FindsWhatOneValueChangesInAnother()
    {
        using JsonDocument under = JsonDocument.Parse("""{ "a": 1, "b": { "c": 2, "d": 3 } }""");
        using JsonDocument value = JsonDocument.Parse("""{ "a": 1, "b": { "c": 2, "d": 4 } }""");

        JsonElement? difference = JsonFiles.Diff(under.RootElement, value.RootElement);
        JsonElement? none = JsonFiles.Diff(under.RootElement, under.RootElement);

        difference!.Value.GetRawText().Should().Be("""{"b":{"d":4}}""");
        none.Should().BeNull();
    }

    [Fact]
    public void ReadsWithCommentsAndTrailingCommasAndWritesWhatItReads()
    {
        MemoryStream file = new MemoryStream();
        StreamWriter writer = new StreamWriter(file);
        writer.Write("""
            {
              // the evening
              "name": "Dusk",
              "exposure": 0.25,
            }
            """);
        writer.Flush();
        file.Position = 0;

        Mood mood = JsonFiles.Read(file, TestJsonContext.Default.Mood, "Dusk.fvmood");
        MemoryStream written = new MemoryStream();
        JsonFiles.Write(written, mood, TestJsonContext.Default.Mood);
        written.Position = 0;
        Mood again = JsonFiles.Read(written, TestJsonContext.Default.Mood, "Dusk.fvmood");

        mood.Name.Should().Be("Dusk");
        again.Exposure.Should().Be(0.25f);
    }
}
