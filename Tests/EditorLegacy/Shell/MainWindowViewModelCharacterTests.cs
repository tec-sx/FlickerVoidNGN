using System.Numerics;
using System.Text.Json.Nodes;

using Arch.Core;

using FlickerVoid.EditorLegacy.Assets;
using FlickerVoid.EditorLegacy.Assets.Characters;
using FlickerVoid.EditorLegacy.Core.Cameras;
using FlickerVoid.EditorLegacy.Core.Characters;
using FlickerVoid.EditorLegacy.Core.Setups;
using FlickerVoid.EditorLegacy.Core.Setups.Graphs;
using FlickerVoid.EditorLegacy.Viewports;
using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;

namespace FlickerVoid.EditorLegacy.Tests;

/// <summary>The Character Tool in the editor's window: what undo, redo and save act on among the files it shows.</summary>
public sealed class MainWindowViewModelCharacterTests : IDisposable
{
    private const string Hero = "Characters/Hero.fvcharacter";
    private const string Move = "Animations/Hero/Move.fvblend";
    private const string Setup = "Animations/Hero/Hero.fvanim";
    private const int Width = 800;
    private const int Height = 600;

    private readonly MainWindowViewModelTestsBuilder _builder = new();

    public MainWindowViewModelCharacterTests()
    {
        _builder.WriteFile(Hero, """{ "$format": 1, "jiggle": { "Ears": { "joints": [] }, "Tail": { "joints": [] } } }""");
        _builder.WriteFile(Move, """{ "examples": [] }""");
        _builder.WriteFile("Animations/Hero/Walk.fvclip", """{ "source": "Characters/Hero.glb#Walk", "loop": true }""");
        _builder.WriteFile(Setup, """
            { "machines": { "Body": { "entry": "Idle", "states": { "Idle": { "x": 0, "y": 0 } } } },
              "nodes": [ { "$type": "look", "id": "Look", "x": 0, "y": 0 }, { "$type": "jiggle", "id": "Tail", "x": 250, "y": 0, "chain": "Tail" } ] }
            """);
        _builder.OpenInBrowser(Hero, AssetTypes.Character);
    }

    private MainWindowViewModel ViewModel => _builder.ViewModel;

    private CharacterToolViewModel Tool => ViewModel.Character!;

    [Fact]
    public void CtrlZFollowsTheFileLastEditedAndCtrlSSavesEveryFileEdited()
    {
        Tool.Document.Edit(static json => json["skinning"] = new JsonObject { ["maxWeights"] = 8 });
        Tool.Explorer.Selected = Tool.Explorer.Items.Single(static item => item.Name == "Move");
        Tool.BlendSpace!.AddExample("Animations/Hero/Walk.fvclip", new Vector2(1, 0));
        bool edited = ViewModel.IsCreatorUnsaved;
        string undoing = ViewModel.UndoTip;

        ViewModel.Undo();
        ViewModel.Viewport.Save();

        edited.Should().BeTrue("the breadcrumb's dot shows an edit of any file the tool shows");
        undoing.Should().Contain("Edit Move", "Ctrl+Z undoes the blend space's edit, the last made, not the character's");
        _builder.ReadFile(Move).Should().NotContain("Walk.fvclip");
        _builder.ReadFile(Hero).Should().Contain("maxWeights", "Ctrl+S saves the character's file with the rest");
        ViewModel.IsCreatorUnsaved.Should().BeFalse();
    }

    [Fact]
    public void ADoubleClickBesideTheCharacterKeepsTheCharacterTool()
    {
        _builder.DoubleClickSky();

        ViewModel.Viewport.IsCharacter.Should().BeTrue("only Escape or the breadcrumb leaves the Character Tool");
        ViewModel.Character.Should().NotBeNull();
    }

    [Fact]
    public void ANodeOfTheSetupsGraphOpensTheCharactersSectionItReads()
    {
        Tool.Explorer.Selected = Tool.Explorer.Items.Single(static item => item.Name == "Hero");
        SetupEditorViewModel setup = ViewModel.CharacterSetup!;
        SetupGraphNode look = setup.Graph.Nodes.Single(static node => node.Id == "Look");
        SetupGraphNode tail = setup.Graph.Nodes.Single(static node => node.Id == "Tail");

        setup.Graph.Select(look);
        CharacterCategory? afterLook = Tool.Category;
        int tab = ViewModel.SideTab;
        setup.Graph.Select(tail);

        afterLook.Should().Be(CharacterCategory.Ik);
        tab.Should().Be(MainWindowViewModel.CharacterTab);
        Tool.Category.Should().Be(CharacterCategory.Jiggle);
        Tool.Jiggle.Selected!.Name.Should().Be("Tail", "the node's chain is the one shown");
    }

    [Fact]
    public void TheCharactersSectionsNameTheSetupsNodesAndAddTheOnesItHasNot()
    {
        Tool.Explorer.Selected = Tool.Explorer.Items.Single(static item => item.Name == "Hero");
        SetupGraphViewModel graph = ViewModel.CharacterSetup!.Graph;
        string[] chains = [.. Tool.Nodes.Chains.Links.Select(static link => link.Id)];
        bool feetUnused = Tool.Nodes.Feet.IsUnused;

        Tool.Nodes.Look.ChooseCommand.Execute(Tool.Nodes.Look.Links[0]);
        string? chosen = graph.Selected?.Id;
        Tool.Nodes.Feet.AddCommand.Execute(null);

        chains.Should().Equal("Tail");
        feetUnused.Should().BeTrue();
        chosen.Should().Be("Look");
        SetupGraphNode feet = graph.Nodes.Single(static node => node.Node is FeetNode);
        feet.Problem.Should().Be("No feet", "the hero names no feet yet");
        Tool.Nodes.Feet.IsUnused.Should().BeFalse();
        Tool.Category.Should().Be(CharacterCategory.Ik, "the added node is chosen and opens its section");
        ViewModel.CharacterSetup!.Graph.Should().BeSameAs(graph, "an edit keeps the editor it was made in");
        graph.Selected.Should().BeSameAs(feet);
    }

    [Fact]
    public void UndoingANodeAddedFromASectionShowsTheSetupAsItWasOnTheSamePage()
    {
        Tool.Explorer.Selected = Tool.Explorer.Items.Single(static item => item.Name == "Hero");
        ViewModel.CharacterSetup!.View = SetupView.PoseGraph;
        ViewModel.CharacterSetup.Graph.View.Pan(80, 30);
        Tool.Nodes.Feet.AddCommand.Execute(null);
        int side = ViewModel.SideTab;

        ViewModel.Undo();

        SetupEditorViewModel shown = ViewModel.CharacterSetup!;
        shown.Graph.Nodes.Should().NotContain(static node => node.Node is FeetNode);
        shown.View.Should().Be(SetupView.PoseGraph);
        shown.Graph.View.OffsetX.Should().Be(80);
        ViewModel.SideTab.Should().Be(side, "the undo keeps the side's tab");
        Tool.Nodes.Feet.IsUnused.Should().BeTrue();
    }

    [Fact]
    public void ANodeUnderThePointerLightsItselfAndTheSectionAndChainItReads()
    {
        Tool.Explorer.Selected = Tool.Explorer.Items.Single(static item => item.Name == "Hero");
        SetupGraphViewModel graph = ViewModel.CharacterSetup!.Graph;
        SetupGraphNode tail = graph.Find("Tail")!;

        graph.Hover(tail.X + 4, tail.Y + 4);
        CharacterLight? lit = Tool.Nodes.Lit;
        bool chains = Tool.Nodes.Chains.IsLit;
        bool look = graph.Find("Look")!.IsLit;
        bool self = tail.IsLit;
        graph.Unhover();

        lit.Should().Be(new CharacterLight(CharacterSetupSection.Chains, ["Tail"]));
        chains.Should().BeTrue();
        self.Should().BeTrue();
        look.Should().BeFalse();
        Tool.Nodes.Lit.Should().BeNull();
        tail.IsLit.Should().BeFalse();
    }

    [Fact]
    public void ASectionUnderThePointerLightsTheNodesReadingIt()
    {
        Tool.Explorer.Selected = Tool.Explorer.Items.Single(static item => item.Name == "Hero");
        SetupGraphViewModel graph = ViewModel.CharacterSetup!.Graph;

        Tool.Nodes.Light(new CharacterLight(CharacterSetupSection.Look, []));

        graph.Find("Look")!.IsLit.Should().BeTrue();
        graph.Find("Tail")!.IsLit.Should().BeFalse();
    }

    [Fact]
    public void ANodeNamingAChainTheCharacterLosesIsMarkedUntilTheSetupGoes()
    {
        Tool.Explorer.Selected = Tool.Explorer.Items.Single(static item => item.Name == "Hero");
        SetupGraphViewModel graph = ViewModel.CharacterSetup!.Graph;
        bool before = graph.Find("Tail")!.HasProblem;

        Tool.Document.Edit(static json => json["jiggle"]!.AsObject().Remove("Tail"));
        string marked = graph.Find("Tail")!.Problem;
        bool linked = Tool.Nodes.Chains.Links.Single().HasProblem;
        Tool.Explorer.Selected = Tool.Explorer.Items.Single(static item => item.Name == "Walk");

        before.Should().BeFalse();
        marked.Should().Be("No chain Tail");
        linked.Should().BeTrue();
        Tool.Nodes.HasSetup.Should().BeFalse();
        Tool.Nodes.Chains.IsUnused.Should().BeFalse("with no setup beside the tool no section is unused");
    }

    [Fact]
    public void ASetupChosenInTheExplorerPlaysOnTheCharacterBesideItsMachineUntilAClipIsChosen()
    {
        Tool.Explorer.Selected = Tool.Explorer.Items.Single(static item => item.Name == "Hero");
        SetupEditorViewModel? shown = ViewModel.CharacterSetup;
        Entity body = ViewModel.Viewport.Creator!.Root;
        World world = ViewModel.Viewport.Scene.Game.World;
        string played = world.Get<Animator>(body).Setup;
        bool tab = ViewModel.ShowsSetup;

        Tool.Explorer.Selected = Tool.Explorer.Items.Single(static item => item.Name == "Walk");

        shown!.Path.Should().Be(Setup);
        shown.Live.Characters.Should().ContainSingle("the character the tool makes is the one live character");
        shown.ShowsPreview.Should().BeFalse("the character beside it shows its pose");
        shown.Live.IsLive.Should().BeFalse("the explorer moved on, so the editor let the character go");
        played.Should().Be(Setup);
        tab.Should().BeTrue();
        ViewModel.CharacterSetup.Should().BeNull();
        ViewModel.ShowsSetup.Should().BeFalse();
        world.TryGet(body, out Animator after);
        after.Setup.Should().NotBe(Setup, "the clip plays its take, not the setup");
    }

    [Fact]
    public void UndoingTheCharactersEditShowsItsFileAsBefore()
    {
        Tool.Document.Edit(static json => json["skinning"] = new JsonObject { ["maxWeights"] = 2 });
        int edited = Tool.Document.File.Skinning.MaxWeights;

        ViewModel.Undo();

        edited.Should().Be(2);
        Tool.Document.File.Skinning.MaxWeights.Should().NotBe(2);
        _builder.Scene.IsUnsaved.Should().BeFalse("the Character Tool never edits the level");
    }

    [Fact]
    public void TheViewMovesTheCharacterBesideTheBlendSpacesGraphAsWideAsItIs()
    {
        ViewportViewModel viewport = ViewModel.Viewport;
        Vector3 looked = viewport.Camera.Pivot;
        viewport.GraphWidth = Width / 2f;

        Tool.Explorer.Selected = Tool.Explorer.Items.Single(static item => item.Name == "Move");
        viewport.UpdateBuilding(0, Width, Height, 1);
        Vector2 beside = viewport.Camera.Project(looked, Width, Height);
        Tool.Explorer.Selected = Tool.Explorer.Items.Single(static item => item.Name == "Walk");
        viewport.UpdateBuilding(0, Width, Height, 1);
        Vector2 back = viewport.Camera.Project(looked, Width, Height);

        beside.X.Should().BeApproximately(Width * 3 / 4f, 0.5f, "the graph covers the left half, so the middle of the right is half its width over");
        back.X.Should().BeApproximately(Width / 2f, 0.5f);
    }

    [Fact]
    public void FramingBesideTheBlendSpacesGraphFitsTheCharacterInTheRestOfTheView()
    {
        ViewportViewModel viewport = ViewModel.Viewport;
        viewport.UpdateBuilding(0, Width, Height, 1);
        viewport.KeyPressed(ViewportKey.F, ViewportButtons.None);
        float whole = viewport.Camera.PivotDistance;
        viewport.GraphWidth = Width * 3 / 4f;
        Tool.Explorer.Selected = Tool.Explorer.Items.Single(static item => item.Name == "Move");
        viewport.UpdateBuilding(0, Width, Height, 1);

        viewport.KeyPressed(ViewportKey.F, ViewportButtons.None);
        viewport.UpdateBuilding(0, Width, Height, 1);
        Vector2 framed = viewport.Camera.Project(viewport.Camera.Pivot, Width, Height);

        framed.X.Should().BeApproximately(Width * 7 / 8f, 0.5f, "the graph covers three quarters, so the rest's middle is at seven eighths");
        framed.Y.Should().BeApproximately(Height / 2f, 0.5f);
        viewport.Camera.PivotDistance.Should().BeGreaterThan(whole, "the character must fit across the quarter left beside the graph");
    }

    [Fact]
    public void ResizingKeepsTheCharacterInTheMiddleOfTheRestOfTheView()
    {
        ViewportViewModel viewport = ViewModel.Viewport;
        viewport.GraphWidth = Width / 2f;
        Tool.Explorer.Selected = Tool.Explorer.Items.Single(static item => item.Name == "Move");
        viewport.UpdateBuilding(0, Width, Height, 1);
        viewport.KeyPressed(ViewportKey.F, ViewportButtons.None);
        Vector3 framed = viewport.Camera.Pivot;

        viewport.GraphWidth = 300;
        viewport.UpdateBuilding(0, 1000, 500, 1);
        Vector2 resized = viewport.Camera.Project(framed, 1000, 500);

        resized.X.Should().BeApproximately(300 + (700 / 2f), 0.5f, "the rest of the view runs from the graph's 300 pixels to 1000");
        resized.Y.Should().BeApproximately(250, 0.5f);
    }

    [Fact]
    public void OpeningAClipOrBlendSpaceOpensItsCharacterWithItChosen()
    {
        ViewModel.Viewport.LeaveCreator();

        _builder.OpenInBrowser(Move, AssetTypes.BlendSpace);

        ViewModel.Character!.Document.Path.Should().Be(Hero);
        ViewModel.Character.BlendSpace!.Path.Should().Be(Move);
        ViewModel.HasBlendSpace.Should().BeTrue();
    }

    [Fact]
    public void AClipNoCharacterPlaysSaysSo()
    {
        _builder.WriteFile("Animations/Other/Jump.fvclip", """{ "source": "Other.glb#Jump" }""");

        _builder.OpenInBrowser("Animations/Other/Jump.fvclip", AssetTypes.Clip);

        ViewModel.Viewport.Status.Should().Contain("Animations/Other/Jump.fvclip");
        ViewModel.Character!.Document.Path.Should().Be(Hero, "the open character stays");
    }

    [Fact]
    public void TheShowMenusGridSnapsToTenCentimetresAndItsBonesAreSizedInCentimetres()
    {
        ViewportViewModel viewport = ViewModel.Viewport;

        viewport.GridCentimetres = 54;
        viewport.BoneCentimetres = 2.5;

        viewport.GridCentimetres.Should().Be(50);
        viewport.GridSize.Should().BeApproximately(0.5f, 1e-5f);
        viewport.CharacterOverlay.BoneSize.Should().BeApproximately(0.025f, 1e-5f);
        viewport.BoneCentimetres.Should().Be(2.5);
    }

    public void Dispose() => _builder.Dispose();
}
