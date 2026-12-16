using System;
using System.Collections.Generic;
using System.IO;

using Straylight.Editor.Shell;

namespace Straylight.Editor.Tests.Shell;

public sealed class ContentNodeTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "straylight-content-" + Guid.NewGuid().ToString("N"));

    public ContentNodeTests()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "Scenes", "Rooms"));
        Directory.CreateDirectory(Path.Combine(_folder, ".hidden"));
        File.WriteAllText(Path.Combine(_folder, "Scenes", "Yard.slscene"), "{}");
        File.WriteAllText(Path.Combine(_folder, "Scenes", "Rooms", "Hall.slscene"), "{}");
        File.WriteAllText(Path.Combine(_folder, "Tags.sltags"), "{}");
    }

    public void Dispose()
    {
        Directory.Delete(_folder, true);
    }

    [Fact]
    public void ListsFoldersFirstThenFilesByNameWithTheirPathsInTheContent()
    {
        List<ContentNode> nodes = ContentNode.Build(_folder);

        nodes.Count.Should().Be(2, "a hidden folder is left out");
        nodes[0].Name.Should().Be("Scenes");
        nodes[0].IsFolder.Should().BeTrue();
        nodes[1].Name.Should().Be("Tags.sltags");
        List<ContentNode> scenes = nodes[0].Children;
        scenes[0].Name.Should().Be("Rooms");
        scenes[1].Path.Should().Be("Scenes/Yard.slscene");
        scenes[1].IsScene.Should().BeTrue();
        scenes[0].Children[0].Path.Should().Be("Scenes/Rooms/Hall.slscene");
    }
}
