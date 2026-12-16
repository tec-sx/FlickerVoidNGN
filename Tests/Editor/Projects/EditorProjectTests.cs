using System;
using System.IO;

using Straylight.Editor.Projects;

namespace Straylight.Editor.Tests.Projects;

public sealed class EditorProjectTests : IDisposable
{
    private readonly EditorProjectTestsBuilder _builder = new EditorProjectTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ReadsTheGameContentAndFirstSceneRelativeToTheFile()
    {
        string file = _builder.WithFile("Yard.slproject", """{ "name": "Yard", "game": "Game/Yard.csproj", "content": "Game/Content", "startScene": "Scenes/Yard.slscene" }""");

        EditorProject project = EditorProject.Read(file);

        project.Name.Should().Be("Yard");
        project.GameProject.Should().Be(Path.Combine(_builder.Folder, "Game", "Yard.csproj"));
        project.ContentFolder.Should().Be(Path.Combine(_builder.Folder, "Game", "Content"));
        project.StartScene.Should().Be("Scenes/Yard.slscene");
        project.Folder.Should().Be(_builder.Folder);
    }

    [Fact]
    public void TakesItsNameFromTheFileAndContentBesideItWhenTheyAreNotGiven()
    {
        string file = _builder.WithFile("Yard.slproject", """{ "game": "Yard.csproj" }""");

        EditorProject project = EditorProject.Read(file);

        project.Name.Should().Be("Yard");
        project.ContentFolder.Should().Be(Path.Combine(_builder.Folder, "Content"));
    }

    [Fact]
    public void RefusesAFileWithNoGame()
    {
        string file = _builder.WithFile("Yard.slproject", """{ "name": "Yard" }""");

        Action read = () => EditorProject.Read(file);

        read.Should().Throw<InvalidDataException>().WithMessage("*no game project*");
    }

    [Fact]
    public void RefusesAFileThatIsNoJson()
    {
        string file = _builder.WithFile("Yard.slproject", "not a project");

        Action read = () => EditorProject.Read(file);

        read.Should().Throw<InvalidDataException>();
    }
}
