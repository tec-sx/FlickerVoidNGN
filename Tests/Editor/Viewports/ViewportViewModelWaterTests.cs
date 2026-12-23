using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Landscape;
using Straylight.Editor.Core.Menus;
using Straylight.Editor.Core.Water;
using Straylight.Editor.Viewports;
using Straylight.Extensions.Water;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Tests.Viewports;

[Collection(GameCollection.Name)]
public sealed class ViewportViewModelWaterTests : IDisposable
{
    private readonly ViewportViewModelLandscapeTestsBuilder _builder = new ViewportViewModelLandscapeTestsBuilder();

    [Fact]
    public void TheRailHasWaterAfterTheGroundsGroupsWithRiverLakeAndSea()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();

        IReadOnlyList<ToolItem> groups = viewport.ToolRail.Groups[1].Items;
        groups[3].Command.Execute(null);

        groups.Select(item => item.Name).Should().Equal("Sculpt", "Paint", "Shape", "Water", "Foliage");
        viewport.LandscapeChips.Select(item => item.Name).Should().Equal("River", "Lake", "Sea");
        viewport.Landscape.Tool!.Name.Should().Be("River");
        viewport.LandscapeTools.Panel.Should().BeOfType<WaterToolSettings>().Which.IsRiver.Should().BeTrue();
    }

    [Fact]
    public void ClicksLayARiverThatCutsItsBedAndUndoGivesTheGroundBack()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();
        _builder.Press(ViewportKey.R);

        _builder.ClickAt(new Vector3(-10, 0, 0));
        bool early = viewport.Scene.Find("River") is not null;
        _builder.ClickAt(new Vector3(10, 0, 0));
        Entity river = viewport.Scene.Find("River")!;
        float cut = _builder.FindHeight();
        JsonNode row = river.Entry["water"]!.DeepClone();
        viewport.Scene.History.Undo();
        viewport.Scene.ShowChanges();
        _builder.Update();

        early.Should().BeFalse("a river has two points at least");
        row["shape"]!.GetValue<string>().Should().Be("river");
        row["points"]!.AsArray().Count.Should().Be(2);
        row["points"]![0]!.AsArray().Count.Should().Be(6, "a place, a width, a depth and a speed");
        cut.Should().BeApproximately(-0.8f, 0.1f);
        _builder.FindHeight().Should().BeApproximately(0, 0.001f);
        viewport.Scene.Find("River").Should().BeNull();
    }

    [Fact]
    public void ARiverNeverClimbsWhereItsNextPointIsHigher()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();
        _builder.Shape(Slope);
        _builder.Press(ViewportKey.R);

        _builder.ClickAt(new Vector3(4, 1, 0));
        _builder.ClickAt(new Vector3(-8, -2, 0));
        _builder.ClickAt(new Vector3(-8, -2, 6));
        _builder.ClickAt(new Vector3(6, 1.5f, 8));

        LandscapePointsTool tool = (LandscapePointsTool)viewport.Landscape.Tool!;
        tool.Points.Select(point => MathF.Round(point.Place.Y, 1)).Should().Equal(1, -2, -2, -2);
        viewport.Scene.Find("River")!.Entry["water"]!["points"]!.AsArray().Count.Should().Be(4);
    }

    [Fact]
    public void TheMarksOfTheHotPointSetItsWidthDepthAndSpeedEachInOneStep()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();
        _builder.LookDown(40);
        _builder.Press(ViewportKey.R);
        _builder.ClickAt(new Vector3(-12, 0, 0));
        _builder.ClickAt(new Vector3(0, 0, 0));
        _builder.ClickAt(new Vector3(12, 0, 0));
        _builder.ClickAt(new Vector3(0, 0, 0));
        RiverTool tool = (RiverTool)viewport.Landscape.Tool!;
        int steps = _builder.CountSteps();
        viewport.Selection.Select(viewport.Scene.Find("River"));
        _builder.ClickAt(new Vector3(0, 0, 0));
        tool.Hot.Should().Be(1);

        _builder.DragAt(new Vector3(0, 0, 2.5f), new Vector3(0, 0, 4));
        tool.Hot.Should().Be(1);
        tool.Points[1].Width.Should().BeApproximately(8, 0.2f);
        float pixel = viewport.Landscape.GetPixel(Vector3.Zero);
        _builder.DragAt(new Vector3(0, -0.8f - (22 * pixel), 0), new Vector3(0, -2 - (22 * pixel), 0));
        _builder.DragAt(new Vector3(64 * pixel, 0, 0), new Vector3(108 * pixel, 0, 0));

        tool.Hot.Should().Be(1);
        LandscapePoint point = tool.Points[1];
        point.Width.Should().BeApproximately(8, 0.2f);
        point.Depth.Should().BeApproximately(2, 0.1f);
        point.Speed.Should().BeApproximately(3, 0.1f);
        tool.Points[0].Width.Should().Be(5);
        tool.Points[2].Speed.Should().Be(1);
        _builder.CountSteps().Should().Be(steps + 3, "a click on a point changes nothing");
    }

    [Fact]
    public void AClickInAHollowFillsItAndADragOfItsArrowMovesTheShore()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();
        _builder.Shape(ViewportViewModelLandscapeTestsBuilder.Bowl);
        _builder.Press(ViewportKey.L);

        _builder.ClickAt(new Vector3(0, -5, 0));
        Entity lake = viewport.Scene.Find("Lake")!;
        LakeTool tool = (LakeTool)viewport.Landscape.Tool!;
        float level = tool.Level;
        float area = tool.Area;
        int steps = _builder.CountSteps();
        _builder.DragAt(new Vector3(0, -4, 0), new Vector3(0, -2, 0));

        level.Should().BeApproximately(-4, 0.05f, "a metre over the ground clicked");
        area.Should().BeInRange(MathF.PI * 16, MathF.PI * 36);
        lake.Entry["water"]!["carve"]!.GetValue<bool>().Should().BeFalse("the hollow is its basin");
        tool.Level.Should().BeApproximately(-2, 0.1f);
        tool.Area.Should().BeInRange(MathF.PI * 144 * 0.95f, MathF.PI * 13.6f * 13.6f);
        tool.Deepest.Should().BeApproximately(3, 0.3f);
        _builder.CountSteps().Should().Be(steps + 1);
    }

    [Fact]
    public void OnOpenGroundClicksDrawALakesShoreAndItsBasinIsDug()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();
        _builder.Press(ViewportKey.L);

        _builder.ClickAt(new Vector3(-10, 0, -8));
        _builder.ClickAt(new Vector3(10, 0, -8));
        bool early = viewport.Scene.Find("Lake") is not null;
        _builder.ClickAt(new Vector3(0, 0, 10));

        early.Should().BeFalse();
        JsonNode row = viewport.Scene.Find("Lake")!.Entry["water"]!;
        row["outline"]!.AsArray().Count.Should().Be(3);
        row["carve"]!.GetValue<bool>().Should().BeTrue();
        _builder.FindHeight().Should().BeApproximately(-2, 0.2f);
    }

    [Fact]
    public void ASceneGetsOneSeaThatComesToTheHeightClicked()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();
        _builder.Shape(Slope);
        viewport.TakeLandscapeTool(viewport.Tools.Landscape.Groups[3].Tools[2]);

        _builder.ClickAt(new Vector3(-4, -1, 0));
        SeaTool tool = (SeaTool)viewport.Landscape.Tool!;
        float first = tool.Level;
        _builder.ClickAt(new Vector3(8, 2, -8));

        first.Should().BeApproximately(-1, 0.05f);
        tool.Level.Should().BeApproximately(2, 0.05f);
        viewport.Scene.Entities.Count(entity => entity.Entry["water"] is not null).Should().Be(1);
    }

    [Fact]
    public void TheSeaClickedIsWaterOfTheGameAndTheInspectorCallsItSo()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();
        _builder.Shape(Slope);
        viewport.TakeLandscapeTool(viewport.Tools.Landscape.Groups[3].Tools[2]);

        // Hiding an entity loads the scene again.
        _builder.ClickAt(new Vector3(-4, -1, 0));
        _builder.ClickAt(new Vector3(8, 2, -8));
        viewport.Scene.SetHidden([viewport.Scene.Find("Lamp")!], true);
        viewport.Scene.ShowChanges();
        _builder.Update();
        WaterExtension? waters;
        viewport.Scene.Game.Modules.TryGet(out waters);
        Entity sea = viewport.Scene.Find("Sea")!;
        ComponentViewModel shown = new ComponentViewModel(viewport.Scene, sea, "water", (_, _, _) => []);
        float level;

        waters!.Waters.TryGetLevel(8, -8, out level, out _).Should().BeTrue();
        level.Should().BeApproximately(2, 0.05f);
        ((WaterViewModel)shown.Body).Shape.Should().Be("Sea");
    }

    [Fact]
    public void WaterChosenInTheOutlinerBringsItsToolUpButAClickInTheViewDoesNot()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();
        _builder.Press(ViewportKey.R);
        _builder.ClickAt(new Vector3(-10, 0, 0));
        _builder.ClickAt(new Vector3(10, 0, 0));
        _builder.Press(ViewportKey.L);
        _builder.ClickAt(new Vector3(-10, 0, -20));
        _builder.ClickAt(new Vector3(10, 0, -20));
        _builder.ClickAt(new Vector3(0, 0, -10));
        _builder.Press(ViewportKey.U);

        viewport.Selection.Select(viewport.Scene.Find("River"));
        string river = viewport.Landscape.Tool!.Name;
        viewport.Selection.Select(viewport.Scene.Find("Lake"));
        string lake = viewport.Landscape.Tool!.Name;
        viewport.Selection.Select(viewport.Scene.Find("Lamp"));

        river.Should().Be("River");
        lake.Should().Be("Lake");
        viewport.Landscape.Tool!.Name.Should().Be("Lake", "a lamp has no tool");
        viewport.ModeType.Should().Be(Straylight.Editor.Core.Viewports.ViewportModeType.Landscape);
    }

    [Fact]
    public void ALookIsChosenFromThoseOfTheContent()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();
        _builder.Press(ViewportKey.R);
        WaterToolSettings panel = (WaterToolSettings)viewport.LandscapeTools.Panel!;
        string start = panel.LookName;
        _builder.ClickAt(new Vector3(-10, 0, 0));
        _builder.ClickAt(new Vector3(10, 0, 0));

        panel.Looks.Single(look => look.Name == "Sewage").Choose();

        start.Should().Be("Mountain River");
        panel.Looks.Select(look => look.Name).Should().Contain(["Calm Lake", "City Canal", "Grey Sea", "Mountain River", "Sewage", "Swamp"]);
        panel.LookName.Should().Be("Sewage");
        viewport.Scene.Find("River")!.Entry["water"]!["look"]!.GetValue<string>().Should().EndWith("Sewage.slwater");
    }

    [Fact]
    public void ARiversWidthWithNoPointHotIsForAllOfItAndKeepsTheirDepths()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();
        _builder.Press(ViewportKey.R);
        _builder.ClickAt(new Vector3(-10, 0, 0));
        _builder.ClickAt(new Vector3(10, 0, 0));
        RiverTool tool = (RiverTool)viewport.Landscape.Tool!;
        WaterToolSettings panel = tool.Settings;
        panel.Depth = 2;
        Entity river = viewport.Scene.Find("River")!;
        viewport.Selection.Select(null);
        _builder.Update();
        viewport.Selection.Select(river);
        _builder.Update();

        panel.Width = 9;

        tool.Hot.Should().Be(-1);
        tool.Points.Select(point => point.Width).Should().Equal(9, 9);
        tool.Points.Select(point => point.Depth).Should().Equal(0.8f, 2);
    }

    [Fact]
    public void ARoadIsWiderAtOnePointOnly()
    {
        ViewportViewModel viewport = _builder.BuildWithGround();
        _builder.Press(ViewportKey.I);
        _builder.ClickAt(new Vector3(-12, 0, 0));
        _builder.ClickAt(new Vector3(0, 0, 0));
        _builder.ClickAt(new Vector3(12, 0, 0));
        Entity road = viewport.Scene.Find("Road")!;
        bool plain = road.Entry["terrainPath"]!["widths"] is null;

        ((TerrainRoadTool)viewport.Landscape.Tool!).Settings.Width = 11;

        plain.Should().BeTrue("a road as wide all along has one width");
        road.Entry["terrainPath"]!["widths"]!.AsArray().Select(width => width!.GetValue<double>()).Should().Equal(5, 5, 11);
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    private static float Slope(float x, float z)
    {
        return x * 0.25f;
    }
}
