using System;
using System.Collections.Generic;
using System.IO;

using Straylight.Editor.Game;

namespace Straylight.Editor.Tests.Game;

public sealed class SceneDocumentTests
{
    private const string Yard = """
        {
          "entities": [
            { "id": "0000000000000001", "name": "Bell", "transform": { "position": [0, 1, 0] }, "meshLook": { "mesh": "Models/Bell.glb" } },
            { "id": "0000000000000002", "name": "Rope", "parent": "0000000000000001", "walker": { "radius": 2 } },
            { "id": "0000000000000003", "transform": {} }
          ],
          "kept": { "anything": true }
        }
        """;

    [Fact]
    public void ReadsTheEntitiesInFileOrderWithTheirComponents()
    {
        SceneDocument document = SceneDocument.Parse("Scenes/Yard.slscene", Yard);

        document.Entities.Count.Should().Be(3);
        document.Entities[0].Name.Should().Be("Bell");
        document.Entities[0].GetComponents().Should().Equal("transform", "meshLook");
        document.Entities[2].Name.Should().Be("0000000000000003", "an entity with no name shows its id");
    }

    [Fact]
    public void ListsChildrenUnderTheirParent()
    {
        SceneDocument document = SceneDocument.Parse("Scenes/Yard.slscene", Yard);

        List<SceneEntity> roots = document.GetChildren(string.Empty);
        List<SceneEntity> under = document.GetChildren("0000000000000001");

        roots.Count.Should().Be(2);
        under.Count.Should().Be(1);
        under[0].Name.Should().Be("Rope");
    }

    [Fact]
    public void KeepsWhatItKnowsNothingOfWhenWritten()
    {
        SceneDocument document = SceneDocument.Parse("Scenes/Yard.slscene", Yard);

        SceneDocument again = SceneDocument.Parse("Scenes/Yard.slscene", document.ToText());

        again.ToText().Should().Contain("\"anything\": true");
        again.Entities[1].ParentId.Should().Be("0000000000000001");
    }

    [Fact]
    public void CountsEachChangeUntilSaved()
    {
        string folder = Path.Combine(Path.GetTempPath(), "straylight-scene-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "Scenes"));
        try
        {
            SceneDocument document = SceneDocument.Parse("Scenes/Yard.slscene", Yard);

            document.Entities[0].Entry[SceneEntity.NameKey] = "Big Bell";
            document.MarkChanged();

            document.Version.Should().Be(1);
            document.HasChanges.Should().BeTrue();
            string file = Path.Combine(folder, "Scenes", "Yard.slscene");
            document.Save(file);
            document.HasChanges.Should().BeFalse();
            SceneDocument read = SceneDocument.Parse("Scenes/Yard.slscene", File.ReadAllText(file));
            read.Entities[0].Name.Should().Be("Big Bell");
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void SavesOnlyWhatChangedOverTheCommentsAndLayoutOfItsFile()
    {
        const string text = """
            {
              "entities": [
                // Rings at noon.
                { "id": "0000000000000001", "name": "Bell", "transform": { "position": [0, 1, 0] } },
                { "id": "0000000000000002", "name": "Rope", "parent": "0000000000000001" }, // hemp
              ],
            }
            """;
        string file = Path.Combine(Path.GetTempPath(), "straylight-scene-" + Guid.NewGuid().ToString("N") + ".slscene");
        File.WriteAllText(file, text);
        try
        {
            SceneDocument document = SceneDocument.Parse("Scenes/Yard.slscene", text);
            document.Entities[0].Entry[SceneEntity.NameKey] = "Big Bell";

            document.Save(file);

            File.ReadAllText(file).Should().Be(text.Replace("\"Bell\"", "\"Big Bell\""));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void RefusesTextThatIsNoScene()
    {
        Action parse = () => SceneDocument.Parse("Scenes/Bad.slscene", "[1, 2]");

        parse.Should().Throw<InvalidDataException>().WithMessage("*Bad.slscene*");
    }
}
