using System.Collections.Generic;
using System.Text.Json.Nodes;

using Straylight.Editor.Inspector;
using Straylight.Editor.Scenes;

namespace Straylight.Editor.Tests.Inspector;

public sealed class FieldReaderTests
{
    private const string Scene = """
        { "entities": [ { "id": "0000000000000001", "name": "Lamp",
          "pointLight": { "color": [1, 0.7, 0.4], "intensity": 8, "shadows": true, "lens": "Lenses/Warm.sllens",
                          "shape": { "box": [1, 2, 3] }, "tags": [ "A", "B" ] } } ] }
        """;

    [Fact]
    public void MakesAFieldForEachValueByItsKind()
    {
        List<FieldItem> fields = ReadLight(out SceneDocument _);

        fields.Count.Should().Be(6);
        fields[0].Should().BeOfType<VectorField>();
        fields[1].Should().BeOfType<NumberField>();
        fields[2].Should().BeOfType<BoolField>();
        fields[3].Should().BeOfType<TextField>();
        fields[4].Should().BeOfType<GroupField>();
        fields[5].Should().BeOfType<JsonField>("a list of texts has no field of its own");
        GroupField shape = (GroupField)fields[4];
        shape.Children[0].Should().BeOfType<VectorField>();
    }

    [Fact]
    public void WritesAnEditBackIntoTheSceneAndCountsIt()
    {
        List<FieldItem> fields = ReadLight(out SceneDocument document);
        VectorField color = (VectorField)fields[0];
        NumberField intensity = (NumberField)fields[1];

        color.Y = 0.5;
        intensity.Value = 12;

        document.Version.Should().Be(2);
        string text = document.ToText();
        text.Should().Contain("\"intensity\": 12");
        SceneDocument read = SceneDocument.Parse("Scenes/Lamp.slscene", text);
        JsonArray written = (JsonArray)read.Entities[0].Entry["pointLight"]!["color"]!;
        written[1]!.GetValue<double>().Should().Be(0.5);
    }

    [Fact]
    public void KeepsTextThatIsNoJsonOutOfTheScene()
    {
        List<FieldItem> fields = ReadLight(out SceneDocument document);
        JsonField tags = (JsonField)fields[5];

        tags.Text = "[ \"A\", ";

        tags.IsValid.Should().BeFalse();
        document.Version.Should().Be(0);
        tags.Text = "[ \"C\" ]";
        tags.IsValid.Should().BeTrue();
        document.ToText().Should().Contain("\"C\"");
    }

    private static List<FieldItem> ReadLight(out SceneDocument document)
    {
        document = SceneDocument.Parse("Scenes/Lamp.slscene", Scene);
        JsonObject light = (JsonObject)document.Entities[0].Entry["pointLight"]!;
        return FieldReader.Read(light, document);
    }
}
