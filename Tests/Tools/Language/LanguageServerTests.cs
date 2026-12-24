using System.Text.Json.Nodes;

namespace Straylight.Tools.Language.Tests;

public sealed class LanguageServerTests : IDisposable
{
    private readonly LanguageServerTestsBuilder _builder = new LanguageServerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ARightFileHasNoProblems()
    {
        _builder.FindProblems("Content/Data/Ale.sldata", """
            {
              // A note to people, as is a field that starts with $.
              "$why": { "any": "thing" },
              "type": "item", "id": "Item.Ale", /* kilograms */ "weight": 0.5, "count": 2, "consumed": true, "icon": null, "holds": [ "Item.Key", ],
            }
            """).Should().BeEmpty();
    }

    [Theory]
    [InlineData("""{ "type": "item", "wieght": 2 }""", "\"wieght\": There is no field 'wieght' here.")]
    [InlineData("""{ "type": "item", "id": "Item.Al" }""", "\"Item.Al\": 'Item.Al' is none of the 2 names that can be here.")]
    [InlineData("""{ "type": "item", "weight": "2" }""", "\"2\": This should be a number.")]
    [InlineData("""{ "type": "item", "weight": 101 }""", "101: This should be 100 or less.")]
    [InlineData("""{ "type": "item", "weight": -1 }""", "-1: This should be 0 or more.")]
    [InlineData("""{ "type": "item", "count": 1.5 }""", "1.5: This should be a whole number.")]
    [InlineData("""{ "type": "item", "icon": "Ale.jpg" }""", "\"Ale.jpg\": 'Ale.jpg' does not fit: it should match (\\.png)$.")]
    [InlineData("""{ "type": "item", "holds": [ "Item.Key", "Key" ] }""", "\"Key\": 'Key' is none of the 2 names that can be here.")]
    [InlineData("""{ "type": "thing" }""", "\"thing\": 'thing' is none of the 2 names that can be here.")]
    [InlineData("""{ "id": "Item.Ale" }""", "{: The field 'type' is missing.")]
    public void AValueTheSchemaDoesNotAllowIsMarked(string text, string problem)
    {
        _builder.FindProblems("Content/Data/Ale.sldata", text).Should().Equal(problem);
    }

    [Theory]
    [InlineData("""{ "type": "item" "count": 2 }""", "\": A comma is missing after this.")]
    [InlineData("""{ "type": "item", "count": }""", " : A value is missing here.")]
    [InlineData("""{ "type": "item", "count" }""", "\"count\": A colon and a value are missing after this name.")]
    [InlineData("""{ "type": "item", count: 2 }""", "count: 2 : A field's name in quotes goes here.")]
    [InlineData("""{ "type": "item", "consumed": yes }""", "yes: 'yes' is no value; a text goes in quotes.")]
    [InlineData("""{ "type": "item", "count": 2""", "{: This is never closed: '}' is missing.")]
    [InlineData("""{ "type": "item", "count": 1, "count": 2 }""", "\"count\": 'count' is written twice.")]
    public void WhatIsNoJsonIsMarked(string text, string problem)
    {
        _builder.FindProblems("Content/Data/Ale.sldata", text).Should().Equal(problem);
    }

    [Fact]
    public void AFileWithoutASchemaIsOnlyCheckedToBeJson()
    {
        _builder.FindProblems("Content/Scenes/Inn.slscene", """{ "any": "thing" }""").Should().BeEmpty();
        _builder.FindProblems("Content/Scenes/Inn.slscene", """{ "any": "thing }""").Should().NotBeEmpty();
    }

    [Theory]
    [InlineData("""{ "type": | }""", """{ "type": "item"| }""", """{ "type": "recipe"| }""")]
    [InlineData("""{ "type": "item", "id": | }""", """{ "type": "item", "id": "Item.Ale"| }""", """{ "type": "item", "id": "Item.Key"| }""")]
    [InlineData("""{ "type": "item", "id": "It|em" }""", """{ "type": "item", "id": "Item.Ale"| }""", """{ "type": "item", "id": "Item.Key"| }""")]
    [InlineData("""{ "type": "item", "id": "Item.| }""", """{ "type": "item", "id": "Item.Ale"| }""", """{ "type": "item", "id": "Item.Key"| }""")]
    [InlineData("""{ "type": "item", "id": Item.K| }""", """{ "type": "item", "id": "Item.Ale"| }""", """{ "type": "item", "id": "Item.Key"| }""")]
    [InlineData("{ \"type\": \"item\", \"id\": |\n  \"count\": 2 }", "{ \"type\": \"item\", \"id\": \"Item.Ale\"|\n  \"count\": 2 }", "{ \"type\": \"item\", \"id\": \"Item.Key\"|\n  \"count\": 2 }")]
    [InlineData("""{ "type": "item", "holds": [ "Item.Key", | ] }""", """{ "type": "item", "holds": [ "Item.Key", "Item.Ale"| ] }""", """{ "type": "item", "holds": [ "Item.Key", "Item.Key"| ] }""")]
    [InlineData("""{ "type": "item", "consumed": | }""", """{ "type": "item", "consumed": true| }""", """{ "type": "item", "consumed": false| }""")]
    public void AValueIsCompletedByWhatCanBeThere(string text, params string[] completed)
    {
        _builder.Complete("Content/Data/Ale.sldata", text).Should().Equal(completed);
    }

    [Theory]
    [InlineData("""{ "type": "item", "id": "Item.Ale", "count": 1, "icon": null, "holds": [], | }""", """{ "type": "item", "id": "Item.Ale", "count": 1, "icon": null, "holds": [], "weight": | }""")]
    [InlineData("""{ "type": "item", "id": "Item.Ale", "count": 1, "icon": null, "holds": [], "we| }""", """{ "type": "item", "id": "Item.Ale", "count": 1, "icon": null, "holds": [], "weight": | }""")]
    [InlineData("""{ "type": "item", "id": "Item.Ale", "count": 1, "icon": null, "holds": [], we| }""", """{ "type": "item", "id": "Item.Ale", "count": 1, "icon": null, "holds": [], "weight": | }""")]
    [InlineData("""{ "type": "item", "id": "Item.Ale", "count": 1, "icon": null, "holds": [], "we|": 3 }""", """{ "type": "item", "id": "Item.Ale", "count": 1, "icon": null, "holds": [], "weight"|: 3 }""")]
    public void AFieldIsCompletedByThoseNotWrittenYet(string text, string completed)
    {
        List<string> found = _builder.Complete("Content/Data/Ale.sldata", text);

        found.Should().HaveCount(2, "weight and consumed are left").And.Contain(completed);
    }

    [Fact]
    public void AFieldIsExplained()
    {
        JsonNode? hover = _builder.Ask("textDocument/hover", "Content/Data/Ale.sldata", """{ "type": "item", "wei|ght": 2 }""");

        ((string)hover!["contents"]!["value"]!).Should().Be("In kilograms. (1 when left out)");
        _builder.Ask("textDocument/hover", "Content/Data/Ale.sldata", """{ "type": "item", "cou|nt": 2 }""").Should().BeNull();
    }

    [Fact]
    public void AnIdeIsToldWhatTheServerDoes()
    {
        List<JsonNode> said = _builder
            .Say(new JsonObject { ["id"] = 1, ["method"] = "initialize", ["params"] = new JsonObject() })
            .Say(new JsonObject { ["method"] = "initialized", ["params"] = new JsonObject() })
            .Say(new JsonObject { ["id"] = 2, ["method"] = "textDocument/rename", ["params"] = new JsonObject() })
            .Say(new JsonObject { ["id"] = 3, ["method"] = "shutdown" })
            .Say(new JsonObject { ["method"] = "exit" })
            .Say(new JsonObject { ["id"] = 4, ["method"] = "shutdown" })
            .Run();

        said.Should().HaveCount(3, "nothing is answered after the end");
        said[0]["result"]!["capabilities"]!["completionProvider"].Should().NotBeNull();
        ((int)said[1]["error"]!["code"]!).Should().Be(-32601);
        said[2]["error"].Should().BeNull();
    }
}
