using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Nodes;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

using Straylight.Editor.Assets;
using Straylight.Editor.Controls;
using Straylight.Editor.Controls.Timelines;
using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Meshes;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Tools;
using Straylight.Editor.Viewports;
using Straylight.Framework.Graphics.Solids;

using Entity = Straylight.Editor.Game.SceneEntity;
using KeyBinding = Straylight.Editor.Core.Input.KeyBinding;

namespace Straylight.Editor.Tests.Viewports;

[Collection(GameCollection.Name)]
public sealed class ViewportViewModelMeshTests : IDisposable
{
    private const int Size = 64;

    private const string Block = "{ \"id\": \"0000000000000003\", \"name\": \"Block\", \"transform\": { \"position\": [0, -0.5, 0] }, \"solid\": { \"box\": [1, 1, 1] } }";

    private const string Crate = "{ \"id\": \"0000000000000004\", \"name\": \"Crate\", \"transform\": {}, \"meshLook\": { \"mesh\": \"" + TestGameSetup.BoxModel + "\" } }";

    private readonly ViewportViewModelGreyboxTestsBuilder _builder = new ViewportViewModelGreyboxTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ADoubleClickOnAShapeEntersItsMeshDirectlyAndTabLeaves()
    {
        ViewportViewModel viewport = _builder.Build(Block);
        viewport.Camera.LookAt(Vector3.Zero, 0.4f, -0.3f, 20);
        Vector2 middle = new Vector2(Size / 2f, Size / 2f);

        viewport.DoubleClicked(middle, Size, Size, false);
        bool entered = viewport.IsMeshEntered;
        string name = viewport.MeshEntityName;
        bool options = viewport.MeshTools.HasToolOptions;
        IReadOnlyList<ToolGroup> rail = viewport.ToolRail.Groups;
        viewport.KeyPressed(ViewportKey.Tab, ViewportButtons.None);

        entered.Should().BeTrue();
        name.Should().Be("Block");
        options.Should().BeTrue();
        rail.Count.Should().Be(3);
        rail[1].Items[0].Name.Should().Be("Extrude");
        rail[1].Items[4].Name.Should().Be("Merge");
        rail[2].Items[0].Name.Should().Be("Mirror");
        rail[2].Items[1].Name.Should().Be("X-ray");
        viewport.IsMeshEntered.Should().BeFalse();
        viewport.Mode.Should().Be(viewport.SceneMode);
        viewport.MeshTools.HasToolOptions.Should().BeFalse();
        viewport.IsGreybox.Should().BeTrue("a shape is edited in Greybox, which stays after");
        viewport.ToolRail.Groups.Count.Should().Be(2, "Greybox's rail is back");
    }

    [Fact]
    public void AModelThatIsNoShapeIsOnlySelected()
    {
        ViewportViewModel viewport = _builder.Build(Crate);
        viewport.Camera.LookAt(Vector3.Zero, 0.4f, -0.3f, 20);
        Vector2 middle = new Vector2(Size / 2f, Size / 2f);

        viewport.DoubleClicked(middle, Size, Size, false);

        viewport.IsMeshEntered.Should().BeFalse();
        viewport.Selection.Selected!.Name.Should().Be("Crate");
    }

    [Fact]
    public void AnExtrudeTypedAndAppliedIsWrittenToTheSolidRow()
    {
        ViewportViewModel viewport = _builder.Build(Block);
        Entity block = viewport.Scene.Find("Block")!;
        viewport.EnterMesh(block).Should().BeTrue();
        MeshMode mesh = viewport.Mesh!;

        viewport.KeyPressed(ViewportKey.Three, ViewportButtons.None);
        int[] top = new int[] { 0 };
        mesh.MeshSelection.SelectFaces(top);
        viewport.KeyPressed(ViewportKey.E, ViewportButtons.None);
        bool dragging = viewport.MeshTools.IsConfirming;
        viewport.MeshTools.Amount = 0.5;
        string summary = viewport.MeshTools.DragSummary;
        viewport.KeyPressed(ViewportKey.Enter, ViewportButtons.None);

        mesh.MeshSelection.Element.Should().Be(MeshElement.Face);
        dragging.Should().BeTrue();
        summary.Should().Be("1 face · 0.50 m");
        viewport.MeshTools.IsConfirming.Should().BeFalse();
        JsonNode? row = viewport.Scene.Find("Block")!.Entry["solid"];
        row!["points"]!.AsArray().Count.Should().Be(12, "a box face extruded adds four points");
        row["faces"]!.AsArray().Count.Should().Be(10);
        viewport.IsMeshEntered.Should().BeTrue("Enter keeps the tool and stays in the mesh");
    }

    [Fact]
    public void BevelProfileTracksThePendingStripAndCancelsWithIt()
    {
        ViewportViewModel viewport = _builder.Build(Block);
        Entity block = viewport.Scene.Find("Block")!;
        viewport.EnterMesh(block);
        MeshMode mesh = viewport.Mesh!;
        SolidEdge edge = SolidEdge.Of(0, 1);
        MeshHit hit = MeshHit.OfEdge(edge);
        MeshToolsViewModel tools = viewport.MeshTools;
        tools.Element = MeshElement.Edge;
        mesh.MeshSelection.Select(hit, false);
        tools.DragBevel();

        tools.ShowsBevel.Should().BeTrue();
        tools.Thickness.Should().Be(0, "a newly started bevel has not moved yet");
        tools.Thickness = 0.04;
        tools.Rows = 5;
        tools.ProfileIndex = 0;
        tools.Round.Should().BeTrue();
        tools.Profile.Name.Should().Be("Round");
        tools.Profile.Measure.Should().Be("0.04 m");
        Point curved = tools.Profile.PointAt(2);
        curved.X.Should().BeApproximately(-0.0144, 1e-6);
        curved.Y.Should().BeApproximately(0.0064, 1e-6);
        mesh.Solid.Faces.Count.Should().Be(11);
        tools.ProfileIndex = 1;
        tools.Round.Should().BeFalse();
        tools.Profile.Name.Should().Be("Straight");
        Point straight = tools.Profile.PointAt(2);
        straight.X.Should().BeApproximately(-0.024, 1e-6);
        straight.Y.Should().BeApproximately(0.016, 1e-6);
        tools.Rows = 2.6;
        tools.Rows.Should().Be(3);
        mesh.Solid.Faces.Count.Should().Be(9);

        tools.Cancel();
        tools.ShowsBevel.Should().BeFalse();
        mesh.Solid.Faces.Count.Should().Be(6);
        viewport.Scene.History.CanUndo.Should().BeFalse();
    }

    [Fact]
    public async Task BevelPanelFollowsTheProfileWithoutEditingTheShapesTransform()
    {
        await HeadlessEditor.Session.Dispatch(CheckBevelPanel, CancellationToken.None);
    }

    private static void CheckBevelPanel()
    {
        using MainWindowViewModelTestsBuilder builder = new MainWindowViewModelTestsBuilder();
        MainWindowViewModel main = builder.ViewModel;
        ViewportViewModel viewport = main.Viewport;
        Entity block = viewport.AddShape(viewport.Tools.Entries[0], Vector3.Zero)!;
        viewport.EnterMesh(block);
        MeshToolsViewModel tools = viewport.MeshTools;
        tools.Element = MeshElement.Edge;
        SolidEdge edge = SolidEdge.Of(0, 1);
        MeshHit hit = MeshHit.OfEdge(edge);
        viewport.Mesh!.MeshSelection.Select(hit, false);
        tools.DragBevel();
        tools.Thickness = 0.04;
        tools.Rows = 5;
        ToolOptionsView view = new ToolOptionsView();
        view.DataContext = tools;
        Window window = new Window();
        window.DataContext = main;
        window.Content = view;
        window.Width = 290;
        window.Height = 800;
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            BevelDiagram diagram = view.FindDescendantOfType<BevelDiagram>()!;
            ButtonGroup profiles = view.FindDescendantOfType<ButtonGroup>()!;
            profiles.SelectedIndex = 0;
            Dispatcher.UIThread.RunJobs();
            diagram.Profile.Round.Should().BeTrue();
            diagram.Profile.Segments.Should().Be(5);
            diagram.Profile.Width.Should().Be(0.04);
            bool foundTransform = false;
            foreach (Visual visual in view.GetVisualDescendants())
            {
                PanelCard? card = visual as PanelCard;
                if (card is not null && card.Header as string == "Transform" && card.IsEffectivelyVisible)
                {
                    ItemsControl rows = (ItemsControl)card.Content!;
                    rows.ItemCount.Should().Be(3);
                    rows.IsEffectivelyEnabled.Should().BeFalse();
                    foundTransform = true;
                }
            }

            foundTransform.Should().BeTrue();
            tools.Cancel();
            Dispatcher.UIThread.RunJobs();
            diagram.IsEffectivelyVisible.Should().BeFalse();
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void AnEnteredMeshTakesTheGreyboxKeys()
    {
        ViewportViewModel viewport = _builder.Build(Block);
        viewport.IsGreybox = true;
        Entity block = viewport.Scene.Find("Block")!;
        viewport.EnterMesh(block);
        int count = viewport.Scene.Entities.Count;

        viewport.KeyPressed(ViewportKey.B, ViewportButtons.None, ChordModifiers.Ctrl);
        bool bevelling = viewport.MeshTools.IsConfirming;
        viewport.KeyPressed(ViewportKey.B, ViewportButtons.None);
        viewport.KeyPressed(ViewportKey.Escape, ViewportButtons.None);
        bool stillIn = viewport.IsMeshEntered;
        viewport.KeyPressed(ViewportKey.Tab, ViewportButtons.None, ChordModifiers.Ctrl);

        bevelling.Should().BeFalse("nothing is selected to bevel");
        viewport.Scene.Entities.Count.Should().Be(count, "Greybox's B adds no box in a mesh");
        stillIn.Should().BeTrue("Escape never leaves a mesh");
        viewport.IsMeshEntered.Should().BeFalse();
        viewport.IsGreybox.Should().BeFalse("Ctrl+Tab returns directly to Composition");
    }

    [Fact]
    public void AReboundKeyStartsTheToolAndTheOldOneNoLonger()
    {
        ViewportViewModel viewport = _builder.Build(Block);
        KeyBindings bindings = viewport.Tools.Bindings;
        KeyBinding extrude = bindings.Get(ViewportBindings.Extrude)!;
        bindings.Set(extrude, new KeyChord(ViewportKey.V));
        Entity block = viewport.Scene.Find("Block")!;
        viewport.EnterMesh(block);
        viewport.Mesh!.MeshSelection.SelectFaces(new int[] { 0 });

        viewport.KeyPressed(ViewportKey.E, ViewportButtons.None);
        bool byOldKey = viewport.MeshTools.IsConfirming;
        viewport.KeyPressed(ViewportKey.V, ViewportButtons.None);

        byOldKey.Should().BeFalse();
        viewport.MeshTools.IsConfirming.Should().BeTrue();
        viewport.ToolRail.Groups[1].Items[0].Key.Should().Be("V", "the rail's tip shows the key as bound");
    }

    [Fact]
    public void AMeshCannotBeEnteredWhilePlaying()
    {
        ViewportViewModel viewport = _builder.Build(Block);
        Entity block = viewport.Scene.Find("Block")!;
        viewport.Play();

        bool entered = viewport.EnterMesh(block);
        viewport.StopPlaying();

        entered.Should().BeFalse();
        viewport.IsMeshEntered.Should().BeFalse();
    }

    [Fact]
    public void AToolChosenOnTheRailWaitsForAClickOnAFace()
    {
        ViewportViewModel viewport = EnterBlock();
        Vector2 middle = new Vector2(Size / 2f, Size / 2f);

        viewport.ToolRail.Groups[1].Items[0].Command.Execute(null);
        bool waitingAtOnce = viewport.MeshTools.IsConfirming;
        bool cross = viewport.MeshTools.ShowsToolCursor;
        bool lit = viewport.ToolRail.Groups[1].Items[0].IsActive;
        viewport.PointerPressed(middle, Size, Size, false, false);
        bool started = viewport.MeshTools.IsConfirming;
        viewport.PointerReleased();
        viewport.MeshTools.Amount = 0.5;
        viewport.KeyPressed(ViewportKey.Enter, ViewportButtons.None);

        waitingAtOnce.Should().BeFalse("the rail's extrude waits for a click");
        cross.Should().BeTrue();
        lit.Should().BeTrue();
        started.Should().BeTrue("a click on a face starts the extrude there");
        CountPoints(viewport).Should().Be(12);
    }

    [Fact]
    public void EscapePutsDownAToolChosenOnTheRailAndStaysInTheMesh()
    {
        ViewportViewModel viewport = EnterBlock();

        viewport.MeshTools.ArmInset();
        viewport.KeyPressed(ViewportKey.Escape, ViewportButtons.None);

        viewport.MeshTools.Armed.Should().BeNull();
        viewport.IsMeshEntered.Should().BeTrue();
    }

    [Fact]
    public void WhileAToolWaitsForApplyTheOthersAreGreyedAndTheirKeysDoNothing()
    {
        ViewportViewModel viewport = EnterBlock();
        viewport.Mesh!.MeshSelection.SelectFaces(new int[] { 0 });

        viewport.KeyPressed(ViewportKey.E, ViewportButtons.None);
        IReadOnlyList<ToolGroup> rail = viewport.ToolRail.Groups;
        viewport.KeyPressed(ViewportKey.I, ViewportButtons.None);
        MeshDragTool? held = viewport.MeshTools.ActiveTool;
        bool canChoose = viewport.MeshTools.CanChoose;
        viewport.KeyPressed(ViewportKey.Escape, ViewportButtons.None);

        rail[1].Items[0].IsEnabled.Should().BeTrue("the extrude itself stays");
        rail[1].Items[1].IsEnabled.Should().BeFalse();
        rail[1].Items[3].IsEnabled.Should().BeFalse();
        rail[2].Items[0].IsEnabled.Should().BeFalse();
        held.Should().Be(MeshDragTool.Extrude, "I waits until the extrude is applied or cancelled");
        canChoose.Should().BeFalse();
        viewport.MeshTools.IsConfirming.Should().BeFalse("Escape cancels the extrude");
        viewport.IsMeshEntered.Should().BeTrue();
    }

    [Fact]
    public void ALoopCutWaitsForApplyWithItsCutsSetInTheToolTab()
    {
        ViewportViewModel viewport = EnterBlock();
        Vector2 middle = new Vector2(Size / 2f, Size / 2f);

        viewport.MeshTools.ArmLoopCut();
        viewport.PointerPressed(middle, Size, Size, false, false);
        bool waiting = viewport.MeshTools.IsConfirming;
        bool shows = viewport.MeshTools.ShowsLoopCut;
        int before = CountPoints(viewport);
        viewport.MeshTools.Cuts = 2;
        viewport.KeyPressed(ViewportKey.Enter, ViewportButtons.None);

        waiting.Should().BeTrue();
        shows.Should().BeTrue();
        before.Should().Be(12, "the cut shows before Apply");
        CountPoints(viewport).Should().Be(16, "two loops of four points");
        viewport.MeshTools.Armed.Should().BeNull("Apply puts the rail's tool down, back to Select");
    }

    [Fact]
    public void CancellingALoopCutWhileItsLoopIsHoveredForgetsTheHoverAndDrawsWithoutFailing()
    {
        ViewportViewModel viewport = EnterBlock();
        Vector2 middle = new Vector2(Size / 2f, Size / 2f);
        viewport.MeshTools.ArmLoopCut();
        viewport.PointerPressed(middle, Size, Size, false, false);
        viewport.PointerReleased();
        viewport.PointerMoved(middle, Size, Size);

        viewport.KeyPressed(ViewportKey.Escape, ViewportButtons.None);
        OverlayBuilder overlay = new OverlayBuilder();
        viewport.BuildOverlay(overlay, Size);

        CountPoints(viewport).Should().Be(8, "the cut was taken back");
        viewport.Mesh!.Hover.Should().BeNull("what was hovered named the cut's points");
        viewport.MeshTools.Armed.Should().Be(MeshDragTool.LoopCut, "Escape keeps the tool, as before");
    }

    [Fact]
    public void ALoopCutNearAnEdgeWeldsOntoThePointsThere()
    {
        ViewportViewModel viewport = EnterBlock();
        Vector2 middle = new Vector2(Size / 2f, Size / 2f);

        viewport.MeshTools.ArmLoopCut();
        viewport.PointerPressed(middle, Size, Size, false, false);
        viewport.MeshTools.Slide = 0.96;
        viewport.MeshTools.WeldDistance = 0.05;
        viewport.KeyPressed(ViewportKey.Enter, ViewportButtons.None);

        CountPoints(viewport).Should().Be(8, "the loop's points join the corners beside it");
    }

    [Fact]
    public void ADragOnEmptySpaceSelectsTheFacesInItsBoxAndXrayTakesTheHiddenOnesToo()
    {
        ViewportViewModel viewport = EnterBlock();
        MeshMode mesh = viewport.Mesh!;
        viewport.KeyPressed(ViewportKey.Three, ViewportButtons.None);

        DragBox(viewport);
        int seen = mesh.MeshSelection.Faces.Count;
        viewport.KeyPressed(ViewportKey.Z, ViewportButtons.None, ChordModifiers.Alt);
        bool seeThrough = viewport.MeshTools.SeeThrough;
        DragBox(viewport);

        seen.Should().BeInRange(1, 3, "only the faces turned to the camera");
        seeThrough.Should().BeTrue();
        mesh.MeshSelection.Faces.Count.Should().Be(6);
    }

    [Fact]
    public void MOpensTheMergeMenuAndAtCenterJoinsTheTopCorners()
    {
        ViewportViewModel viewport = EnterBlock();
        MeshMode mesh = viewport.Mesh!;
        viewport.KeyPressed(ViewportKey.One, ViewportButtons.None);
        List<int> top = GetTopPoints(mesh);
        mesh.MeshSelection.SelectPoints(top);
        MenuCatcher menus = new MenuCatcher(viewport.MeshTools);

        viewport.KeyPressed(ViewportKey.M, ViewportButtons.None);
        List<string> names = menus.GetNames();
        menus.Last![0].Run();

        names.Should().Equal("At Center", "Collapse", "By Distance");
        CountPoints(viewport).Should().Be(5);
        viewport.Mesh!.MeshSelection.Points.Should().HaveCount(1, "the joined point is selected");
    }

    [Fact]
    public void ClickedPointsOfferAtFirstAndAtLast()
    {
        ViewportViewModel viewport = EnterBlock();
        MeshMode mesh = viewport.Mesh!;
        viewport.KeyPressed(ViewportKey.One, ViewportButtons.None);
        mesh.MeshSelection.Select(MeshHit.OfPoint(2), false);
        mesh.MeshSelection.Select(MeshHit.OfPoint(3), true);
        MenuCatcher menus = new MenuCatcher(viewport.MeshTools);

        viewport.KeyPressed(ViewportKey.M, ViewportButtons.None);

        menus.GetNames().Should().Equal("At Center", "Collapse", "At First", "At Last", "By Distance");
    }

    [Fact]
    public void MergeByDistanceWaitsWithItsDistanceAndTheMouseLeavesItAlone()
    {
        ViewportViewModel viewport = EnterBlock();
        viewport.KeyPressed(ViewportKey.One, ViewportButtons.None);
        viewport.KeyPressed(ViewportKey.A, ViewportButtons.None);

        viewport.MeshTools.MergeByDistance();
        bool pending = viewport.MeshTools.ShowsWeld;
        viewport.PointerMoved(new Vector2(10, 10), Size, Size);
        viewport.PointerMoved(new Vector2(10, 60), Size, Size);
        double distance = viewport.MeshTools.Distance;
        viewport.KeyPressed(ViewportKey.Escape, ViewportButtons.None);

        pending.Should().BeTrue();
        distance.Should().BeApproximately(MeshMerge.DefaultDistance, 1e-9, "the mouse no longer sets the distance");
        viewport.MeshTools.ShowsWeld.Should().BeFalse();
        CountPoints(viewport).Should().Be(8);
    }

    [Fact]
    public void XOpensBlenderDeleteMenuAndFacesLeavesAHole()
    {
        ViewportViewModel viewport = EnterBlock();
        viewport.KeyPressed(ViewportKey.Three, ViewportButtons.None);
        viewport.Mesh!.MeshSelection.SelectFaces(new int[] { TopFace });
        MenuCatcher menus = new MenuCatcher(viewport.MeshTools);

        viewport.KeyPressed(ViewportKey.X, ViewportButtons.None);
        List<string> names = menus.GetNames();
        menus.Last![2].Run();

        names.Should().StartWith(new string[] { "Points", "Edges", "Faces", "Only Edges & Faces", "Only Faces" });
        viewport.Mesh!.Solid.Faces.Should().HaveCount(5);
        viewport.Mesh.Solid.IsClosed.Should().BeFalse();
        viewport.Mesh.MeshSelection.Faces.Should().BeEmpty();
        viewport.Mesh.MeshSelection.Element.Should().Be(MeshElement.Face);
    }

    [Fact]
    public async Task WindowTabAndEscapeKeepAPendingMeshEditSeparateFromToolAndSelection()
    {
        await HeadlessEditor.Session.Dispatch(CheckTabCycle, CancellationToken.None);
    }

    private static void CheckTabCycle()
    {
        using MainWindowViewModelTestsBuilder builder = new MainWindowViewModelTestsBuilder();
        MainWindowViewModel main = builder.ViewModel;
        ViewportViewModel viewport = main.Viewport;
        MainWindow window = new MainWindow();
        window.DataContext = main;
        window.Show();
        try
        {
            Entity box = viewport.AddShape(viewport.Tools.Entries[0], Vector3.Zero)!;
            viewport.ChooseComposition();
            ViewportControl view = window.GetControl<ViewportControl>("Viewport");
            view.Focus().Should().BeTrue();
            Press(PhysicalKey.Tab, repeat: true);
            viewport.IsGreybox.Should().BeTrue();
            viewport.IsMeshEntered.Should().BeFalse();
            Press(PhysicalKey.Tab);
            viewport.IsMeshEntered.Should().BeTrue();
            Button leave = window.GetControl<Button>("LeaveEditor");
            leave.FindDescendantOfType<TextBlock>()!.Text.Should().Be("Tab");
            viewport.MeshTools.ArmExtrude();
            viewport.Mesh!.MeshSelection.SelectFaces(new int[] { TopFace });
            viewport.MeshTools.DragExtrude();
            viewport.MeshTools.Amount = 0.5;
            Press(PhysicalKey.Tab);
            viewport.MeshTools.IsConfirming.Should().BeTrue();
            Press(PhysicalKey.Escape, repeat: true);
            viewport.MeshTools.IsConfirming.Should().BeFalse();
            viewport.MeshTools.Armed.Should().Be(MeshDragTool.Extrude);
            Press(PhysicalKey.Escape);
            viewport.MeshTools.Armed.Should().BeNull();
            viewport.IsSelectMode.Should().BeTrue();
            viewport.Mesh.MeshSelection.Faces.Should().NotBeEmpty();
            Press(PhysicalKey.Escape);
            viewport.Mesh.MeshSelection.Faces.Should().BeEmpty();
            Press(PhysicalKey.Escape);
            viewport.IsMeshEntered.Should().BeTrue();
            string before = box.Entry["solid"]!.ToJsonString();
            viewport.Mesh.MeshSelection.SelectFaces(new int[] { TopFace });
            viewport.MeshTools.DragExtrude();
            viewport.MeshTools.Amount = 0.75;
            viewport.MeshTools.IsConfirming.Should().BeTrue();
            Press(PhysicalKey.Enter);
            viewport.MeshTools.IsConfirming.Should().BeFalse();
            string edited = box.Entry["solid"]!.ToJsonString();
            edited.Should().NotBe(before);
            viewport.Selection.Select(null);
            Press(PhysicalKey.Tab);
            viewport.IsMeshEntered.Should().BeFalse();
            viewport.IsGreybox.Should().BeTrue();
            viewport.Selection.Selected.Should().BeSameAs(box);
            box.Entry["solid"]!.ToJsonString().Should().Be(edited);
            viewport.Scene.History.Undo().Should().BeTrue();
            box.Entry["solid"]!.ToJsonString().Should().Be(before);
            viewport.Scene.History.Redo().Should().BeTrue();
            box.Entry["solid"]!.ToJsonString().Should().Be(edited);
            Press(PhysicalKey.Escape);
            viewport.Selection.Entities.Should().BeEmpty();
            Press(PhysicalKey.Tab);
            viewport.IsComposition.Should().BeTrue();
            view.IsFocused.Should().BeTrue();
        }
        finally
        {
            window.Close();
        }

        void Press(PhysicalKey key, bool repeat = false)
        {
            window.KeyPressQwerty(key, RawInputModifiers.None);
            if (repeat)
            {
                window.KeyPressQwerty(key, RawInputModifiers.None);
            }

            window.KeyReleaseQwerty(key, RawInputModifiers.None);
            window.UpdateLayout();
        }
    }

    [Fact]
    public async Task ContentSearchKeysDoNotDisarmTheMeshBehindTheDrawer()
    {
        await HeadlessEditor.Session.Dispatch(CheckContentKeys, CancellationToken.None);
    }

    private static void CheckContentKeys()
    {
        using MainWindowViewModelTestsBuilder builder = new MainWindowViewModelTestsBuilder();
        MainWindowViewModel main = builder.ViewModel;
        ViewportViewModel viewport = main.Viewport;
        MainWindow window = new MainWindow();
        window.DataContext = main;
        window.Show();
        try
        {
            Entity box = viewport.AddShape(viewport.Tools.Entries[0], Vector3.Zero)!;
            viewport.EnterMesh(box).Should().BeTrue();
            viewport.MeshTools.ArmExtrude();
            main.ToggleContent();
            main.IsContentPinned = true;
            window.UpdateLayout();
            AssetBrowserView drawer = window.GetControl<AssetBrowserView>("ContentDrawer");
            SearchBox search = drawer.GetControl<SearchBox>("FileSearch");
            search.Focus().Should().BeTrue();
            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            viewport.MeshTools.Armed.Should().Be(MeshDragTool.Extrude);
            window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Tab, RawInputModifiers.None);
            viewport.IsMeshEntered.Should().BeTrue();
            main.IsContentPinned = false;
            main.Assets.SearchText = "box";
            search.Focus().Should().BeTrue();
            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            main.Assets.SearchText.Should().BeEmpty();
            main.IsContentOpen.Should().BeTrue();
            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            main.IsContentOpen.Should().BeFalse();
            viewport.MeshTools.Armed.Should().Be(MeshDragTool.Extrude);
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void EscapeCancelsASelectionBoxBeforeClearingMeshElements()
    {
        ViewportViewModel viewport = EnterBlock();
        viewport.Mesh!.SelectAll();
        Vector2 corner = new Vector2(1, 1);
        viewport.PointerPressed(corner, Size, Size, false, false);
        viewport.Mesh.IsBoxing.Should().BeTrue();
        viewport.KeyPressed(ViewportKey.Escape, ViewportButtons.None);
        viewport.PointerReleased();
        viewport.Mesh.IsBoxing.Should().BeFalse();
        viewport.Mesh.MeshSelection.Points.Should().NotBeEmpty();
        viewport.KeyPressed(ViewportKey.Escape, ViewportButtons.None);
        viewport.Mesh.MeshSelection.Points.Should().BeEmpty();
    }

    [Fact]
    public async Task ClickingCompositionCannotCancelAMeshTransformByTakingFocus()
    {
        await HeadlessEditor.Session.Dispatch(CheckTransformFocus, CancellationToken.None);
    }

    private static void CheckTransformFocus()
    {
        using MainWindowViewModelTestsBuilder builder = new MainWindowViewModelTestsBuilder();
        MainWindowViewModel main = builder.ViewModel;
        ViewportViewModel viewport = main.Viewport;
        MainWindow window = new MainWindow();
        window.DataContext = main;
        window.Show();
        try
        {
            viewport.ChooseGreybox();
            Entity box = viewport.AddShape(viewport.Tools.Entries[0], Vector3.Zero)!;
            viewport.EnterMesh(box).Should().BeTrue();
            viewport.Mesh!.SelectAll();
            window.UpdateLayout();
            ViewportControl view = window.GetControl<ViewportControl>("Viewport");
            view.Focus().Should().BeTrue();
            viewport.PointerMoved(new Vector2(150, 150), 640, 480);
            window.KeyPressQwerty(PhysicalKey.G, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.G, RawInputModifiers.None);
            viewport.IsTransforming.Should().BeTrue();

            ViewportOverlay overlay = window.FindDescendantOfType<ViewportOverlay>()!;
            ToggleButton button = overlay.GetControl<ToggleButton>("CompositionButton");
            Point centre = new Point(button.Bounds.Width / 2, button.Bounds.Height / 2);
            Point point = button.TranslatePoint(centre, window)!.Value;
            window.MouseMove(point);
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            viewport.IsTransforming.Should().BeTrue();
            viewport.IsGreybox.Should().BeTrue();
            button.IsChecked.Should().BeFalse();
            view.IsFocused.Should().BeTrue();
            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            viewport.IsTransforming.Should().BeFalse();
            viewport.IsMeshEntered.Should().BeTrue();
            viewport.Mesh!.MeshSelection.SelectFaces(new int[] { TopFace });
            viewport.MeshTools.DragExtrude();
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            viewport.MeshTools.IsConfirming.Should().BeTrue();
            button.IsChecked.Should().BeFalse();
            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            viewport.MeshTools.IsConfirming.Should().BeFalse();
            view.Focus().Should().BeTrue();
            window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.Control | RawInputModifiers.Shift);
            window.KeyReleaseQwerty(PhysicalKey.Tab, RawInputModifiers.Control | RawInputModifiers.Shift);
            viewport.IsComposition.Should().BeTrue();
            viewport.IsMeshEntered.Should().BeFalse();
            button.IsChecked.Should().BeTrue();
        }
        finally
        {
            window.Close();
        }
    }

    [Fact]
    public void CompositionWaitsForTheExtrudeThenCtrlShiftTabLeavesWithTheEditUndoable()
    {
        ViewportViewModel viewport = EnterBlock();
        string saved = _builder.ReadSavedScene();
        viewport.Mesh!.MeshSelection.SelectFaces(new int[] { TopFace });
        viewport.KeyPressed(ViewportKey.E, ViewportButtons.None);
        viewport.MeshTools.Amount = 0.5;
        viewport.ChooseCompositionCommand.Execute(null);
        viewport.IsGreybox.Should().BeTrue();
        viewport.MeshTools.IsConfirming.Should().BeTrue();
        viewport.KeyPressed(ViewportKey.Enter, ViewportButtons.None);
        viewport.KeyPressed(ViewportKey.Tab, ViewportButtons.None, ChordModifiers.Ctrl | ChordModifiers.Shift);

        viewport.Mode.Should().BeSameAs(viewport.SceneMode);
        viewport.IsComposition.Should().BeTrue();
        viewport.ShowsEditorBar.Should().BeFalse();
        viewport.MeshTools.HasToolOptions.Should().BeFalse();
        viewport.ToolRail.Groups.Count.Should().Be(1);
        viewport.Scene.IsUnsaved.Should().BeTrue();
        _builder.ReadSavedScene().Should().Be(saved);
        CountPoints(viewport).Should().Be(12);
        viewport.Scene.History.Undo().Should().BeTrue();
        CountPoints(viewport).Should().Be(8);
        viewport.Scene.History.Redo().Should().BeTrue();
        CountPoints(viewport).Should().Be(12);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnlyFillingForTheCurrentCompositionRequestSwitchesOutOfGreybox(bool composition)
    {
        ViewportViewModel viewport = EnterBlock();
        viewport.Mesh!.MeshSelection.SelectFaces(new int[] { TopFace });
        viewport.MeshTools.DeleteFaces();
        MenuCatcher menus = new MenuCatcher(viewport.MeshTools);

        viewport.ChooseComposition();
        viewport.IsGreybox.Should().BeTrue();
        menus.Last![1].Run();
        viewport.Mesh!.Solid.IsClosed.Should().BeFalse();
        viewport.IsGreybox.Should().BeTrue();
        if (composition)
        {
            viewport.KeyPressed(ViewportKey.Tab, ViewportButtons.None, ChordModifiers.Ctrl | ChordModifiers.Shift);
        }
        else
        {
            viewport.LeaveTop();
        }

        viewport.IsGreybox.Should().BeTrue();
        menus.Last![0].Run();
        viewport.Mode.Should().BeSameAs(viewport.SceneMode);
        viewport.IsComposition.Should().Be(composition);
        viewport.Scene.IsUnsaved.Should().BeTrue();
    }

    [Fact]
    public void TabWithAHoleAsksToFillAndStaysUntilFilled()
    {
        ViewportViewModel viewport = EnterBlock();
        viewport.KeyPressed(ViewportKey.Three, ViewportButtons.None);
        viewport.Mesh!.MeshSelection.SelectFaces(new int[] { TopFace });
        viewport.MeshTools.DeleteFaces();
        MenuCatcher menus = new MenuCatcher(viewport.MeshTools);

        viewport.KeyPressed(ViewportKey.Tab, ViewportButtons.None);
        bool stayed = viewport.Mesh is not null;
        List<string> names = menus.GetNames();
        menus.Last![0].Run();

        stayed.Should().BeTrue();
        names.Should().Equal("Fill Holes and Leave", "Keep Editing");
        viewport.Mesh.Should().BeNull("the filled shape is closed, so Done leaves");
        JsonNode? faces = viewport.Scene.Find("Block")!.Entry["solid"]!["faces"];
        faces!.AsArray().Count.Should().Be(6);
    }

    [Fact]
    public void FOnTheRimMakesTheFace()
    {
        ViewportViewModel viewport = EnterBlock();
        viewport.KeyPressed(ViewportKey.Three, ViewportButtons.None);
        viewport.Mesh!.MeshSelection.SelectFaces(new int[] { TopFace });
        viewport.MeshTools.DeleteOnlyFaces();
        viewport.KeyPressed(ViewportKey.One, ViewportButtons.None);
        List<int> top = GetTopPoints(viewport.Mesh!);
        viewport.Mesh!.MeshSelection.SelectPoints(top);

        viewport.KeyPressed(ViewportKey.F, ViewportButtons.None);

        viewport.Mesh!.Solid.IsClosed.Should().BeTrue();
        viewport.Mesh.MeshSelection.Points.Should().HaveCount(4, "the new face's corners are selected in point mode");
    }

    [Fact]
    public void CtrlXDissolvesTheSelectedFacesAndTheMenuListsBlenderDissolves()
    {
        ViewportViewModel viewport = EnterBlock();
        viewport.KeyPressed(ViewportKey.Three, ViewportButtons.None);
        viewport.Mesh!.MeshSelection.SelectFaces(new int[] { 0, TopFace });
        MenuCatcher menus = new MenuCatcher(viewport.MeshTools);

        viewport.KeyPressed(ViewportKey.X, ViewportButtons.None, ChordModifiers.Ctrl);
        viewport.KeyPressed(ViewportKey.Delete, ViewportButtons.None);

        viewport.Mesh!.Solid.Faces.Should().HaveCount(5);
        viewport.Mesh.MeshSelection.Faces.Should().HaveCount(1, "the joined face is selected");
        menus.GetNames().Should().Equal(
            "Points", "Edges", "Faces", "Only Edges & Faces", "Only Faces",
            "Dissolve Points", "Dissolve Edges", "Dissolve Faces", "Limited Dissolve", "Collapse Edges & Faces", "Edge Loops");
    }

    [Fact]
    public void LSelectsTheShapeUnderTheMouseAndCtrlClickSelectsAPath()
    {
        ViewportViewModel viewport = EnterBlock();
        viewport.KeyPressed(ViewportKey.Three, ViewportButtons.None);
        Vector2 middle = new Vector2(Size / 2f, Size / 2f);
        viewport.PointerMoved(middle, Size, Size);

        viewport.KeyPressed(ViewportKey.L, ViewportButtons.None);
        int linked = viewport.Mesh!.MeshSelection.Faces.Count;
        viewport.KeyPressed(ViewportKey.L, ViewportButtons.None, ChordModifiers.Shift);
        int afterShift = viewport.Mesh.MeshSelection.Faces.Count;
        viewport.PointerPressed(middle, Size, Size, false, true);
        int afterPath = viewport.Mesh.MeshSelection.Faces.Count;

        linked.Should().Be(6, "every face of the box is joined to the one under the mouse");
        afterShift.Should().Be(0);
        afterPath.Should().Be(1, "with nothing selected Ctrl+click selects the face clicked");
    }

    [Fact]
    public void AnAltClickSelectsTheFaceLoopUnderTheMouse()
    {
        ViewportViewModel viewport = EnterBlock();
        viewport.KeyPressed(ViewportKey.Three, ViewportButtons.None);
        Vector2 middle = new Vector2(Size / 2f, Size / 2f);

        viewport.AltClicked(middle, Size, Size, false, false);

        viewport.Mesh!.MeshSelection.Faces.Should().HaveCount(4, "a box's face loop runs round four sides");
    }

    // The top face of a box, as Solid.Box orders its faces.
    private const int TopFace = 2;

    private ViewportViewModel EnterBlock()
    {
        ViewportViewModel viewport = _builder.Build(Block);
        viewport.Camera.LookAt(Vector3.Zero, 0.4f, -0.3f, 20);
        Entity block = viewport.Scene.Find("Block")!;
        viewport.EnterMesh(block).Should().BeTrue();
        return viewport;
    }

    private static void DragBox(ViewportViewModel viewport)
    {
        Vector2 corner = new Vector2(1, 1);
        Vector2 other = new Vector2(Size - 1, Size - 1);
        viewport.PointerPressed(corner, Size, Size, false, false);
        viewport.PointerMoved(other, Size, Size);
        viewport.PointerReleased();
    }

    private static int CountPoints(ViewportViewModel viewport)
    {
        JsonNode? row = viewport.Scene.Find("Block")!.Entry["solid"];
        JsonNode? points = row!["points"];
        if (points is null)
        {
            return 8;
        }

        return points.AsArray().Count;
    }

    private static List<int> GetTopPoints(MeshMode mesh)
    {
        IReadOnlyList<Vector3> points = mesh.Solid.Points;
        float top = float.MinValue;
        for (int index = 0; index < points.Count; index++)
        {
            top = MathF.Max(top, points[index].Y);
        }

        List<int> found = new List<int>();
        for (int index = 0; index < points.Count; index++)
        {
            if (points[index].Y > top - 0.001f)
            {
                found.Add(index);
            }
        }

        return found;
    }
}
