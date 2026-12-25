using Straylight.Editor.Persistence.Projects;
using Straylight.Engine.Services.Resources;

namespace Straylight.Editor.Persistence.Tests.Projects;

public sealed class EditorProjectTests : IDisposable
{
    private readonly EditorProjectTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void BuildsTheGameTheProjectFileStandsInAndOpensItsBuiltContent()
    {
        string file = _builder.WithProject("""{ "startScene": "Scenes/Main.slscene" }""");

        EditorProject project = _builder.Open(file);

        string game = Path.Combine(_builder.Folder, "Source", "Game");
        project.Name.Should().Be("Hollow");
        project.Folder.Should().Be(_builder.Folder);
        project.CodeFolder.Should().Be(Path.Combine(_builder.Folder, "Source"));
        project.Game.Should().Be(Path.Combine(game, "Hollow.Game.csproj"));
        _builder.Built.Should().Equal(project.Game);
        project.Program.Should().Be(Path.Combine(game, "bin", "Hollow.Game.dll"));
        project.ContentFolder.Should().Be(Path.Combine(game, "bin", "Content"));
        project.SourceContent.Should().Be(Path.Combine(_builder.Folder, "Content"), "the build's manifest says so");
        project.StartupScene.Should().Be("Scenes/Main.slscene");
        project.GetBeside(".slsettings").Should().Be(Path.Combine(game, "Config", "Hollow.slsettings"));
    }

    [Fact]
    public void FindsWhereAFileIsBuiltFrom()
    {
        string file = _builder.WithProject();

        EditorProject project = _builder.Open(file);

        project.GetSourcePath("Scenes/Main.slscene").Should().Be(Path.Combine(_builder.Folder, "Content", "Scenes", "Main.slscene"));
        project.GetSourcePath("Kits/Handling/Hand.slentity").Should().Be(Path.Combine(_builder.Folder, "Source", "Handling", "Content", "Hand.slentity"));
    }

    [Fact]
    public void AProjectThatIsItsOwnFolderHasItsConfigBesideItsCSharpProject()
    {
        _builder.WithFile("Yard.csproj");
        string file = _builder.WithConfig("""{ "name": "The Yard" }""");

        EditorProject project = _builder.Open(file);

        project.Name.Should().Be("The Yard");
        project.Game.Should().Be(Path.Combine(_builder.Folder, "Yard.csproj"));
        project.Folder.Should().Be(_builder.Folder);
    }

    [Fact]
    public void PassesTheBuildsProgressOn()
    {
        string file = _builder.WithProject();
        IProgress<BuildProgress> progress = Substitute.For<IProgress<BuildProgress>>();

        _builder.Open(file, progress);

        _builder.Progress.Should().BeSameAs(progress);
    }

    [Fact]
    public void FindsTheProjectsOfAFolderInItsConfigAndInItsSource()
    {
        string game = _builder.WithProject();
        string own = _builder.WithConfig("{ }");

        IReadOnlyList<string> files = EditorProject.FindIn(_builder.Folder);

        files.Should().Equal(own, game);
    }

    [Fact]
    public void ReadsTheSplashImageRelativeToTheProjectFile()
    {
        string file = _builder.WithProject("""{ "splash": "../Splash.jpg" }""");

        string? splash = EditorProject.ReadSplash(file);

        splash.Should().Be(Path.Combine(_builder.Folder, "Source", "Game", "Splash.jpg"));
    }

    [Fact]
    public void AProjectFileWithoutASplashImageNamesNone()
    {
        string file = _builder.WithProject();

        string? splash = EditorProject.ReadSplash(file);

        splash.Should().BeNull();
    }

    [Fact]
    public void AProjectFileThatStandsInNoGameIsInvalid()
    {
        string file = _builder.WithConfig("{ }");

        Action open = () => _builder.Open(file);

        open.Should().Throw<InvalidDataException>().WithMessage("*Hollow.slproject is no game's*");
    }

    [Fact]
    public void ABrokenProjectFileIsNamed()
    {
        string file = _builder.WithProject("{ \"startScene\": 5 }");

        Action open = () => _builder.Open(file);

        open.Should().Throw<ResourceException>().WithMessage("*Hollow.slproject*startScene*");
    }

    [Fact]
    public void FindsTheSolutionTheBuildWrote()
    {
        string file = _builder.WithFile("Other.slnx").WithFile("Hollow.slnx").WithProject();

        EditorProject project = _builder.Open(file);

        project.Solution.Should().Be(Path.Combine(_builder.Folder, "Hollow.slnx"));
    }

    [Fact]
    public void HasNoSolutionBeforeTheBuildWroteOne()
    {
        string file = _builder.WithFile("Other.slnx").WithProject();

        EditorProject project = _builder.Open(file);

        project.Solution.Should().BeNull();
    }
}
