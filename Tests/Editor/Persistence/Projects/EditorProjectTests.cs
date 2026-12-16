using Straylight.Editor.Persistence.Projects;

namespace Straylight.Editor.Persistence.Tests.Projects;

public sealed class EditorProjectTests : IDisposable
{
    private readonly EditorProjectTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void BuildsTheGameAndOpensItsBuiltContent()
    {
        string file = _builder.WithProjectFile("Hollow.slproject", """{ "game": "Source/Launcher/Hollow.Launcher.csproj", "startScene": "Scenes/Main.slscene" }""");

        EditorProject project = _builder.Open(file);

        project.Name.Should().Be("Hollow");
        project.Game.Should().Be(Path.Combine(_builder.Folder, "Source", "Launcher", "Hollow.Launcher.csproj"));
        _builder.Built.Should().Equal(project.Game);
        project.Program.Should().Be(_builder.Program);
        project.ContentFolder.Should().Be(Path.Combine(_builder.OutputFolder, "Content"));
        project.StartupScene.Should().Be("Scenes/Main.slscene");
    }

    [Fact]
    public void PassesTheBuildsProgressOn()
    {
        string file = _builder.WithProjectFile("Hollow.slproject", """{ "game": "Source/Launcher/Hollow.Launcher.csproj" }""");
        IProgress<BuildProgress> progress = Substitute.For<IProgress<BuildProgress>>();

        _builder.Open(file, progress);

        _builder.Progress.Should().BeSameAs(progress);
    }

    [Fact]
    public void ReadsTheSplashImageTheProjectFileNamesBesideIt()
    {
        string file = _builder.WithProjectFile("Hollow.slproject", """{ "game": "Source/Launcher/Hollow.Launcher.csproj", "splash": "Splash.jpg" }""");

        string? splash = EditorProject.ReadSplash(file);

        splash.Should().Be(Path.Combine(_builder.Folder, "Splash.jpg"));
    }

    [Fact]
    public void AProjectFileWithoutASplashImageNamesNone()
    {
        string file = _builder.WithProjectFile("Hollow.slproject", """{ "game": "Source/Launcher/Hollow.Launcher.csproj" }""");

        string? splash = EditorProject.ReadSplash(file);

        splash.Should().BeNull();
    }

    [Fact]
    public void AProjectFileWithoutAGameIsInvalid()
    {
        string file = _builder.WithProjectFile("Hollow.slproject", """{ "startScene": "Scenes/Main.slscene" }""");

        Action open = () => _builder.Open(file);

        open.Should().Throw<InvalidDataException>().WithMessage("*Hollow.slproject*game*");
    }

    [Fact]
    public void FindsTheSolutionNamedAfterTheProjectBeforeAnyOther()
    {
        _builder.WithFile("Other.sln").WithFile("Hollow.slnx");
        string file = _builder.WithProjectFile("Hollow.slproject", """{ "game": "Source/Launcher/Hollow.Launcher.csproj" }""");

        EditorProject project = _builder.Open(file);

        project.Solution.Should().Be(Path.Combine(_builder.Folder, "Hollow.slnx"));
    }

    [Fact]
    public void FindsAnySolutionBesideTheProjectFile()
    {
        _builder.WithFile("Game.sln");
        string file = _builder.WithProjectFile("Hollow.slproject", """{ "game": "Source/Launcher/Hollow.Launcher.csproj" }""");

        EditorProject project = _builder.Open(file);

        project.Solution.Should().Be(Path.Combine(_builder.Folder, "Game.sln"));
    }

    [Fact]
    public void HasNoSolutionWhenNoneIsBesideTheProjectFile()
    {
        string file = _builder.WithProjectFile("Hollow.slproject", """{ "game": "Source/Launcher/Hollow.Launcher.csproj" }""");

        EditorProject project = _builder.Open(file);

        project.Solution.Should().BeNull();
    }

    [Fact]
    public void ReadsTheProjectsOwnNameAndTheContentItIsBuiltFrom()
    {
        string file = _builder.WithProjectFile("Hollow.slproject", """{ "name": "Hollow Town", "game": "Source/Launcher/Hollow.Launcher.csproj", "content": "Art/Content" }""");

        EditorProject project = _builder.Open(file);

        project.Name.Should().Be("Hollow Town");
        project.SourceContent.Should().Be(Path.Combine(_builder.Folder, "Art", "Content"));
    }

    [Fact]
    public void SavesScenesIntoTheContentFolderBesideTheProjectFileByDefault()
    {
        string file = _builder.WithProjectFile("Hollow.slproject", """{ "game": "Source/Launcher/Hollow.Launcher.csproj" }""");

        EditorProject project = _builder.Open(file);

        project.SourceContent.Should().Be(Path.Combine(_builder.Folder, "Content"));
    }
}
