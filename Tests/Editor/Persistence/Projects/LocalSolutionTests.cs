using Straylight.Editor.Persistence.Projects;

namespace Straylight.Editor.Persistence.Tests.Projects;

public sealed class LocalSolutionTests : IDisposable
{
    private const string Runtime = """<ProjectReference Include="$(FlickerVoidEngine)Source/Framework/Root/Straylight.Framework.csproj" />""";

    private readonly LocalSolutionTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void WritesTheGamesSolutionWithTheEngineProjectsItReferencesBesideIt()
    {
        _builder
            .WithSolution("Source/Launcher/Hollow.Launcher.csproj")
            .WithGameProject("Source/Launcher/Hollow.Launcher.csproj", Runtime)
            .WithEngineProject("Source/Framework/Root/Straylight.Framework.csproj");

        string local = _builder.Write();

        local.Should().Be(Path.Combine(_builder.GameFolder, "Hollow.Local.slnx"));
        _builder.ListProjects(local, "/Source/").Should().Equal("Source/Launcher/Hollow.Launcher.csproj");
        _builder.EngineProjects(local).Should().Equal("../Engine/Source/Framework/Root/Straylight.Framework.csproj");
    }

    [Fact]
    public void FollowsTheEnginesOwnReferences()
    {
        _builder
            .WithSolution("Source/Launcher/Hollow.Launcher.csproj")
            .WithGameProject("Source/Launcher/Hollow.Launcher.csproj", """<ProjectReference Include="$(FlickerVoidEngine)Source/Framework/Game/Straylight.Framework.Game.csproj" />""")
            .WithEngineProject("Source/Framework/Game/Straylight.Framework.Game.csproj", """<ProjectReference Include="../Root/Straylight.Framework.csproj" />""")
            .WithEngineProject("Source/Framework/Root/Straylight.Framework.csproj");

        string local = _builder.Write();

        _builder.EngineProjects(local).Should().Equal(
            "../Engine/Source/Framework/Game/Straylight.Framework.Game.csproj",
            "../Engine/Source/Framework/Root/Straylight.Framework.csproj");
    }

    [Fact]
    public void FollowsTheReferencesOfTheFilesAProjectImports()
    {
        _builder
            .WithSolution("Source/Launcher/Hollow.Launcher.csproj")
            .WithGameProject("Source/Launcher/Hollow.Launcher.csproj", """<Import Project="$(FlickerVoidEngine)Source/Tools/Builder/Straylight.Tools.Builder.targets" />""")
            .WithEngineProject("Source/Tools/Builder/Straylight.Tools.Builder.targets", """<ProjectReference Include="$(MSBuildThisFileDirectory)Straylight.Tools.Builder.csproj" />""")
            .WithEngineProject("Source/Tools/Builder/Straylight.Tools.Builder.csproj");

        string local = _builder.Write();

        _builder.EngineProjects(local).Should().Equal("../Engine/Source/Tools/Builder/Straylight.Tools.Builder.csproj");
    }

    [Fact]
    public void LeavesOutTheEngineProjectsTheGameDoesNotBuild()
    {
        _builder
            .WithSolution("Source/Launcher/Hollow.Launcher.csproj")
            .WithGameProject("Source/Launcher/Hollow.Launcher.csproj", Runtime)
            .WithEngineProject("Source/Framework/Root/Straylight.Framework.csproj")
            .WithEngineProject("Source/Editor/Straylight.Editor.csproj");

        string local = _builder.Write();

        _builder.EngineProjects(local).Should().Equal("../Engine/Source/Framework/Root/Straylight.Framework.csproj");
    }

    [Fact]
    public void ListsAnEngineProjectTheSolutionAlreadyHasOnlyOnce()
    {
        _builder
            .WithSolution("Source/Launcher/Hollow.Launcher.csproj", "../Engine/Source/Framework/Root/Straylight.Framework.csproj")
            .WithGameProject("Source/Launcher/Hollow.Launcher.csproj", Runtime)
            .WithEngineProject("Source/Framework/Root/Straylight.Framework.csproj");

        string local = _builder.Write();

        _builder.EngineProjects(local).Should().BeEmpty();
        _builder.ListProjects(local, "/Source/").Should().HaveCount(2);
    }

    [Fact]
    public void LeavesAnUnchangedLocalSolutionAsItIs()
    {
        _builder
            .WithSolution("Source/Launcher/Hollow.Launcher.csproj")
            .WithGameProject("Source/Launcher/Hollow.Launcher.csproj", Runtime)
            .WithEngineProject("Source/Framework/Root/Straylight.Framework.csproj");
        string local = _builder.Write();
        DateTime written = new(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(local, written);

        _builder.Write();

        File.GetLastWriteTimeUtc(local).Should().Be(written, "Visual Studio asks to reload a solution that changes while it is open");
    }

    [Fact]
    public void OpensAnOlderSolutionFileAsItIs()
    {
        string sln = Path.Combine(_builder.GameFolder, "Hollow.sln");
        File.WriteAllText(sln, "");

        string opened = LocalSolution.Write(sln, _builder.EngineFolder);

        opened.Should().Be(sln);
    }
}
