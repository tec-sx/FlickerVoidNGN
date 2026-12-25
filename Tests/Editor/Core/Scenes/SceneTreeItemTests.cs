using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Game;

namespace Straylight.Editor.Core.Tests.Scenes;

public sealed class SceneTreeItemTests
{
    [Theory]
    [InlineData("{ \"name\": \"Wall\", \"coat\": { \"layers\": [\"Brick.slmat\", \"Moss.slmat\"] } }", "2 layers")]
    [InlineData("{ \"name\": \"Wall\", \"coat\": { \"layers\": [\"Brick.slmat\"] } }", "1 layer")]
    [InlineData("{ \"name\": \"Wall\", \"coat\": { \"layers\": [] } }", "")]
    [InlineData("{ \"name\": \"Wall\", \"coat\": 5 }", "")]
    [InlineData("{ \"name\": \"Wall\" }", "")]
    public void ItSaysHowManyPaintedLayersItsEntityHas(string entry, string note)
    {
        SceneTreeItem item = Build(entry);

        item.Note.Should().Be(note);
    }

    [Fact]
    public void AFolderSaysNothing()
    {
        SceneTreeItem folder = new SceneTreeItem("Walls", "Walls", "Folder", null, Array.Empty<SceneTreeItem>());

        folder.Note.Should().BeEmpty();
    }

    [Fact]
    public void AnEditHasEveryRowReadItsNoteAgain()
    {
        SceneTreeItem shelf = Build("{ \"name\": \"Shelf\" }");
        SceneTreeItem wall = Build("{ \"name\": \"Wall\" }", shelf);
        List<string> told = new List<string>();
        Listen(wall, told);
        Listen(shelf, told);

        SceneTreeItem.ShowNotes(new SceneTreeItem[] { wall });

        told.Should().Equal("Wall Note", "Shelf Note");
    }

    private static void Listen(SceneTreeItem item, List<string> told)
    {
        void Tell(object? sender, PropertyChangedEventArgs e)
        {
            told.Add(item.Name + " " + e.PropertyName);
        }

        item.PropertyChanged += Tell;
    }

    private static SceneTreeItem Build(string entry, params SceneTreeItem[] children)
    {
        SceneEntity entity = new SceneEntity(JsonNode.Parse(entry)!.AsObject());
        return new SceneTreeItem(entity.Name, string.Empty, "Entity", entity, children);
    }
}
