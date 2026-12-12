namespace FlickerVoid.Architecture.Tests.Layers;

public sealed class LayerCheckTests
{
    private const string Runtime = "Source/Engine/Runtime/FlickerVoid.Engine.Runtime.csproj";
    private const string Rendering = "Source/Engine/Rendering/FlickerVoid.Engine.Rendering.csproj";
    private const string Interaction = "Source/Engine/Interaction/FlickerVoid.Engine.Interaction.csproj";
    private const string Props = "Source/Engine/Props/FlickerVoid.Engine.Props.csproj";
    private const string Inventory = "Source/Engine/Inventory/FlickerVoid.Engine.Inventory.csproj";
    private const string Buildings = "Source/Engine/Buildings/FlickerVoid.Engine.Buildings.csproj";
    private const string Builder = "Source/Tools/Builder/FlickerVoid.Tools.Builder.csproj";
    private const string EditorCore = "Source/Editor/Core/FlickerVoid.Editor.Core.csproj";
    private const string Sample = "Samples/Crowd/FlickerVoid.Samples.Crowd.csproj";

    private readonly LayerCheckTestsBuilder _builder = new LayerCheckTestsBuilder()
        .WithKit("Objects")
        .WithKit("Protagonist", "Objects")
        .WithKit("Environment", "Objects")
        .WithProject(Runtime, "foundation")
        .WithProject(Rendering, "core")
        .WithProject(Interaction, "kit", "Objects")
        .WithProject(Props, "kit", "Objects")
        .WithProject(Inventory, "kit", "Protagonist")
        .WithProject(Buildings, "kit", "Environment")
        .WithProject(Builder, "tools")
        .WithProject(EditorCore, "editor")
        .WithProject(Sample, "program");

    [Fact]
    public void AllowsReferencesDownTheLayers()
    {
        _builder
            .WithReference(Rendering, Runtime)
            .WithReference(Interaction, Rendering)
            .WithReference(Builder, Rendering)
            .WithReference(EditorCore, Builder)
            .WithReference(Sample, Interaction);

        _builder.Check().Should().BeEmpty();
    }

    [Fact]
    public void ReportsAReferenceThatPointsUp()
    {
        _builder
            .WithReference(Runtime, Rendering)
            .WithReference(Rendering, Interaction)
            .WithReference(EditorCore, Props);

        IReadOnlyList<LayerProblem> problems = _builder.Check();

        problems.Should().HaveCount(3);
        problems.Should().OnlyContain(problem => problem.Kind == LayerProblemKind.Upward);
        problems.Select(problem => (problem.Project, problem.Reference)).Should().BeEquivalentTo(
            [(Runtime, Rendering), (Rendering, Interaction), (EditorCore, Props)]);
    }

    [Fact]
    public void LetsAKitUseItsOwnKitAndTheKitsItDeclares()
    {
        _builder
            .WithReference(Props, Interaction)
            .WithReference(Inventory, Interaction)
            .WithReference(Buildings, Interaction);

        _builder.Check().Should().BeEmpty();
    }

    [Fact]
    public void ReportsAKitUsingAKitItDoesNotDeclare()
    {
        _builder
            .WithReference(Interaction, Inventory)
            .WithReference(Inventory, Buildings);

        IReadOnlyList<LayerProblem> problems = _builder.Check();

        problems.Should().HaveCount(2);
        problems.Should().OnlyContain(problem => problem.Kind == LayerProblemKind.UndeclaredKit);
    }

    [Fact]
    public void ReportsKitsThatNeedEachOtherInACircle()
    {
        _builder
            .WithKit("Narrative", "Protagonist")
            .WithKit("Objects", "Narrative");

        LayerProblem problem = _builder.Check().Should().ContainSingle().Subject;

        problem.Kind.Should().Be(LayerProblemKind.KitNeeds);
        problem.Message.Should().Contain("Objects, Narrative, Protagonist");
    }

    [Fact]
    public void ReportsAKitThatNeedsAKitTheMapDoesNotDefine()
    {
        _builder.WithKit("Society", "Objects", "Places");

        LayerProblem problem = _builder.Check().Should().ContainSingle().Subject;

        problem.Kind.Should().Be(LayerProblemKind.KitNeeds);
        problem.Project.Should().Be("Society");
        problem.Reference.Should().Be("Places");
    }

    [Fact]
    public void PassesAKnownCrossingAndReportsOneThatIsGone()
    {
        _builder
            .WithReference(EditorCore, Props)
            .WithKnown(EditorCore, Props)
            .WithKnown(EditorCore, Buildings);

        IReadOnlyList<LayerProblem> problems = _builder.Check();

        LayerProblem problem = problems.Should().ContainSingle().Subject;
        problem.Kind.Should().Be(LayerProblemKind.StaleKnown);
        problem.Project.Should().Be(EditorCore);
        problem.Reference.Should().Be(Buildings);
    }

    [Fact]
    public void ReportsAKnownCrossingThatIsAllowedAnyway()
    {
        _builder
            .WithReference(Rendering, Runtime)
            .WithKnown(Rendering, Runtime);

        LayerProblem problem = _builder.Check().Should().ContainSingle().Subject;

        problem.Kind.Should().Be(LayerProblemKind.StaleKnown);
    }

    [Fact]
    public void ReportsProjectsTheMapDoesNotPlaceAndPlacesNoSolutionHas()
    {
        const string Unplaced = "Source/Engine/Weather/FlickerVoid.Engine.Weather.csproj";
        const string Removed = "Source/Engine/Old/FlickerVoid.Engine.Old.csproj";
        _builder
            .WithUnplaced(Unplaced)
            .WithPlaceOnly(Removed, "core")
            .WithReference(Rendering, Unplaced);

        IReadOnlyList<LayerProblem> problems = _builder.Check();

        problems.Should().ContainSingle(problem => problem.Kind == LayerProblemKind.Unplaced && problem.Project == Unplaced);
        problems.Should().ContainSingle(problem => problem.Kind == LayerProblemKind.Missing && problem.Project == Removed);
        problems.Should().HaveCount(2);
    }

    [Fact]
    public void ReportsAPlaceOnALayerOrKitThatDoesNotExist()
    {
        const string Odd = "Source/Engine/Odd/FlickerVoid.Engine.Odd.csproj";
        const string Lost = "Source/Engine/Lost/FlickerVoid.Engine.Lost.csproj";
        const string Loose = "Source/Engine/Loose/FlickerVoid.Engine.Loose.csproj";
        _builder
            .WithProject(Odd, "middleware")
            .WithProject(Lost, "kit", "Weapons")
            .WithProject(Loose, "kit");

        IReadOnlyList<LayerProblem> problems = _builder.Check();

        problems.Should().HaveCount(3);
        problems.Should().OnlyContain(problem => problem.Kind == LayerProblemKind.BadPlace);
    }

    [Fact]
    public void PlacesATestWithTheProjectItTestsAndLetsItUseTools()
    {
        const string InteractionTests = "Tests/Engine/Interaction/FlickerVoid.Engine.Interaction.Tests.csproj";
        const string RenderingTests = "Tests/Engine/Rendering/FlickerVoid.Engine.Rendering.Tests.csproj";
        _builder
            .WithUnplaced(InteractionTests)
            .WithUnplaced(RenderingTests)
            .WithReference(InteractionTests, Interaction)
            .WithReference(InteractionTests, Props)
            .WithReference(InteractionTests, Builder)
            .WithReference(RenderingTests, Rendering)
            .WithReference(RenderingTests, Builder)
            .WithReference(InteractionTests, Inventory)
            .WithReference(RenderingTests, Props);

        IReadOnlyList<LayerProblem> problems = _builder.Check();

        problems.Should().HaveCount(2);
        problems.Should().ContainSingle(problem => problem.Kind == LayerProblemKind.UndeclaredKit && problem.Project == InteractionTests);
        problems.Should().ContainSingle(problem => problem.Kind == LayerProblemKind.Upward && problem.Project == RenderingTests);
    }

    [Fact]
    public void ReportsATestOfAProjectTheMapDoesNotPlace()
    {
        const string WeatherTests = "Tests/Engine/Weather/FlickerVoid.Engine.Weather.Tests.csproj";
        _builder.WithUnplaced(WeatherTests);

        LayerProblem problem = _builder.Check().Should().ContainSingle().Subject;

        problem.Kind.Should().Be(LayerProblemKind.Unplaced);
        problem.Project.Should().Be(WeatherTests);
    }
}
