using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Straylight.Editor.Persistence.Json;
using Straylight.Engine.Services.Resources;

namespace Straylight.Editor.Persistence.Tests.Json;

public sealed class JsonTextTests
{
    private const string Aim = """
        // Warm light that no shade touches.
        {
          "parent": "Glow.slmaster", // the engine's
          "parameters": {
            // The colour of the beads.
            "tint": [1, 0.72, 0.34],
            "glow": 1.40, /* twice a lamp's */
            "lit": 0
          },
        }

        """;

    [Fact]
    public void ChangesOnlyTheTextOfTheValueThatChanged()
    {
        string made = Update(Aim, """{ "parent": "Glow.slmaster", "parameters": { "tint": [0.3, 0.72, 0.34], "glow": 1.4, "lit": 0 } }""");

        made.Should().Be(Aim.Replace("[1, ", "[0.3, "));
    }

    [Fact]
    public void LeavesAFileWithTheSameValuesAsItIsWhateverTheirOrder()
    {
        string made = Update(Aim, """{ "parameters": { "lit": 0.0, "glow": 1.4, "tint": [1, 0.72, 0.34] }, "parent": "Glow.slmaster" }""");

        made.Should().Be(Aim);
    }

    [Fact]
    public void PutsANewMemberWhereTheNewTextHasItInTheStyleOfTheOthers()
    {
        string made = Update(Aim, """{ "parent": "Glow.slmaster", "parameters": { "tint": [1, 0.72, 0.34], "wrap": 0.5, "glow": 1.4, "lit": 0, "offset": [0, 1] }, "note": "It's Zoë's" }""");

        made.Should().Be("""
            // Warm light that no shade touches.
            {
              "parent": "Glow.slmaster", // the engine's
              "parameters": {
                // The colour of the beads.
                "tint": [1, 0.72, 0.34],
                "wrap": 0.5,
                "glow": 1.40, /* twice a lamp's */
                "lit": 0,
                "offset": [0, 1]
              },
              "note": "It's Zoë's",
            }

            """);
    }

    [Fact]
    public void TakesAMemberOutWithTheCommentsOfItsOwnLineAndTheOneAbove()
    {
        string made = Update(Aim, """{ "parameters": { "glow": 1.4 } }""");

        made.Should().Be("""
            // Warm light that no shade touches.
            {
              "parameters": {
                "glow": 1.40 /* twice a lamp's */
              },
            }

            """);
    }

    [Fact]
    public void KeepsACommentThatStandsByItselfWhenTheLineBelowGoes()
    {
        const string file = """
            {
              // Light

              // The sun.
              "sun": 1,
              "sky": 2

              // Fog comes later.
            }
            """;

        Update(file, """{ "sky": 2 }""").Should().Be("""
            {
              // Light

              "sky": 2

              // Fog comes later.
            }
            """);
        Update(file, "{ }").Should().Contain("// Light").And.Contain("// Fog comes later.").And.NotContain("The sun");
    }

    [Fact]
    public void FollowsTheRowsOfAListByTheirId()
    {
        const string file = """
            {
              "entities": [
                // The door to the cellar.
                { "id": "01", "name": "Door" },
                { "id": "02", "name": "Bell" }, // rings at noon
                // Lights the bar.
                { "id": "03", "name": "Lamp" }
              ]
            }
            """;

        string made = Update(file, """{ "entities": [ { "id": "03", "name": "Lantern" }, { "id": "02", "name": "Bell" }, { "id": "04", "name": "Mat" } ] }""");

        made.Should().Be("""
            {
              "entities": [
                // Lights the bar.
                { "id": "03", "name": "Lantern" },
                { "id": "02", "name": "Bell" }, // rings at noon
                { "id": "04", "name": "Mat" }
              ]
            }
            """);
    }

    [Fact]
    public void MovesARowWithoutAnIdWithItsComment()
    {
        const string file = """
            [
              "A", // first
              "B",
              "C"
            ]
            """;

        Update(file, """["B", "C", "A"]""").Should().Be("""
            [
              "B",
              "C",
              "A" // first
            ]
            """);
    }

    [Theory]
    [InlineData("[1, 2, 3]", "[1, 3]", "[1, 3]")]
    [InlineData("[1, 2, 3]", "[2, 3]", "[2, 3]")]
    [InlineData("[1, 2]", "[1, 2, 5]", "[1, 2, 5]")]
    [InlineData("[ 1, 2 ]", "[0, 1, 2]", "[ 0, 1, 2 ]")]
    [InlineData("[ 1 ]", "[]", "[]")]
    [InlineData("{}", "{\"a\":{\"b\":[]}}", "{\n  \"a\": {\n    \"b\": []\n  }\n}")]
    [InlineData("{ \"a\": 1, \"b\": 2 }", "{\"b\":2}", "{ \"b\": 2 }")]
    [InlineData("{ \"a\": { \"b\": 1 } }", "{\"a\":{\"b\":1},\"c\":{\"b\":2}}", "{ \"a\": { \"b\": 1 }, \"c\": { \"b\": 2 } }")]
    [InlineData("[1, // one\n 2]", "[2, 1]", "[2,\n 1 // one\n]")]
    [InlineData("{ /* none */ }", "{\"a\":1}", "{ /* none */ \"a\": 1}")]
    [InlineData("{ \"a\": 1 }", "{\"a\":\"it's\"}", "{ \"a\": \"it's\" }")]
    [InlineData("{ \"a\": 1 }", "[1]", "[1]")]
    public void KeepsTheLayoutOfAListOrObject(string file, string json, string expected)
    {
        Update(file, json).Should().Be(expected);
    }

    [Fact]
    public void WritesTheLineEndsTheFileHas()
    {
        string made = Update("{\r\n  \"a\": 1 // one\r\n}\r\n", """{ "a": 1, "b": 2 }""");

        made.Should().Be("{\r\n  \"a\": 1, // one\r\n  \"b\": 2\r\n}\r\n");
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ \"a\": ")]
    [InlineData("SLTT")]
    public void GivesTheNewTextForAFileThatCannotBeRead(string file)
    {
        Update(file, """{"a":1}""").Should().Be("""{"a":1}""");
    }

    [Fact]
    public void KeepsTheMarkAtTheStartOfAFile()
    {
        Update("\uFEFF{ \"a\": 1 } // end", """{"a":2}""").Should().Be("\uFEFF{ \"a\": 2 } // end");
    }

    [Theory]
    [InlineData("""{ "volume": 0.5, "pitch": 1, "loops": true, "clips": [ { "sound": "B", "gain": 1 } ], "note": null }""", """{ /* loud */ "volume": 0.5, "clips": [ { "sound": "B", "from": 0 } ], "start": 0 }""")]
    [InlineData("""{ "volume": 0.9, "pitch": 1, "loops": true, "clips": [ { "sound": "A", "gain": 2 } ], "note": null }""", """{ /* loud */ "volume": 0.90, "clips": [ { "sound": "A", "gain": 2, "from": 0 } ], "start": 0 }""")]
    [InlineData("""{ "volume": 0.9, "pitch": 2, "loops": true, "clips": [], "note": null }""", """{ /* loud */ "volume": 0.90, "pitch": 2, "clips": [], "start": 0 }""")]
    public void PutsOnlyWhatChangedInTheFileOfAnObjectThatIsWrittenWithEveryDefaultAndWithoutWhatItDoesNotKnow(string edited, string expected)
    {
        const string file = """{ /* loud */ "volume": 0.90, "clips": [ { "sound": "A", "from": 0 } ], "start": 0 }""";

        byte[] made = JsonText.Update(Encoding.UTF8.GetBytes(file), Encoding.UTF8.GetBytes(edited), WriteWhole);

        Encoding.UTF8.GetString(made).Should().Be(expected);
    }

    [Fact]
    public void WritesTheWholeObjectWhenItsFileCannotBeReadAsOne()
    {
        const string edited = """{ "volume": 0.9, "pitch": 1, "loops": true, "clips": [], "note": null }""";

        byte[] made = JsonText.Update("""{ "volume": 0.9, /* loud */ "clips": 3 }"""u8.ToArray(), Encoding.UTF8.GetBytes(edited), WriteWhole);

        Encoding.UTF8.GetString(made).Should().Contain("/* loud */").And.Contain("\"note\": null");
    }

    /// <summary>Random files with comments anywhere, brought up to date with random changes of their values.</summary>
    [Fact]
    public void AlwaysHoldsTheNewValuesAndNeverGivesUpTheFilesComments()
    {
        for (int seed = 0; seed < 3000; seed++)
        {
            JsonTextTestsBuilder builder = new JsonTextTestsBuilder(seed);
            string file = "// kept\n" + builder.MakeFile();
            string json = builder.MakeChange();

            string made = Update(file, json);

            using JsonDocument read = JsonDocument.Parse(made, JsonFiles.DocumentOptions);
            using JsonDocument wanted = JsonDocument.Parse(json);
            JsonElement.DeepEquals(read.RootElement, wanted.RootElement).Should().BeTrue("seed {0} makes {1} of {2} and {3}", seed, made, file, json);
            made.Should().StartWith("// kept\n", "seed {0} is brought up to date and not written anew, from {1} to {2}", seed, file, json);
        }
    }

    /// <summary>As an editor's object does: every value it knows with its default, and none it doesn't.</summary>
    private static byte[] WriteWhole(byte[] file)
    {
        JsonNode read = JsonNode.Parse(file, null, JsonFiles.DocumentOptions)!;
        JsonArray? clips = read["clips"] as JsonArray;
        if (clips is null)
        {
            throw new InvalidDataException("The clips are no list.");
        }

        JsonArray written = new JsonArray();
        foreach (JsonNode? clip in clips)
        {
            written.Add(new JsonObject { ["sound"] = clip!["sound"]!.DeepClone(), ["gain"] = clip["gain"]?.DeepClone() ?? 1 });
        }

        JsonObject whole = new JsonObject
        {
            ["volume"] = read["volume"]!.DeepClone(),
            ["pitch"] = read["pitch"]?.DeepClone() ?? 1,
            ["loops"] = true,
            ["clips"] = written,
            ["note"] = null,
        };
        return Encoding.UTF8.GetBytes(whole.ToJsonString());
    }

    private static string Update(string file, string json)
    {
        byte[] made = JsonText.Update(Encoding.UTF8.GetBytes(file), Encoding.UTF8.GetBytes(json));
        return Encoding.UTF8.GetString(made);
    }
}
