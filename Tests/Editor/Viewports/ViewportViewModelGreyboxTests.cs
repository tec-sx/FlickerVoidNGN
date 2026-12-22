using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Editor.Core.Architect;
using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Menus;
using Straylight.Editor.Core.Tools;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Viewports;
using Straylight.Editor.Viewports;
using Straylight.Extensions.Presentation.Architect.Plans;
using Straylight.Framework.Entities;
using Straylight.Engine.Services.Mathematics;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Tests.Viewports;

[Collection(GameCollection.Name)]
public sealed class ViewportViewModelGreyboxTests : IDisposable
{
    private const int Size = 64;

    private const string Block = "{ \"id\": \"0000000000000003\", \"name\": \"Block\", \"transform\": { \"position\": [0, -0.5, 0] }, \"solid\": { \"box\": [1, 1, 1] } }";

    private const string Crate = "{ \"id\": \"0000000000000004\", \"name\": \"Crate\", \"transform\": {}, \"meshLook\": { \"mesh\": \"" + TestGameSetup.BoxModel + "\" } }";

    private const string Hall = "{ \"id\": \"0000000000000007\", \"name\": \"Hall\", \"transform\": {}, \"building\": { \"wall\": 0.3, \"floor\": 0.2, "
        + "\"storeys\": [ { \"height\": 3, \"corners\": [ { \"id\": 1, \"x\": 0, \"z\": 0 }, { \"id\": 2, \"x\": 6, \"z\": 0 }, { \"id\": 3, \"x\": 6, \"z\": 4 }, { \"id\": 4, \"x\": 0, \"z\": 4 } ], "
        + "\"walls\": [ { \"id\": 5, \"from\": 1, \"to\": 2, \"outside\": true }, { \"id\": 6, \"from\": 2, \"to\": 3, \"outside\": true }, { \"id\": 7, \"from\": 3, \"to\": 4, \"outside\": true }, { \"id\": 8, \"from\": 4, \"to\": 1, \"outside\": true } ], "
        + "\"openings\": [ { \"id\": 11, \"wall\": 6, \"along\": 2, \"width\": 1, \"height\": 2.1, \"anchor\": \"bottom\", \"frame\": 0.06, \"glass\": false, \"fitting\": \"00000000000000c1\" } ], "
        + "\"rooms\": [ { \"name\": \"Hall\", \"x\": 3, \"z\": 2 } ] } ] } }";

    private const string Gate = "{ \"id\": \"00000000000000c1\", \"name\": \"Gate\", \"fitting\": { \"width\": 1, \"height\": 2.1, \"anchor\": \"bottom\" } }";

    private readonly ViewportViewModelGreyboxTestsBuilder _builder = new ViewportViewModelGreyboxTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void CtrlTabSwitchesToGreyboxWithItsLookSnapAndShapesAndBack()
    {
        ViewportViewModel viewport = _builder.Build();

        viewport.KeyPressed(ViewportKey.Tab, ViewportButtons.None, ChordModifiers.Ctrl);
        bool greybox = viewport.IsGreybox;
        bool snapped = viewport.Gizmo.MoveSnap.IsOn;
        bool flat = viewport.Scene.View.IsFlat;
        bool workshop = viewport.GetDrawnMood() is not null;
        IReadOnlyList<ToolGroup> rail = viewport.ToolRail.Groups;
        viewport.KeyPressed(ViewportKey.Tab, ViewportButtons.None, ChordModifiers.Ctrl);

        greybox.Should().BeTrue();
        snapped.Should().BeTrue();
        flat.Should().BeTrue();
        workshop.Should().BeTrue();
        rail.Count.Should().Be(2);
        rail[1].Items[0].Name.Should().Be("Box");
        rail[1].Items[1].Name.Should().Be("Cylinder");
        viewport.IsGreybox.Should().BeFalse();
        viewport.IsComposition.Should().BeTrue();
        viewport.Gizmo.MoveSnap.IsOn.Should().BeFalse("the snap is given back as it was");
        viewport.Scene.View.IsFlat.Should().BeFalse();
        viewport.GetDrawnMood().Should().BeNull();
        viewport.ToolRail.Groups.Count.Should().Be(1);
    }

    [Fact]
    public void AddsAShapeSnappedToTheGridAcrossAndSelectsIt()
    {
        ViewportViewModel viewport = _builder.Build();
        viewport.IsGreybox = true;
        AddEntry box = viewport.Tools.Entries[0];

        Entity? added = viewport.AddShape(box, new Vector3(1.12f, 0.3f, 2.38f));

        added.Should().NotBeNull();
        added!.Name.Should().Be("Box");
        viewport.Selection.Selected.Should().Be(added);
        Vector3 position = Entity.ReadPosition(added.Entry);
        position.Should().Be(new Vector3(1, 0.3f, 2.5f));
        viewport.Scene.HasComponent(added, "solid").Should().BeTrue();
    }

    [Fact]
    public void AShapesKeyAddsItOnTheGroundUnderThePivotOnlyInGreybox()
    {
        ViewportViewModel viewport = _builder.Build();
        viewport.Camera.LookAt(new Vector3(2, 3, -1), 0.5f, -0.4f, 10);

        viewport.KeyPressed(ViewportKey.B, ViewportButtons.None);
        Entity? inComposition = viewport.Scene.Find("Box");
        viewport.IsGreybox = true;
        viewport.KeyPressed(ViewportKey.B, ViewportButtons.None);

        inComposition.Should().BeNull();
        Entity box = viewport.Scene.Find("Box")!;
        Entity.ReadPosition(box.Entry).Should().Be(new Vector3(2, 0, -1));
    }

    [Fact]
    public void GreyboxsAddMenuListsTheToolsShapesUnderTheirHeading()
    {
        ViewportViewModel viewport = _builder.Build();
        viewport.IsGreybox = true;

        List<MenuChoice> choices = viewport.GetGreyboxChoices(new Vector3(4, 0, 0));
        choices[2].Run();

        choices.Count.Should().Be(5);
        choices[0].Name.Should().Be("Box");
        choices[0].Gesture.Should().Be("B");
        choices[0].Group.Should().Be("Add");
        choices[3].Name.Should().Be("Plane");
        choices[4].Name.Should().Be("Building");
        Entity wedge = viewport.Scene.Find("Wedge")!;
        Entity.ReadPosition(wedge.Entry).Should().Be(new Vector3(4, 0, 0));
    }

    [Fact]
    public void GreyboxsBuildingIsDrawnThenEnteredAndLeft()
    {
        ViewportViewModel viewport = _builder.Build();
        viewport.IsGreybox = true;
        List<MenuChoice> choices = viewport.GetGreyboxChoices(Vector3.Zero);
        viewport.Camera.LookAt(new Vector3(2, 0, 2), 0.4f, -0.9f, 14);

        choices[4].Run();
        ClickGround(viewport, 0, 0);
        ClickGround(viewport, 4, 0);
        ClickGround(viewport, 4, 4);
        viewport.ArchitectTools.ApplyDraw();
        viewport.ArchitectTools.ApplyDraw();

        viewport.IsArchitect.Should().BeTrue();
        viewport.TopName.Should().Be("Building 1");
        viewport.ArchitectTools.Parts.Should().NotBeEmpty();
        viewport.LeaveEntered();
        viewport.IsArchitect.Should().BeFalse();
        viewport.Scene.Find("Building 1").Should().NotBeNull();
    }

    [Fact]
    public void TheToolTabSetsTheThicknessOfEveryPickedWallAndShowsNoneWhileTheyDiffer()
    {
        ViewportViewModel viewport = _builder.Build();
        viewport.IsGreybox = true;
        List<MenuChoice> choices = viewport.GetGreyboxChoices(Vector3.Zero);
        viewport.Camera.LookAt(new Vector3(2, 0, 2), 0.4f, -0.9f, 14);
        choices[4].Run();
        ClickGround(viewport, 0, 0);
        ClickGround(viewport, 4, 0);
        ClickGround(viewport, 4, 4);
        viewport.ArchitectTools.ApplyDraw();
        viewport.ArchitectTools.ApplyDraw();
        ArchitectMode mode = viewport.Architect!;
        PlanWall first = mode.Storey.Walls[0];
        PlanWall second = mode.Storey.Walls[1];
        mode.PickWall(first.Id, false);
        mode.PickWall(second.Id, true);

        viewport.ArchitectTools.WallThickness = 0.4;
        double same = viewport.ArchitectTools.WallThickness;
        string name = viewport.ArchitectTools.PartTitle;
        mode.Storey.FindWall(first.Id)!.Thickness = 0.5f;

        mode.Storey.FindWall(first.Id)!.Thickness.Should().Be(0.5f);
        mode.Storey.FindWall(second.Id)!.Thickness.Should().Be(0.4f);
        same.Should().BeApproximately(0.4, 1e-6);
        name.Should().Be("2 walls");
        double.IsNaN(viewport.ArchitectTools.WallThickness).Should().BeTrue("the picked walls differ, so the field shows none");
    }

    [Fact]
    public void ADoorIsShownAtItsOpeningAndCantBeDeletedOrDuplicatedInComposition()
    {
        ViewportViewModel viewport = _builder.Build(Hall + ", " + Gate);
        EditorScene scene = viewport.Scene;
        Entity gate = scene.Find("Gate")!;
        Entity hall = scene.Find("Hall")!;
        int count = scene.Entities.Count;
        viewport.Selection.Select(gate);

        viewport.DeleteSelected();
        viewport.DuplicateSelected();

        scene.Find("Gate").Should().NotBeNull("doors are added and removed in the Architect");
        scene.Entities.Count.Should().Be(count);
        scene.View.IsPlacedByGame(gate.Id).Should().BeTrue();
        scene.View.IsPlacedByGame(hall.Id).Should().BeFalse();
        scene.View.IsDrawn(gate.Id).Should().BeTrue("its frame is made under it");
        scene.View.IsDrawn(hall.Id).Should().BeTrue("its walls are made under it");
        Transform shown = ScenePlacement.GetShown(scene, gate);
        shown.Position.X.Should().BeApproximately(6, 0.2f, "the building stands it in its opening");
        shown.Position.Z.Should().BeApproximately(2, 0.01f);
        Bounds box;
        scene.View.TryGetShownBox(hall.Id, out box).Should().BeTrue();
        (box.Max.X - box.Min.X).Should().BeGreaterThan(6, "the box holds every wall");
    }

    [Fact]
    public void AWindowWithItsGlassOffStaysAWindowAndADoorsLeafWindowIsSet()
    {
        ViewportViewModel viewport = _builder.Build(Hall);
        Entity hall = viewport.Scene.Find("Hall")!;
        viewport.EnterArchitect(hall).Should().BeTrue();
        ArchitectToolsViewModel tools = viewport.ArchitectTools;
        tools.Choose(ArchitectToolType.Opening);

        tools.KindIndex = ArchitectToolsViewModel.WindowKind;
        tools.WindowGlass = false;
        int kind = tools.KindIndex;
        bool showsGlass = tools.ShowsWindowGlass;
        tools.KindIndex = ArchitectToolsViewModel.DoorKind;
        tools.HasLeafWindow = true;

        kind.Should().Be(ArchitectToolsViewModel.WindowKind, "turning the glass off leaves a window, not a doorway");
        showsGlass.Should().BeTrue("so the glass can be turned on again");
        tools.HasLeafWindow.Should().BeTrue();
        viewport.Architect!.EditedOpening!.Door!.WindowWidth.Should().BeGreaterThan(0);
    }

    [Fact]
    public void TheToolTabsRailBringsForwardThePickedPartOrTheToolInHand()
    {
        ViewportViewModel viewport = _builder.Build(Hall);
        Entity hall = viewport.Scene.Find("Hall")!;
        viewport.EnterArchitect(hall).Should().BeTrue();
        ArchitectToolsViewModel tools = viewport.ArchitectTools;
        ArchitectMode mode = viewport.Architect!;

        mode.PickWall(mode.Storey.Walls[0].Id, false);
        tools.Refresh();
        ArchitectTabType picked = tools.Tab;
        bool storeyHidden = !tools.IsStoreyTab;
        tools.Choose(ArchitectToolType.Opening);
        tools.Refresh();
        ArchitectTabType drafting = tools.Tab;
        bool openingShown = tools.ShowsOpeningCards;
        tools.Tab = ArchitectTabType.Storey;

        picked.Should().Be(ArchitectTabType.Selected);
        storeyHidden.Should().BeTrue("the storey's card shows only on its own tab");
        drafting.Should().Be(ArchitectTabType.Tool, "the next opening's settings are the tool's");
        openingShown.Should().BeTrue();
        tools.ShowsOpeningCards.Should().BeFalse("the storey tab shows the storey alone");
        tools.Tabs.Should().Equal(ArchitectTabType.Tool, ArchitectTabType.Selected, ArchitectTabType.Storey);
    }

    private static void ClickGround(ViewportViewModel viewport, float x, float z)
    {
        Vector3 point = new Vector3(x, 0, z);
        System.Numerics.Vector2 pixel = viewport.Camera.Project(point, 640, 480);
        viewport.PointerMoved(pixel, 640, 480);
        viewport.PointerPressed(pixel, 640, 480);
        viewport.PointerReleased();
    }

    [Fact]
    public void GreyboxPicksOnlyShapesAndLetsGoOfWhatIsNotOne()
    {
        ViewportViewModel viewport = _builder.Build(Crate + ", " + Block);
        viewport.Camera.LookAt(Vector3.Zero, 0.4f, -0.3f, 20);
        Vector2 middle = new Vector2(Size / 2f, Size / 2f);
        viewport.SelectAt(middle, Size, Size);
        Entity? inComposition = viewport.Selection.Selected;

        viewport.IsGreybox = true;
        Entity? kept = viewport.Selection.Selected;
        viewport.SelectAt(middle, Size, Size);

        inComposition.Should().NotBeNull();
        inComposition!.Name.Should().Be("Crate");
        kept.Should().BeNull("a mesh is not a shape");
        viewport.Selection.Selected!.Name.Should().Be("Block");
    }

    [Fact]
    public void GreyboxCannotBeEnteredWhilePlaying()
    {
        ViewportViewModel viewport = _builder.Build();
        viewport.Play();

        viewport.KeyPressed(ViewportKey.Tab, ViewportButtons.None, ChordModifiers.Ctrl);

        viewport.IsGreybox.Should().BeFalse();
        viewport.StopPlaying();
    }

    [Fact]
    public void ShadingIsGameInCompositionAndGreyboxInGreyboxAndEachModeKeepsItsPick()
    {
        ViewportViewModel viewport = _builder.Build();
        ViewportShading first = viewport.Shading;

        viewport.ChooseShading("Greybox");
        bool flatInComposition = viewport.Scene.View.IsFlat;
        bool workshopInComposition = viewport.GetDrawnMood() is not null;
        viewport.IsGreybox = true;
        ViewportShading greyboxFirst = viewport.Shading;
        viewport.ChooseShading("Game");
        bool flatInGreybox = viewport.Scene.View.IsFlat;
        bool workshopInGreybox = viewport.GetDrawnMood() is not null;
        viewport.IsGreybox = false;
        ViewportShading compositionAgain = viewport.Shading;
        viewport.IsGreybox = true;

        first.Should().Be(ViewportShading.Game);
        flatInComposition.Should().BeTrue();
        workshopInComposition.Should().BeTrue();
        greyboxFirst.Should().Be(ViewportShading.Greybox);
        flatInGreybox.Should().BeFalse();
        workshopInGreybox.Should().BeFalse();
        compositionAgain.Should().Be(ViewportShading.Greybox);
        viewport.Shading.Should().Be(ViewportShading.Game);
        viewport.IsGameShading.Should().BeTrue();
        viewport.GreyboxShading.Should().Be(ViewportShading.Game);
        viewport.CompositionShading.Should().Be(ViewportShading.Greybox);
    }

    [Fact]
    public void ADoubleClickOnABuildingInCompositionSwitchesToGreyboxAndItStaysAfter()
    {
        ViewportViewModel viewport = _builder.Build();
        viewport.IsGreybox = true;
        List<MenuChoice> choices = viewport.GetGreyboxChoices(Vector3.Zero);
        viewport.Camera.LookAt(new Vector3(2, 0, 2), 0.4f, -0.9f, 14);
        choices[4].Run();
        ClickGround(viewport, 0, 0);
        ClickGround(viewport, 4, 0);
        ClickGround(viewport, 4, 4);
        viewport.ArchitectTools.ApplyDraw();
        viewport.ArchitectTools.ApplyDraw();
        viewport.LeaveEntered();
        viewport.IsGreybox = false;
        Entity building = viewport.Scene.Find("Building 1")!;

        bool entered = viewport.EnterArchitect(building);
        bool greybox = viewport.IsGreybox;
        viewport.LeaveEntered();

        entered.Should().BeTrue();
        greybox.Should().BeTrue();
        viewport.IsGreybox.Should().BeTrue();
    }

    [Fact]
    public void ACharacterOpenedOverABuildingHidesItAndLeavingTheCharacterGoesBackToTheBuildingAsItWas()
    {
        ViewportViewModel viewport = _builder.Build(Hall);
        Entity hall = viewport.Scene.Find("Hall")!;
        viewport.EnterArchitect(hall).Should().BeTrue();
        ArchitectMode building = viewport.Architect!;
        viewport.Camera.LookAt(new Vector3(1, 0, 2), 0.3f, -0.4f, 7);
        Vector3 pivot = viewport.Camera.Pivot;

        _builder.OpenCharacter(viewport);
        bool hidden = viewport.Architect is null;
        bool greybox = viewport.IsGreybox;
        string path = JoinPath(viewport);
        string top = viewport.TopName;
        bool bar = viewport.ShowsEditorBar;
        viewport.KeyPressed(ViewportKey.Escape, ViewportButtons.None);

        hidden.Should().BeTrue("the character's editor stacks on top and hides the building's");
        greybox.Should().BeFalse();
        path.Should().Be("Yard > Hall");
        top.Should().Be("Bird");
        bar.Should().BeTrue();
        viewport.Architect.Should().BeSameAs(building, "Escape pops only the character");
        viewport.IsGreybox.Should().BeTrue();
        viewport.Selection.Selected.Should().BeSameAs(hall);
        Vector3 back = viewport.Camera.Pivot;
        back.X.Should().BeApproximately(pivot.X, 0.001f);
        back.Z.Should().BeApproximately(pivot.Z, 0.001f);
        JoinPath(viewport).Should().Be("Yard");
        viewport.TopName.Should().Be("Hall");
    }

    [Fact]
    public void AClickOnTheScenesNameInTheBarLeavesEveryEditorOverIt()
    {
        ViewportViewModel viewport = _builder.Build(Hall);
        Entity hall = viewport.Scene.Find("Hall")!;
        viewport.EnterArchitect(hall).Should().BeTrue();
        _builder.OpenCharacter(viewport);

        viewport.LeaveTo(0);

        viewport.IsCreating.Should().BeFalse();
        viewport.Architect.Should().BeNull();
        viewport.StackDepth.Should().Be(0);
        viewport.ShowsEditorBar.Should().BeFalse();
    }

    private static string JoinPath(ViewportViewModel viewport)
    {
        string joined = string.Empty;
        IReadOnlyList<EditorPathStep> path = viewport.EditorPath;
        for (int index = 0; index < path.Count; index++)
        {
            if (index > 0)
            {
                joined = joined + " > ";
            }

            joined = joined + path[index].Name;
        }

        return joined;
    }
}
