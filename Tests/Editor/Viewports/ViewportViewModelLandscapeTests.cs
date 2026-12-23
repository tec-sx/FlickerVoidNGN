using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Landscape;
using Straylight.Editor.Core.Menus;
using Straylight.Editor.Core.Viewports;
using Straylight.Editor.Viewports;
using Straylight.Framework.Rules;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Tests.Viewports;

[Collection(GameCollection.Name)]
public sealed class ViewportViewModelLandscapeTests : IDisposable
{
    private readonly ViewportViewModelLandscapeTestsBuilder _builder = new ViewportViewModelLandscapeTestsBuilder();

    [Fact]
    public void CtrlTabGoesThroughTheThreeModesAndShiftGoesBack()
    {
        ViewportViewModel viewport = _builder.Build();
        List<ViewportModeType> seen = new List<ViewportModeType>();

        for (int i = 0; i < 3; i++)
        {
            _builder.Press(ViewportKey.Tab, ChordModifiers.Ctrl);
            seen.Add(viewport.ModeType);
        }

        _builder.Press(ViewportKey.Tab, ChordModifiers.Ctrl | ChordModifiers.Shift);

        seen.Should().Equal(ViewportModeType.Greybox, ViewportModeType.Landscape, ViewportModeType.Composition);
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

        groups.Select(item => item.Name).Should().Equal("Sculpt", "Paint", "Shape", "Foliage");
        viewport.LandscapeChips.Select(item => item.Name).Should().Equal("Paint", "Tone", "Damp");
        viewport.LandscapeChips[0].IsActive.Should().BeTrue();
        viewport.LandscapeChips[0].Tip.Should().StartWith("Paint (P)\n");
        viewport.ToolRail.Groups[1].Items[1].IsActive.Should().BeTrue();
        viewport.ShowsLandscapeStrip.Should().BeTrue();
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

    public void Dispose()
    {
        _builder.Dispose();
    }

    private static int CountPoints(Entity road)
    {
        return road.Entry["terrainPath"]!["points"]!.AsArray().Count;
    }
}
