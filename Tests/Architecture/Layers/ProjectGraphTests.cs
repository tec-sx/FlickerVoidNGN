namespace FlickerVoid.Architecture.Tests.Layers;

public sealed class ProjectGraphTests : IDisposable
{
    private readonly ProjectGraphTestsBuilder _builder = new();

    [Fact]
    public void ReadsTheProjectsOfTheSolutionsAndTheirReferencesFromTheRepositoryRoot()
    {
        _builder
            .WithFile("Engine.slnx", """
                <Solution>
                  <Folder Name="/Core/">
                    <Project Path="Source/Engine/Rendering/Rendering.csproj" />
                  </Folder>
                  <Project Path="Source/Engine/Runtime/Runtime.csproj" />
                </Solution>
                """)
            .WithFile("Samples/Samples.slnx", """
                <Solution>
                  <Project Path="../Source/Engine/Runtime/Runtime.csproj" />
                  <Project Path="Crowd/Crowd.csproj" />
                </Solution>
                """)
            .WithProject("Source/Engine/Runtime/Runtime.csproj")
            .WithProject("Source/Engine/Rendering/Rendering.csproj", "../Runtime/Runtime.csproj")
            .WithProject("Samples/Crowd/Crowd.csproj", @"..\..\Source\Engine\Rendering\Rendering.csproj", "../../Source/Engine/Runtime/Runtime.csproj");

        ProjectGraph graph = _builder.Read("Engine.slnx", "Samples/Samples.slnx");

        graph.Projects.Should().BeEquivalentTo(
            "Source/Engine/Runtime/Runtime.csproj",
            "Source/Engine/Rendering/Rendering.csproj",
            "Samples/Crowd/Crowd.csproj");
        graph.GetReferences("Source/Engine/Runtime/Runtime.csproj").Should().BeEmpty();
        graph.GetReferences("Source/Engine/Rendering/Rendering.csproj").Should().Equal("Source/Engine/Runtime/Runtime.csproj");
        graph.GetReferences("Samples/Crowd/Crowd.csproj").Should().BeEquivalentTo(
            "Source/Engine/Rendering/Rendering.csproj",
            "Source/Engine/Runtime/Runtime.csproj");
    }

    [Fact]
    public void RefusesAReferenceItCannotResolveWithoutMsBuild()
    {
        _builder
            .WithFile("Engine.slnx", """<Solution><Project Path="Game/Game.csproj" /></Solution>""")
            .WithProject("Game/Game.csproj", "$(FlickerVoidEngine)Source/Engine/Runtime/Runtime.csproj");

        Action read = () => _builder.Read("Engine.slnx");

        read.Should().Throw<InvalidDataException>().WithMessage("*Game/Game.csproj*$(FlickerVoidEngine)*");
    }

    public void Dispose()
    {
        _builder.Dispose();
    }
}
