using Straylight.Editor.Core.Setups.Graphs;
using Straylight.Editor.Core.Setups.Live;
using Straylight.Extensions.Gameplay.Character.Feet;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

namespace Straylight.Editor.Core.Tests.Setups.Graphs;

public sealed class SetupGraphViewModelTests
{
    private readonly SetupGraphViewModelTestsBuilder _builder = new();

    [Fact]
    public void ShowsEachNodeWithItsTitleCategoryAndPins()
    {
        SetupGraphViewModel graph = _builder.Build();

        graph.Nodes.Select(static node => node.Title).Should().Equal(
            "FullBody", "UpperBody", "Detail", "Blend by mask", "Additive", "Move.Speed", "Stride warp", "Feet", "Look", "Jiggle", "Impulse", "Output");
        SetupGraphNode layer = graph.Find("Layer")!;
        layer.Category.Should().Be(SetupNodeCategory.Combine);
        layer.Inputs.Select(static pin => pin.Name).Should().Equal("Base", "Layer", "Weight");
        layer.Output!.Name.Should().Be("Pose");
        graph.Find("FullBody")!.Note.Should().Be("scope");
        SetupGraphNode speed = graph.Find("Speed")!;
        speed.Category.Should().Be(SetupNodeCategory.Values);
        speed.Inputs.Should().BeEmpty();
        speed.Output!.Name.Should().Be("Value");
        graph.Find("Output")!.Output.Should().BeNull();
        graph.Find("Output")!.Inputs.Select(static pin => pin.Name).Should().Equal("Pose");
    }

    [Fact]
    public void HidesAnUnwiredWeightOfANodeThatChangesAPose()
    {
        SetupGraphViewModel graph = _builder.Build();

        graph.Find("Stride")!.Inputs.Select(static pin => pin.Name).Should().Equal("Pose", "Speed");
        graph.Find("Feet")!.Inputs.Select(static pin => pin.Name).Should().Equal("Pose");
        graph.Find("Feet")!.Height.Should().Be(SetupGraphNode.HeaderHeight + SetupGraphNode.RowHeight + SetupGraphNode.SummaryHeight);
    }

    [Fact]
    public void WiresEachLinkFromAnOutputToItsPin()
    {
        SetupGraphViewModel graph = _builder.Build();

        graph.Wires.Should().HaveCount(11);
        SetupGraphWire speed = graph.Wires.Single(static wire => wire.From.Id == "Speed");
        speed.Kind.Should().Be(PinKind.Value);
        speed.Start.X.Should().Be(speed.From.X + SetupGraphNode.Width - SetupGraphNode.PinInset);
        speed.End.Should().Be(graph.Find("Stride")!.FindInput("Speed")!.Point);
        graph.Find("Additive")!.FindInput("Weight")!.IsLinked.Should().BeFalse();
        graph.Find("Output")!.FindInput("Pose")!.IsLinked.Should().BeTrue();
    }

    [Fact]
    public void WiresAnOutputToAPinOfItsKindInPlaceOfItsWire()
    {
        SetupGraphViewModel graph = _builder.Build();

        bool wired = graph.Connect(graph.Find("Impulse")!, graph.Find("Output")!, "Pose");

        wired.Should().BeTrue();
        _builder.Setup.Links.Should().ContainSingle(static link => link.To == "Output").Which.From.Should().Be("Impulse");
        graph.Wires.Should().ContainSingle(static wire => wire.To.Id == "Output").Which.From.Id.Should().Be("Impulse");
        _builder.Edits.Should().Be(1);
    }

    [Fact]
    public void RefusesAWireOfTheWrongKindIntoItselfOrRoundALoop()
    {
        SetupGraphViewModel graph = _builder.Build();

        graph.Connect(graph.Find("Speed")!, graph.Find("Feet")!, "Pose").Should().BeFalse();
        graph.Connect(graph.Find("Feet")!, graph.Find("Feet")!, "Pose").Should().BeFalse();
        graph.Connect(graph.Find("Look")!, graph.Find("Stride")!, "Pose").Should().BeFalse();
        graph.Connect(graph.Find("Additive")!, graph.Find("Stride")!, "Speed").Should().BeFalse();
        _builder.Setup.Links.Should().HaveCount(11);
        _builder.Edits.Should().Be(0);
    }

    [Fact]
    public void ShowsAWeightOnceItIsWired()
    {
        SetupGraphViewModel graph = _builder.Build();

        graph.Connect(graph.Find("Speed")!, graph.Find("Feet")!, "Weight");

        graph.Find("Feet")!.Inputs.Select(static pin => pin.Name).Should().Equal("Pose", "Weight");
        graph.Wires.Should().Contain(static wire => wire.To.Id == "Feet" && wire.Input.Name == "Weight");
    }

    [Fact]
    public void AddsANodeOfATypeUnderAFreeIdWhereItIsPut()
    {
        SetupGraphViewModel graph = _builder.Build();

        SetupGraphNode added = graph.AddNode("feet", 100, 200);

        added.Id.Should().Be("Feet2");
        added.Node.Should().BeOfType<FeetNode>();
        (added.X, added.Y).Should().Be((100, 200));
        _builder.Setup.Nodes.Should().Contain(added.Node);
        graph.Selected.Should().Be(added);
        _builder.Edits.Should().Be(1);
    }

    [Fact]
    public void RemovesANodeWithItsWiresButNeverTheOutput()
    {
        SetupGraphViewModel graph = _builder.Build();

        graph.Remove(graph.Find("Stride")!);
        graph.Remove(graph.Find("Output")!);

        graph.Find("Stride").Should().BeNull();
        graph.Find("Output").Should().NotBeNull();
        _builder.Setup.Links.Should().NotContain(static link => link.From == "Stride" || link.To == "Stride");
        graph.Wires.Should().HaveCount(8);
        graph.Find("Feet")!.FindInput("Pose")!.IsLinked.Should().BeFalse();
    }

    [Fact]
    public void SelectsTheNodesInABoxAndMovesThemTogether()
    {
        SetupGraphViewModel graph = _builder.Build();

        graph.SelectIn(-10, -10, 210, 220);
        graph.MoveSelected(30, 10);
        graph.EndMove();

        graph.Nodes.Where(static node => node.IsSelected).Select(static node => node.Id).Should().Equal("FullBody", "UpperBody");
        (graph.Find("UpperBody")!.X, graph.Find("UpperBody")!.Y).Should().Be((30, 150));
        _builder.Edits.Should().Be(1);
    }

    [Fact]
    public void ListsTheNodeTypesByCategoryAndHowManyTheGraphHas()
    {
        SetupGraphViewModel graph = _builder.Build();

        graph.Categories.Select(static chip => (chip.Name, chip.Count)).Should().Equal(
            ("Combine", 6), ("Sample", 4), ("Modify", 13), ("Shape", 4), ("Values", 5));
        graph.Category = SetupNodeCategory.Modify;
        graph.NodeTypes.Select(static type => type.Title).Should().Contain(["Stride warp", "Warp to target", "Feet", "Limb IK"]);
        graph.NodeTypes.Single(static type => type.Title == "Feet").CountText.Should().Be("1 in the graph");
        graph.NodeTypes.Single(static type => type.Title == "Lean").CountText.Should().BeEmpty();
        graph.NodeSearch = "warp";
        graph.NodeTypes.Select(static type => type.Title).Should().Equal(
            "Warp to target", "Stride warp", "Orientation warp", "Slope warp", "Steering warp");
    }

    [Fact]
    public void ShowsTheSelectedNodesValuesItsPinsSourcesAndWhereItRuns()
    {
        SetupGraphViewModel graph = _builder.Build();

        graph.Select(graph.Find("Feet"));

        graph.NodeTitle.Should().Be("Feet");
        graph.NodeCategory.Should().Be("Modify");
        graph.Form!.Fields.Select(static field => field.Label).Should().Contain("Plant Height").And.NotContain(["Id", "X", "Weight", "Mask", "Farthest Lod"]);
        graph.PinSources.Select(static source => (source.Name, source.Source)).Should().Equal(("Weight", SetupPinSource.Constant));
        graph.HasRuns.Should().BeTrue();
        graph.MaskChoices.Should().Equal(SetupGraphViewModel.AllJoints, "UpperBody", "Legs");
        graph.RunsMask.Should().Be(SetupGraphViewModel.AllJoints);
        graph.RunsFarthestLod.Should().Be(1);
        graph.Find("Feet")!.Summary.Should().Be("to LOD 1");
    }

    [Fact]
    public void PicksTheMaskABlendByMaskLaysItsLayerOnFromTheSkeletons()
    {
        SetupGraphViewModel graph = _builder.Build();
        graph.Select(graph.Find("Layer"));

        graph.HasBlendMask.Should().BeTrue();
        graph.BlendMaskChoices.Should().Equal("UpperBody", "Legs");
        graph.BlendMask.Should().Be("UpperBody");
        graph.Form!.Fields.Select(static field => field.Label).Should().NotContain("Mask");
        graph.BlendMask = "Legs";

        ((BlendByMaskNode)graph.Find("Layer")!.Node).Mask.Should().Be("Legs");
        graph.Find("Layer")!.Summary.Should().Be("Legs");
        _builder.Edits.Should().Be(1);
        graph.Select(graph.Find("Feet"));
        graph.HasBlendMask.Should().BeFalse();
    }

    [Fact]
    public void ChangesWhereTheSelectedNodeRuns()
    {
        SetupGraphViewModel graph = _builder.Build();
        graph.Select(graph.Find("Look"));

        graph.RunsMask = "UpperBody";
        graph.RunsFarthestLod = 0;
        graph.RunsSkipOffScreen = true;

        LookNode look = (LookNode)graph.Find("Look")!.Node;
        (look.Mask, look.FarthestLod, look.SkipOffScreen).Should().Be(("UpperBody", 0, true));
        graph.Find("Look")!.Summary.Should().Be("to LOD 0");
        _builder.Edits.Should().Be(3);
        graph.Select(graph.Find("Additive"));
        graph.HasRuns.Should().BeFalse();
    }

    [Fact]
    public void FeedsAPinFromAParameterThroughItsNodeOrAConstant()
    {
        SetupGraphViewModel graph = _builder.Build();
        graph.Select(graph.Find("Feet"));
        SetupPinSource weight = graph.PinSources.Single();

        weight.Choices.Should().Equal(SetupPinSource.Constant, "IK.Feet", "Move.Speed");
        weight.Source = "Move.Speed";
        _builder.Setup.Links.Should().Contain(static link => link.From == "Speed" && link.To == "Feet" && link.Input == "Weight");
        weight.Source = "IK.Feet";
        ParameterNode added = _builder.Setup.Nodes.OfType<ParameterNode>().Single(static node => node.Name == "IK.Feet");
        _builder.Setup.Links.Should().ContainSingle(static link => link.To == "Feet" && link.Input == "Weight").Which.From.Should().Be(added.Id);
        weight.Source = SetupPinSource.Constant;

        _builder.Setup.Links.Should().NotContain(static link => link.To == "Feet" && link.Input == "Weight");
        graph.Find("Feet")!.Inputs.Select(static pin => pin.Name).Should().Equal("Pose");
    }

    [Fact]
    public void LightsWhatRanLiveAndDimsWhatDidNot()
    {
        SetupGraphViewModel graph = _builder.Build();

        graph.ShowLive(SetupGraphViewModelTestsBuilder.CreateFrame());

        graph.Find("Feet")!.IsLive.Should().BeTrue();
        graph.Find("Feet")!.Summary.Should().Be("left locked · to LOD 1");
        graph.Find("Impulse")!.IsIdle.Should().BeTrue("it passed its pose on as it came");
        graph.Find("Impulse")!.Summary.Should().Be("idle");
        graph.Find("Detail")!.IsIdle.Should().BeTrue("it did not run");
        graph.Wires.Single(static wire => wire.To.Id == "Output").IsLit.Should().BeTrue("the pose flowed through the impulse");
        graph.Wires.Single(static wire => wire.From.Id == "Detail").IsLit.Should().BeFalse();
        graph.Find("FullBody")!.Summary.Should().Be("Move · Locomotion_Lantern");
        graph.Find("Output")!.Summary.Should().Be("89 joints · 0.041 ms");
        graph.Wires.Single(static wire => wire.To.Id == "Stride" && wire.Input.Name == "Pose").IsLit.Should().BeTrue();
        graph.ShowLive(null);
        graph.Find("Impulse")!.IsIdle.Should().BeFalse();
        graph.Wires.Should().OnlyContain(static wire => !wire.IsLit);
    }

    [Fact]
    public void ShowsTheSelectedNodesPlaceCostAndReadingsLive()
    {
        SetupGraphViewModel graph = _builder.Build();
        graph.Select(graph.Find("Feet"));

        graph.ShowLive(SetupGraphViewModelTestsBuilder.CreateFrame());

        graph.IsSelectedLive.Should().BeTrue();
        graph.CompiledOrder.Should().Be("7 of 9");
        graph.CompiledWrites.Should().Be("10 joints");
        graph.CompiledCost.Should().Be("0.011 ms");
        graph.LiveReadings.Select(static reading => reading.Name).Should().Equal("Left foot", "Right foot");
    }

    [Fact]
    public void ShowsEachNodesCostInTheCostMode()
    {
        SetupGraphViewModel graph = _builder.Build();
        graph.ShowLive(SetupGraphViewModelTestsBuilder.CreateFrame());

        graph.Mode = SetupGraphMode.Cost;

        graph.Find("Feet")!.Summary.Should().Be("0.011 ms · 10 joints");
        graph.Find("Feet")!.CostShare.Should().BeApproximately(11.0 / 41, 0.001);
        graph.Mode = SetupGraphMode.Lod;
        graph.Find("Feet")!.Summary.Should().Be("LOD 0 to 1");
        graph.Find("Additive")!.Summary.Should().Be("every LOD");
    }

    [Fact]
    public void PinsTheWatchedNodesPoseOnItsWire()
    {
        SetupGraphViewModel graph = _builder.Build();
        List<string?> watched = [];
        graph.WatchedChanged += watched.Add;

        graph.Watch(graph.Find("Additive"));
        graph.ShowLive(SetupGraphViewModelTestsBuilder.CreateFrame());

        graph.Watched!.Title.Should().Be("Additive");
        graph.Watched.Pose!.Joints.Should().HaveCount(2);
        SetupGraphWire wire = graph.Wires.Single(static wire => wire.From.Id == "Additive");
        graph.Watched.Anchor.Should().Be(wire.Middle);
        watched.Should().Equal("Additive");
        graph.Watch(null);
        graph.Watched.Should().BeNull();
        watched.Should().Equal("Additive", null);
    }

    [Fact]
    public void AddsANodeFromTheDockInTheViewWhereNoOtherNodeOrThePinnedPoseStands()
    {
        SetupGraphViewModel graph = _builder.Build();
        graph.SetViewSize(1946, 300);
        graph.Watch(graph.Find("Additive"));

        SetupGraphNode added = graph.AddInView("blendByMask");

        foreach (SetupGraphNode other in graph.Nodes.Where(node => node != added))
        {
            bool overlaps = added.X < other.X + SetupGraphNode.Width && other.X < added.X + SetupGraphNode.Width
                && added.Y < other.Y + other.Height && other.Y < added.Y + added.Height;
            overlaps.Should().BeFalse($"it stands clear of {other.Id}");
        }

        SetupWatchedPose card = graph.Watched!;
        bool covered = added.X < card.X + SetupWatchedPose.Width && card.X < added.X + SetupGraphNode.Width
            && added.Y < card.Y + SetupWatchedPose.Height && card.Y < added.Y + added.Height;
        covered.Should().BeFalse("the pinned pose would hide it");
    }

    [Fact]
    public void AddsANoteToTheCanvas()
    {
        SetupGraphViewModel graph = _builder.Build();

        graph.AddComment(40, 60);

        graph.Comments.Should().ContainSingle();
        _builder.Setup.Comments.Should().ContainSingle().Which.X.Should().Be(40);
        _builder.Edits.Should().Be(1);
    }

    [Fact]
    public void AddsANodeBeforeTheOutputOnTheWireIntoItInOneEdit()
    {
        SetupGraphViewModel graph = _builder.Build();
        SetupGraphNode output = graph.Find("Output")!;
        double outputX = output.X;
        int edits = _builder.Edits;

        SetupGraphNode added = graph.AddBeforeOutput("limbIk", static node => ((LimbIkNode)node).Limb = "Arm.Right");

        ((LimbIkNode)added.Node).Limb.Should().Be("Arm.Right");
        added.X.Should().Be(outputX);
        graph.Find("Output")!.X.Should().BeGreaterThan(outputX + SetupGraphNode.Width);
        _builder.Setup.Links.Should().ContainSingle(link => link.From == "Impulse" && link.To == added.Id && link.Input == "Pose");
        _builder.Setup.Links.Should().ContainSingle(link => link.From == added.Id && link.To == "Output" && link.Input == "Pose");
        _builder.Edits.Should().Be(edits + 1);
        graph.Selected.Should().Be(added);
    }

    [Fact]
    public void MarksTheNodesTheCheckFindsAProblemWithAndKeepsThemMarkedOnReload()
    {
        SetupGraphViewModel graph = _builder.Build();

        graph.MarkProblems(static node => node is JiggleNode ? "No chain Tail" : "");
        graph.Reload();

        graph.Find("Jiggle")!.Problem.Should().Be("No chain Tail");
        graph.Find("Jiggle")!.HasProblem.Should().BeTrue();
        graph.Find("Look")!.HasProblem.Should().BeFalse();
    }

    [Fact]
    public void TellsOfEachEditAndReload()
    {
        SetupGraphViewModel graph = _builder.Build();
        int told = 0;
        graph.Changed += () => told++;

        graph.AddNode("look", 0, 0);
        graph.Reload();

        told.Should().Be(2);
    }

    [Fact]
    public void LightsTheNodesTheLightFallsOnAndKeepsItOnReload()
    {
        SetupGraphViewModel graph = _builder.Build();

        graph.LightNodes(static node => node is JiggleNode);
        graph.Reload();

        graph.Find("Jiggle")!.IsLit.Should().BeTrue();
        graph.Find("Look")!.IsLit.Should().BeFalse();
    }

    [Fact]
    public void TheNodeUnderThePointerIsHovered()
    {
        SetupGraphViewModel graph = _builder.Build();
        SetupGraphNode look = graph.Find("Look")!;

        graph.Hover(look.X + 4, look.Y + 4);
        SetupGraphNode? hovered = graph.Hovered;
        graph.Hover(-100000, -100000);

        hovered.Should().BeSameAs(look);
        graph.Hovered.Should().BeNull();
    }
}
