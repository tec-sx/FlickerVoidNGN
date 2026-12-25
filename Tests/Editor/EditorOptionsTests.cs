namespace Straylight.Editor.Tests;

public sealed class EditorOptionsTests
{
    [Fact]
    public void ReadsAProjectFileAndAScene()
    {
        EditorOptions? options = EditorOptions.Parse(["Game.slproject", "--scene", "Scenes/Hall.slscene"], out string? error);

        error.Should().BeNull();
        options!.Project.Should().Be(Path.GetFullPath("Game.slproject"));
        options.Scene.Should().Be("Scenes/Hall.slscene");
    }

    [Fact]
    public void RefusesAnOptionItDoesNotKnow()
    {
        EditorOptions? options = EditorOptions.Parse(["Game.slproject", "--content", "Content"], out string? error);

        options.Should().BeNull();
        error.Should().Contain("Unknown or incomplete option --content");
    }
}
