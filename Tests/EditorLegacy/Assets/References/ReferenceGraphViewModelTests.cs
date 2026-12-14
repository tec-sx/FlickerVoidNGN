using FlickerVoid.EditorLegacy.Assets.References;

namespace FlickerVoid.EditorLegacy.Assets.Tests.References;

public sealed class ReferenceGraphViewModelTests : IDisposable
{
    private readonly ReferenceGraphViewModelTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void PutsTheFileInTheMiddleWhatUsesItLeftAndWhatItUsesRight()
    {
        _builder
            .WithScene("Scenes/Town.fvscene", "Errands/Sweep.fvdata")
            .WithErrand("Errands/Sweep.fvdata", "Errand.Sweep", next: "Errand.Dust")
            .WithErrand("Errands/Dust.fvdata", "Errand.Dust");

        ReferenceGraphViewModel graph = _builder.Build("Errands/Sweep.fvdata");

        ReferenceNodeViewModel middle = Node(graph, "Errands/Sweep.fvdata");
        ReferenceNodeViewModel town = Node(graph, "Scenes/Town.fvscene");
        ReferenceNodeViewModel dust = Node(graph, "Errands/Dust.fvdata");
        middle.IsFocus.Should().BeTrue();
        middle.Line.Should().Be("Errand.Sweep");
        middle.Kind.Should().Be("Errand");
        town.Column.Should().Be(-1);
        town.X.Should().BeLessThan(middle.X - town.Width);
        dust.Column.Should().Be(1);
        dust.X.Should().BeGreaterThan(middle.X + middle.Width);
        graph.Links.Select(link => (link.From.Name, link.To.Name, link.Kind, link.Label)).Should().BeEquivalentTo([
            ("Town", "Sweep", ContentLinkKind.Path, "Sign 0 › errand"),
            ("Sweep", "Dust", ContentLinkKind.Id, "Errand.Dust")]);
        graph.Selected.Should().Be(middle);
        graph.Title.Should().Be("Sweep");
    }

    [Fact]
    public void FramesEveryCardAtMostAtFullSize()
    {
        _builder
            .WithScene("Scenes/Town.fvscene", "Errands/Sweep.fvdata")
            .WithErrand("Errands/Sweep.fvdata", "Errand.Sweep", next: "Errand.Dust")
            .WithErrand("Errands/Dust.fvdata", "Errand.Dust");
        ReferenceGraphViewModel graph = _builder.Build("Errands/Sweep.fvdata");

        graph.Frame(4000, 3000);

        graph.View.Zoom.Should().Be(1);
        ReferenceNodeViewModel town = Node(graph, "Scenes/Town.fvscene");
        ReferenceNodeViewModel dust = Node(graph, "Errands/Dust.fvdata");
        double left = graph.View.ToScreen(town.X, town.Y).X;
        double right = graph.View.ToScreen(dust.X + dust.Width, dust.Y).X;
        (left + right).Should().BeApproximately(4000, 0.01, "the cards stand in the middle");
    }

    [Fact]
    public void WalksOutToTheDepthsAndKeepsWiresRunningOutward()
    {
        // Town names Sweep and Dust; Sweep names Dust too, so Dust stands past Sweep once two steps show.
        _builder
            .WithScene("Scenes/Town.fvscene", "Errands/Sweep.fvdata", "Errands/Dust.fvdata")
            .WithErrand("Errands/Sweep.fvdata", "Errand.Sweep", next: "Errand.Dust")
            .WithErrand("Errands/Dust.fvdata", "Errand.Dust", scene: "Scenes/Cellar.fvscene")
            .WithScene("Scenes/Cellar.fvscene");

        ReferenceGraphViewModel graph = _builder.Build("Scenes/Town.fvscene");

        Node(graph, "Errands/Dust.fvdata").Column.Should().Be(1);
        graph.Nodes.Should().NotContain(node => node.Path == "Scenes/Cellar.fvscene");

        graph.ShowMoreUses();

        graph.UsesDepth.Should().Be(2);
        Node(graph, "Errands/Dust.fvdata").Column.Should().Be(2);
        Node(graph, "Scenes/Cellar.fvscene").Column.Should().Be(3, "the dust errand names it, and stands two columns out");
        graph.Links.Should().OnlyContain(link => link.To.X > link.From.X);
        graph.UsesCount.Should().Be(3);
    }

    [Fact]
    public void GroupsAColumnOfManyFilesByCategoryOpenWhenSmall()
    {
        string[] errands = [.. Enumerable.Range(0, 13).Select(index => $"Errands/E{index:00}.fvdata")];
        _builder.WithScene("Scenes/Town.fvscene", [.. errands, "Scenes/Cellar.fvscene", "Scenes/Attic.fvscene"]);
        foreach (string errand in errands)
        {
            _builder.WithErrand(errand, $"Errand.{Path.GetFileNameWithoutExtension(errand)}");
        }

        _builder.WithScene("Scenes/Cellar.fvscene").WithScene("Scenes/Attic.fvscene");

        ReferenceGraphViewModel graph = _builder.Build("Scenes/Town.fvscene");

        ReferenceNodeViewModel scenes = graph.Nodes.Single(node => node.Name == "Scenes");
        ReferenceNodeViewModel data = graph.Nodes.Single(node => node.Name == "Data");
        scenes.IsGroup.Should().BeTrue();
        scenes.ShowsRows.Should().BeTrue();
        scenes.Rows.Select(row => row.Name).Should().Equal("Attic", "Cellar");
        data.ShowsChips.Should().BeTrue();
        data.Chips.Should().Equal(new ReferenceChip(AssetTypes.Data, "Errand", 13));
        data.Kind.Should().Be("13");
        graph.Links.Should().OnlyContain(link => link.To.IsGroup && link.Label.Length == 0);

        graph.ToggleGroup(data);

        graph.Nodes.Single(node => node.Name == "Data").ShowsRows.Should().BeTrue();
    }

    [Fact]
    public void HidesNamesByIdCodeTheEnginesFilesAndOtherCategoriesOnRequest()
    {
        _builder
            .WithScene("Scenes/Town.fvscene", "Errands/Sweep.fvdata", "Engine/Rendering/Materials/Wood.fvmat")
            .WithErrand("Errands/Sweep.fvdata", "Errand.Sweep", next: "Errand.Dust")
            .WithErrand("Errands/Dust.fvdata", "Errand.Dust", scene: "Scenes/Town.fvscene")
            .WithCode("Flow.cs", "const string Start = \"Scenes/Town.fvscene\";");

        ReferenceGraphViewModel graph = _builder.Build("Scenes/Town.fvscene");

        graph.Nodes.Select(node => node.Name).Should().BeEquivalentTo(["Town", "Dust", "Flow.cs", "Sweep"]);

        graph.ShowsEngine = true;
        graph.Nodes.Should().Contain(node => node.Name == "Wood" && node.IsMissing);

        graph.ShowsCode = false;
        graph.Nodes.Should().NotContain(node => node.Name == "Flow.cs");

        graph.ShowMoreUsedBy();
        graph.ShowsIds = false;
        graph.Nodes.Should().NotContain(node => node.Name == "Sweep" && node.Side == ReferenceSide.UsedBy);

        graph.Filter = AssetTypes.Filters.Single(filter => filter.Label == "Scenes");
        graph.Nodes.Should().OnlyContain(node => node.Type == AssetTypes.Scene);
    }

    [Fact]
    public void PutsAFileInTheMiddleAndGoesBackAndForward()
    {
        _builder
            .WithScene("Scenes/Town.fvscene", "Errands/Sweep.fvdata")
            .WithErrand("Errands/Sweep.fvdata", "Errand.Sweep");
        ReferenceGraphViewModel graph = _builder.Build("Scenes/Town.fvscene");

        graph.Center("Errands/Sweep.fvdata");

        graph.Focus.Should().Be("Errands/Sweep.fvdata");
        graph.CanGoBack.Should().BeTrue();

        graph.Back();

        graph.Focus.Should().Be("Scenes/Town.fvscene");
        graph.CanGoForward.Should().BeTrue();

        graph.Forward();

        graph.Focus.Should().Be("Errands/Sweep.fvdata");
        graph.CanGoForward.Should().BeFalse();
    }

    [Fact]
    public void DescribesTheSelectedFileAndGroup()
    {
        _builder
            .WithScene("Scenes/Town.fvscene", "Errands/Sweep.fvdata", "Errands/Sweep.fvdata")
            .WithErrand("Errands/Sweep.fvdata", "Errand.Sweep", scene: "Scenes/Cellar.fvscene")
            .WithScene("Scenes/Cellar.fvscene");
        ReferenceGraphViewModel graph = _builder.Build("Errands/Sweep.fvdata");

        graph.SelectedId.Should().Be("Errand.Sweep");
        graph.SelectedFolder.Should().Be("Errands");
        graph.SelectedNote.Should().Be("Errand · Errands/Sweep.fvdata");
        graph.SelectedSize.Should().EndWith(" B");
        graph.NamedBy.Select(entry => (entry.Name, entry.Where)).Should().Equal(("Town", "Sign 0 › signpost › errand"), ("Town", "Sign 1 › signpost › errand"));
        graph.Names.Select(entry => (entry.Name, entry.Where)).Should().Equal(("Cellar", "scene"));
        graph.Links.Single(link => link.To.IsFocus).Label.Should().Be("Sign 0 › errand · 2");

        graph.Select(Node(graph, "Scenes/Town.fvscene"));

        graph.IsFileSelected.Should().BeTrue();
        graph.SelectedId.Should().BeEmpty();
    }

    [Fact]
    public void FindsCardsByName()
    {
        _builder
            .WithScene("Scenes/Town.fvscene", "Errands/Sweep.fvdata", "Errands/Dust.fvdata")
            .WithErrand("Errands/Sweep.fvdata", "Errand.Sweep")
            .WithErrand("Errands/Dust.fvdata", "Errand.Dust");
        ReferenceGraphViewModel graph = _builder.Build("Scenes/Town.fvscene");

        graph.Find("us")!.Name.Should().Be("Dust");
        graph.Find("w")!.Name.Should().Be("Sweep");
        graph.Find("w")!.Name.Should().Be("Town");
        graph.Find("nothing").Should().BeNull();
    }

    private static ReferenceNodeViewModel Node(ReferenceGraphViewModel graph, string path) => graph.Nodes.Single(node => node.Path == path);
}
