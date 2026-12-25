using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Assets;
using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Landscape;
using Straylight.Editor.Core.Menus;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Viewports;
using Straylight.Editor.Viewports;
using Straylight.Extensions.Terrain.Ground;
using Straylight.Framework.Rules;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Tests.Viewports;

public sealed class ViewportViewModelLandscapeTests : IDisposable
{
    private readonly ViewportViewModelLandscapeTestsBuilder _builder = new ViewportViewModelLandscapeTestsBuilder();

    [Fact]
    public void CtrlTabGoesThroughTheFourModesAndShiftGoesBack()
    {
        ViewportViewModel viewport = _builder.Build();
        List<ViewportModeType> seen = new List<ViewportModeType>();

        for (int i = 0; i < 4; i++)
        {
            _builder.Press(ViewportKey.Tab, ChordModifiers.Ctrl);
            seen.Add(viewport.ModeType);
        }

        _builder.Press(ViewportKey.Tab, ChordModifiers.Ctrl | ChordModifiers.Shift);
        seen.Add(viewport.ModeType);
        _builder.Press(ViewportKey.Tab, ChordModifiers.Ctrl | ChordModifiers.Shift);

        seen.Should().Equal(ViewportModeType.Greybox, ViewportModeType.Landscape, ViewportModeType.Paint, ViewportModeType.Composition, ViewportModeType.Paint);
        viewport.IsLandscape.Should().BeTrue();
        viewport.Scene.View.IsFlat.Should().BeFalse("Landscape shows the scene as the game draws it");
        viewport.Mode.Should().BeSameAs(viewport.Landscape);
    }

    [Fact]
    public void TheRailHasAButtonForEachGroupAndTheStripTheToolsOfTheChosenOne()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();

        IReadOnlyList<ToolItem> groups = viewport.ToolRail.Groups[1].Items;
        groups[1].Command.Execute(null);

        groups.Select(item => item.Name).Should().Equal("Sculpt", "Paint", "Shape", "Water", "Foliage");
        viewport.ToolChips.Select(item => item.Name).Should().Equal("Paint", "Tone", "Damp");
        viewport.ToolChips[0].IsActive.Should().BeTrue();
        viewport.ToolChips[0].Tip.Should().StartWith("Paint (P)\n");
        viewport.ToolRail.Groups[1].Items[1].IsActive.Should().BeTrue();
        viewport.ShowsToolStrip.Should().BeTrue();
        viewport.ShowsGizmoBar.Should().BeFalse("no tool follows the gizmo's axes and snap");
    }

    [Fact]
    public void ANewSceneGetsAGroundInTwoClicksWithRaiseInHand()
    {
        ViewportViewModel viewport = _builder.Build();

        viewport.ChooseLandscape();
        LandscapeTabType first = viewport.LandscapeTools.Tab;
        viewport.LandscapeTools.CreateGround();

        first.Should().Be(LandscapeTabType.Ground);
        Entity ground = viewport.Scene.Find("Ground")!;
        ground.Entry["terrain"]!["file"]!.GetValue<string>().Should().Be("Scenes/Yard.slterrain");
        _builder.Table.HasGround.Should().BeTrue();
        _builder.Table.Head.Material.Should().Be("Materials/Ground/Yard.slmat");
        _builder.Table.LayerNames.Length.Should().Be(6);
        _builder.Table.Box.Min.X.Should().Be(-256);
        viewport.Landscape.Tool!.Name.Should().Be("Raise");
        viewport.LandscapeTools.Tab.Should().Be(LandscapeTabType.Tool);
        viewport.LandscapeTools.CreateGround();
        viewport.Toasts.Items.Count.Should().Be(1, "a scene has one ground");
    }

    [Fact]
    public void UndoingTheGroundPutsItsToolDownAndOffersToCreateOneAgain()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();

        viewport.Scene.History.Undo();
        viewport.Scene.ShowChanges();
        viewport.Scene.Game.RunFrame();
        viewport.FrameDrawn();

        viewport.Landscape.Ground.Table.Should().BeNull();
        viewport.Landscape.Tool.Should().BeNull();
        viewport.LandscapeTools.Tab.Should().Be(LandscapeTabType.Ground);
    }

    [Fact]
    public void AToolThatNeedsAGroundSaysSoWhereThereIsNone()
    {
        ViewportViewModel viewport = _builder.Build();
        viewport.ChooseLandscape();

        _builder.Press(ViewportKey.U);

        viewport.Landscape.Tool.Should().BeNull();
        viewport.Toasts.Items.Count.Should().Be(1);
    }

    [Fact]
    public void HoldingRaiseLiftsTheGroundAsOneUndoStepWithoutLoadingTheSceneAgain()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();
        int generation = _builder.Table.Generation;

        _builder.Hold(ViewportViewModelLandscapeTestsBuilder.Middle, 0.5f);
        viewport.PointerReleased();
        float raised = _builder.FindHeight();
        viewport.Scene.History.Undo();
        viewport.Scene.ShowChanges();
        float undone = _builder.FindHeight();
        viewport.Scene.History.Redo();
        viewport.Scene.ShowChanges();
        float redone = _builder.FindHeight();

        raised.Should().BeApproximately(2, 0.3f, "half a second at half strength of 8 m a second");
        undone.Should().BeApproximately(0, 0.001f);
        redone.Should().Be(raised);
        _builder.Table.Generation.Should().Be(generation);
    }

    [Fact]
    public void TheGroundStaysAsSculptedWhenTheSceneIsLoadedAgain()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();
        int generation = _builder.Table.Generation;
        _builder.Hold(ViewportViewModelLandscapeTestsBuilder.Middle, 0.5f);
        viewport.PointerReleased();
        float raised = _builder.FindHeight();

        viewport.Scene.ShowAgain();
        viewport.Scene.ShowChanges();

        _builder.Table.Generation.Should().NotBe(generation);
        _builder.FindHeight().Should().BeApproximately(raised, 0.001f);
    }

    [Fact]
    public void EscapeTakesTheStrokeBackThenPutsTheToolDownThenLetsTheSelectionGo()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();
        viewport.Selection.Select(viewport.Scene.Find("Lamp"));
        _builder.Hold(ViewportViewModelLandscapeTestsBuilder.Middle, 0.5f);

        _builder.Press(ViewportKey.Escape);
        bool still = viewport.Landscape.Tool is not null;
        float height = _builder.FindHeight();
        _builder.Press(ViewportKey.Escape);
        bool put = viewport.Landscape.Tool is null;
        bool selected = viewport.Selection.Selected is not null;
        _builder.Press(ViewportKey.Escape);

        still.Should().BeTrue();
        height.Should().BeApproximately(0, 0.001f);
        put.Should().BeTrue();
        selected.Should().BeTrue();
        viewport.Selection.Selected.Should().BeNull();
        viewport.IsLandscape.Should().BeTrue();
    }

    [Fact]
    public void WithNoToolTheViewportsKeysWorkOnWhatIsSelectedAndElseTakeTools()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();
        _builder.Press(ViewportKey.Escape);
        viewport.Selection.Select(viewport.Scene.Find("Lamp"));

        _builder.Press(ViewportKey.X);
        bool deleted = viewport.Scene.Find("Lamp") is null;
        _builder.Press(ViewportKey.X);

        deleted.Should().BeTrue();
        viewport.Landscape.Tool!.Name.Should().Be("Hole");
    }

    [Fact]
    public void TheWheelAndTheBracketsSizeTheBrushAndFDragsIt()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();
        LandscapeMode mode = viewport.Landscape;
        mode.Radius = 10;

        viewport.Scroll(1, ChordModifiers.Ctrl).Should().BeTrue();
        float larger = mode.Radius;
        viewport.Scroll(-2, ChordModifiers.Shift).Should().BeTrue();
        _builder.Press(ViewportKey.BracketLeft);
        float back = mode.Radius;
        _builder.Press(ViewportKey.F);
        viewport.PointerMoved(ViewportViewModelLandscapeTestsBuilder.Middle + new Vector2(120, 0), 800, 600);
        float dragged = mode.Radius;
        _builder.Press(ViewportKey.Escape);

        larger.Should().BeApproximately(11, 0.01f);
        mode.Strength.Should().BeApproximately(0.4f, 0.001f);
        back.Should().BeApproximately(10, 0.01f);
        dragged.Should().BeApproximately(20, 0.01f, "120 pixels double it");
        mode.Radius.Should().BeApproximately(10, 0.01f, "Escape gives the size back");
        viewport.Scroll(1, ChordModifiers.None).Should().BeFalse("the wheel alone is the camera's");
        mode.Tool.Should().NotBeNull();
    }

    [Fact]
    public void ARoadIsLaidByClicksMovedByItsPointsAndTakenBackPointByPoint()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();
        _builder.Press(ViewportKey.I);
        Vector2 middle = ViewportViewModelLandscapeTestsBuilder.Middle;

        _builder.Click(middle);
        bool early = viewport.Scene.Find("Road") is not null;
        _builder.Click(middle + new Vector2(200, 0));
        Entity road = viewport.Scene.Find("Road")!;
        _builder.Click(middle + new Vector2(200, 150));
        int clicked = CountPoints(road);
        _builder.Click(middle + new Vector2(100, 0));
        int inserted = CountPoints(road);
        JsonNode before = road.Entry["terrainPath"]!["points"]![1]!.DeepClone();
        _builder.Drag(middle + new Vector2(100, 0), middle + new Vector2(100, -60));
        bool moved = !JsonNode.DeepEquals(before, road.Entry["terrainPath"]!["points"]![1]);
        _builder.Press(ViewportKey.Delete);
        int removed = CountPoints(road);
        viewport.Scene.History.Undo();

        early.Should().BeFalse("a road has two points at least");
        clicked.Should().Be(3);
        inserted.Should().Be(4, "a click on the line puts a point into it");
        moved.Should().BeTrue();
        removed.Should().Be(3);
        CountPoints(viewport.Scene.Find("Road")!).Should().Be(4);
    }

    [Fact]
    public void TabOnASelectedRoadTakesTheRoadTool()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();
        _builder.Press(ViewportKey.I);
        _builder.Click(ViewportViewModelLandscapeTestsBuilder.Middle);
        _builder.Click(ViewportViewModelLandscapeTestsBuilder.Middle + new Vector2(200, 0));
        _builder.Press(ViewportKey.Escape);
        _builder.Press(ViewportKey.Escape);

        viewport.Selection.Select(viewport.Scene.Find("Road"));
        _builder.Press(ViewportKey.Tab);

        viewport.Landscape.Tool!.Name.Should().Be("Road");
        viewport.IsLandscape.Should().BeTrue();
    }

    [Fact]
    public void AGroundGrowsByWholeTilesAndUndoGivesBackWhatATrimCut()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();
        _builder.Hold(ViewportViewModelLandscapeTestsBuilder.Middle, 0.5f);
        viewport.PointerReleased();
        float raised = _builder.FindHeight();
        LandscapeToolsViewModel panel = viewport.LandscapeTools;

        panel.West = 1;
        panel.Resize();
        viewport.Scene.ShowChanges();
        string grown = panel.GroundSize;
        float kept = _builder.FindHeight();
        panel.West = -3;
        panel.Resize();
        viewport.Scene.ShowChanges();
        string trimmed = panel.GroundSize;
        viewport.Scene.History.Undo();
        viewport.Scene.ShowChanges();

        grown.Should().Be("320 x 256 m");
        kept.Should().BeApproximately(raised, 0.001f, "what was there stays where it is in the world");
        trimmed.Should().Be("128 x 256 m");
        _builder.FindHeight().Should().BeApproximately(raised, 0.001f);
    }

    [Fact]
    public void AGroundTakenAwayByUndoHasNothingToSaveUntilItIsBack()
    {
        ViewportViewModel viewport = _builder.Build();
        UnsavedContent content = _builder.GiveContent();
        viewport.ChooseLandscape();
        viewport.LandscapeTools.SizeIndex = 0;
        viewport.LandscapeTools.CellIndex = 2;
        viewport.LandscapeTools.CreateGround();
        IReadOnlyList<string> made = content.UnsavedPaths;

        viewport.Scene.History.Undo();
        viewport.Scene.ShowChanges();
        IReadOnlyList<string> undone = content.UnsavedPaths;
        viewport.Scene.History.Redo();
        viewport.Scene.ShowChanges();

        made.Should().HaveCountGreaterThanOrEqualTo(2, "the ground and its material");
        undone.Should().BeEmpty();
        content.UnsavedPaths.Should().BeEquivalentTo(made);
        viewport.Landscape.Ground.Table.Should().NotBeNull();
    }

    [Fact]
    public void ALayersColourDraggedThroughManyIsOneUndoStep()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();
        LandscapeToolsViewModel panel = viewport.LandscapeTools;
        int hand = panel.LayerNumber;
        Vector3 before = _builder.Table.Layers[hand].Color;

        viewport.Scene.History.BeginGroup("Drag value");
        for (int i = 1; i <= 20; i++)
        {
            panel.LayerColor.Color = new Vector3(i / 20f, 0, 0);
        }

        viewport.Scene.History.EndGroup();
        Vector3 after = _builder.Table.Layers[hand].Color;
        viewport.Scene.History.Undo();

        after.X.Should().BeApproximately(1, 0.01f);
        _builder.Table.Layers[hand].Color.Should().Be(before);
    }

    [Fact]
    public void ALayersSurfaceIsATagThePanelShowsAndTakesAway()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();
        LandscapeToolsViewModel panel = viewport.LandscapeTools;
        int hand = panel.LayerNumber;
        TerrainLayer[] layers = _builder.Table.Layers.ToArray();
        layers[hand].Surface = viewport.Scene.Game.Tags.Declare("Surface.Moss");
        viewport.Landscape.Ground.SetLayers("Change surface", layers);
        panel.Refresh();
        string shown = string.Join(' ', panel.LayerSurface.Tags);

        panel.LayerSurface.RemoveCommand.Execute("Surface.Moss");
        bool isNone = _builder.Table.Layers[hand].Surface.IsNone;
        viewport.Scene.History.Undo();

        shown.Should().Be("Surface.Moss");
        isNone.Should().BeTrue();
        _builder.Table.Layers[hand].Surface.IsNone.Should().BeFalse();
    }

    [Fact]
    public void TheTilesBordersLieOverTheGroundWhileTheSwitchIsOn()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();
        viewport.Landscape.Choose(null);
        OverlayBuilder overlay = new OverlayBuilder();

        overlay.Begin(viewport.Camera, 720);
        viewport.Landscape.Draw(overlay);
        int before = overlay.Vertices.Length;
        viewport.LandscapeTools.ShowsTiles = true;
        viewport.Landscape.Draw(overlay);

        before.Should().Be(0);
        overlay.Vertices.Length.Should().BeGreaterThan(100);
    }

    [Fact]
    public void ATrimTooLargeToUndoIsRefused()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();
        viewport.Scene.History.MaxBytes = 1000;

        string problem;
        bool done = viewport.Landscape.Ground.Resize(-1, 0, 0, 0, out problem);

        done.Should().BeFalse();
        problem.Should().Contain("undo");
        _builder.Table.Head.TilesX.Should().Be(4);
        viewport.Landscape.Ground.Resize(1, 0, 0, 0, out problem).Should().BeTrue("growing cuts nothing");
    }

    [Fact]
    public void PaintLaysTheLayerItsDigitChose()
    {
        _builder.BuildWithGround();
        _builder.Press(ViewportKey.P);
        _builder.Press(ViewportKey.Three);

        _builder.Hold(ViewportViewModelLandscapeTestsBuilder.Middle, 1);
        _builder.Viewport.PointerReleased();
        _builder.Settle();

        int layer;
        Tag surface;
        _builder.Table.TryGetSurface(0, 0, out layer, out surface).Should().BeTrue();
        layer.Should().Be(2);
    }

    [Fact]
    public void TheCommandPaletteHasEveryToolAndAGroundToCreate()
    {
        ViewportViewModel viewport = _builder.Build();
        List<MenuChoice> choices = new List<MenuChoice>();

        viewport.AddLandscapeChoices(choices);

        List<string> names = choices.Select(choice => choice.Name).ToList();
        names.Should().Contain(["Landscape", "Create ground", "Raise", "Level", "Ramp", "Paint", "Road", "Area", "Stamp"]);
        names.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void AClickOnWaterInTheViewSelectsIt()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();
        _builder.Press(ViewportKey.R);
        _builder.ClickAt(new Vector3(-10, 0, 0));
        _builder.ClickAt(new Vector3(10, 0, 0));
        viewport.TakeTool(ViewportModeType.Landscape, null);
        viewport.Selection.Select(null);
        _builder.SettleWater().Count.Should().Be(1);
        viewport.Scene.View.Resize(ViewportViewModelLandscapeTestsBuilder.Width, ViewportViewModelLandscapeTestsBuilder.Height);

        _builder.ClickAt(new Vector3(5, 0, 0.5f));
        string? onWater = viewport.Selection.Selected?.Name;
        _builder.ClickAt(new Vector3(5, 0, 12));

        onWater.Should().Be("River");
        viewport.Selection.Selected!.Name.Should().Be("Ground");
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    private static int CountPoints(Entity road)
    {
        return road.Entry["terrainPath"]!["points"]!.AsArray().Count;
    }
}
