using FlickerVoid.Architecture.Tests.Layers;

namespace FlickerVoid.Architecture.Tests;

public sealed class RepositoryLayersTests
{
    private readonly RepositoryLayersTestsBuilder _builder = new();

    [Fact]
    public void EveryProjectIsPlacedAndEveryReferencePointsDown()
    {
        IReadOnlyList<LayerProblem> problems = _builder.Check();

        IEnumerable<string> messages = problems.Select(problem => problem.Message);
        messages.Should().BeEmpty("Docs/Layers.md says what each layer may use");
    }
}
