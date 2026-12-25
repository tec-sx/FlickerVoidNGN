using System.Text;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Tests.Scenes;

public class SceneFileTests
{
    private const string Inn = """
        {
          "$schema": "../.schemas/scene.schema.json",
          "entities": [
            { "id": "00000000000000a1", "name": "Inn", "transform": { "position": [1, 0, 0] } },
            { "id": "00000000000000a2", "name": "Cellar Door", "parent": "00000000000000a1", "template": "Door.slentity",
              "transform": { "position": [0, 0, 2] }, "doorSwing": { "locked": true } },
            // a comment, and a trailing comma
            { "id": "00000000000000a3", "doorSwing": { "angle": 45 }, "$note": "not a kind" },
          ]
        }
        """;

    [Fact]
    public void ReadsEachEntrysIdNameParentAndTemplate()
    {
        SceneFile file = Read(Inn);

        file.Count.Should().Be(3);
        file.Ids.ToArray().Should().Equal(new EntityId(0xa1), new EntityId(0xa2), new EntityId(0xa3));
        file.Parents.ToArray().Should().Equal(EntityId.None, new EntityId(0xa1), EntityId.None);
        file.Names.ToArray().Should().Equal("Inn", "Cellar Door", null);
        file.Templates.ToArray().Should().Equal(null, "Door.slentity", null);
        file.Schema.Should().Be("../.schemas/scene.schema.json");
    }

    [Fact]
    public void GroupsTheRowsKindByKindInTheOrderTheyFirstAppear()
    {
        SceneFile file = Read(Inn);

        file.Kinds.Length.Should().Be(2);
        file.Kinds[0].Kind.Should().Be("transform");
        file.Kinds[0].Entities.Should().Equal(0, 1);
        file.Kinds[1].Kind.Should().Be("doorSwing");
        file.Kinds[1].Entities.Should().Equal(1, 2);
        file.Kinds[1].Data[1].GetProperty("angle").GetInt32().Should().Be(45);
        file.GetRow(1, "doorSwing").GetProperty("locked").GetBoolean().Should().BeTrue();
        file.GetRow(0, "doorSwing").ValueKind.Should().Be(JsonValueKind.Undefined);
    }

    [Fact]
    public void ReadsIdsAndKindsWrittenWithEscapes()
    {
        const string escaped = """
            { "entities": [
              { "id": "00000000000000\u0061\u0031", "\u0064oorSwing": { "angle": 1 } },
              { "id": "00000000000000a2", "parent": "\u0030\u0030000000000000a1", "doorSwing": { "angle": 2 } }
            ] }
            """;

        SceneFile file = Read(escaped);

        file.Ids.ToArray().Should().Equal(new EntityId(0xa1), new EntityId(0xa2));
        file.Parents.ToArray().Should().Equal(EntityId.None, new EntityId(0xa1));
        file.Kinds.Length.Should().Be(1);
        file.Kinds[0].Kind.Should().Be("doorSwing");
        file.Kinds[0].Entities.Should().Equal(0, 1);
    }

    [Fact]
    public void AnEntryWithoutAnIdIsAnError()
    {
        Action read = () => Read("""{ "entities": [ { "name": "Lost" } ] }""");

        read.Should().Throw<InvalidDataException>().WithMessage("*has no id*");
    }

    [Fact]
    public void TwoEntriesWithOneIdAreAnError()
    {
        Action read = () => Read("""{ "entities": [ { "id": "00000000000000a1" }, { "id": "00000000000000a1" } ] }""");

        read.Should().Throw<InvalidDataException>().WithMessage("*00000000000000a1*");
    }

    [Fact]
    public void BrokenJsonIsAnError()
    {
        Action read = () => Read("""{ "entities": [ { "id": """);

        read.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void ATemplateHasOneEntityAtTheTop()
    {
        string two = """{ "entities": [ { "id": "0000000000000001" }, { "id": "0000000000000002" } ] }""";
        string one = """{ "entities": [ { "id": "0000000000000002", "parent": "0000000000000001" }, { "id": "0000000000000001" } ] }""";

        Action readTwo = () => EntityTemplate.Read(Encoding.UTF8.GetBytes(two), "Two.slentity");
        EntityTemplate template = EntityTemplate.Read(Encoding.UTF8.GetBytes(one), "Door.slentity");

        readTwo.Should().Throw<InvalidDataException>();
        template.Root.Should().Be(new EntityId(1));
        template.RootEntry.Should().Be(1);
    }

    private static SceneFile Read(string json)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        return SceneFile.Read(bytes, "Scenes/Inn.slscene");
    }
}
