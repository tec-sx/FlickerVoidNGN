using FlickerVoid.EditorLegacy.Persistence.Projects;

namespace FlickerVoid.EditorLegacy.Persistence.Tests.Projects;

public sealed class EditorProjectTests : IDisposable
{
    private readonly EditorProjectTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void BuildsTheGameAndOpensItsBuiltContent()
    {
        string file = _builder.WithProjectFile("Hollow.fvproject", """{ "game": "Source/Launcher/Hollow.Launcher.csproj", "startupScene": "Scenes/Main.fvscene" }""");

        EditorProject project = _builder.Open(file);

        project.Name.Should().Be("Hollow");
        project.Game.Should().Be(Path.Combine(_builder.Folder, "Source", "Launcher", "Hollow.Launcher.csproj"));
        _builder.Built.Should().Equal(project.Game);
        project.Program.Should().Be(_builder.Program);
        project.ContentFolder.Should().Be(Path.Combine(_builder.OutputFolder, "Content"));
        project.StartupScene.Should().Be("Scenes/Main.fvscene");
    }

    [Fact]
    public void PassesTheBuildsProgressOn()
    {
        string file = _builder.WithProjectFile("Hollow.fvproject", """{ "game": "Source/Launcher/Hollow.Launcher.csproj" }""");
        IProgress<BuildProgress> progress = Substitute.For<IProgress<BuildProgress>>();

        _builder.Open(file, progress);

        _builder.Progress.Should().BeSameAs(progress);
    }

    [Fact]
    public void ReadsTheSplashImageTheProjectFileNamesBesideIt()
    {
        string file = _builder.WithProjectFile("Hollow.fvproject", """{ "game": "Source/Launcher/Hollow.Launcher.csproj", "splash": "Splash.jpg" }""");

        string? splash = EditorProject.ReadSplash(file);

        splash.Should().Be(Path.Combine(_builder.Folder, "Splash.jpg"));
    }

    [Fact]
    public void AProjectFileWithoutASplashImageNamesNone()
    {
        string file = _builder.WithProjectFile("Hollow.fvproject", """{ "game": "Source/Launcher/Hollow.Launcher.csproj" }""");

        string? splash = EditorProject.ReadSplash(file);

        splash.Should().BeNull();
    }

    [Fact]
    public void AProjectFileWithoutAGameIsInvalid()
    {
        string file = _builder.WithProjectFile("Hollow.fvproject", """{ "startupScene": "Scenes/Main.fvscene" }""");

        Action open = () => _builder.Open(file);

        open.Should().Throw<InvalidDataException>().WithMessage("*Hollow.fvproject*game*");
    }

    [Fact]
    public void FindsTheSolutionNamedAfterTheProjectBeforeAnyOther()
    {
        _builder.WithFile("Other.sln").WithFile("Hollow.slnx");
        string file = _builder.WithProjectFile("Hollow.fvproject", """{ "game": "Source/Launcher/Hollow.Launcher.csproj" }""");

        EditorProject project = _builder.Open(file);

        project.Solution.Should().Be(Path.Combine(_builder.Folder, "Hollow.slnx"));
    }

    [Fact]
    public void FindsAnySolutionBesideTheProjectFile()
    {
        _builder.WithFile("Game.sln");
        string file = _builder.WithProjectFile("Hollow.fvproject", """{ "game": "Source/Launcher/Hollow.Launcher.csproj" }""");

        EditorProject project = _builder.Open(file);

        project.Solution.Should().Be(Path.Combine(_builder.Folder, "Game.sln"));
    }

    [Fact]
    public void HasNoSolutionWhenNoneIsBesideTheProjectFile()
    {
        string file = _builder.WithProjectFile("Hollow.fvproject", """{ "game": "Source/Launcher/Hollow.Launcher.csproj" }""");

        EditorProject project = _builder.Open(file);

        project.Solution.Should().BeNull();
    }
}
