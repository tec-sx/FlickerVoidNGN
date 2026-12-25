using System;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Landscape;
using Straylight.Editor.Core.Viewports;
using Straylight.Editor.Game;
using Straylight.Editor.Viewports;
using Straylight.Extensions.Foliage.Placing;

namespace Straylight.Editor.Tests.Viewports;

public sealed class ViewportViewModelFoliageTests : IDisposable
{
    private static readonly Vector2 Beside = ViewportViewModelLandscapeTestsBuilder.Middle + new Vector2(120, 0);

    private readonly ViewportViewModelLandscapeTestsBuilder _builder = new ViewportViewModelLandscapeTestsBuilder();

    private FoliageDocument Plants => _builder.Mode.Plants;

    private FoliageToolSettings Settings => ((FoliageBrushTool)_builder.Mode.Tools.Groups.Single(group => group.Name == "Foliage").Tools[0]).Settings;

    [Fact]
    public void ThePaletteHasEveryPlantOfTheProjectWithTheFirstInHand()
    {
        Take(ViewportKey.B);

        Settings.Plants.Select(plant => plant.Name).Should().Equal("Grass", "Oak");
        Settings.Active!.Name.Should().Be("Grass");
        Settings.Chosen.Should().ContainSingle();
        Settings.Summary.Should().Be("none painted");
    }

    [Fact]
    public void TheFirstStrokeMakesAFieldBesideTheSceneAndOneUndoTakesItAway()
    {
        ViewportViewModel viewport = Take(ViewportKey.B);

        _builder.Drag(ViewportViewModelLandscapeTestsBuilder.Middle, Beside);
        int painted = Plants.Field!.Count;
        string path = Plants.Field.Path;
        int drawn = CountDrawn();
        viewport.Scene.History.Undo();
        FoliageField? undone = Plants.Field;
        viewport.Scene.History.Redo();

        path.Should().Be("Scenes/Yard.Foliage.slfield");
        painted.Should().BeGreaterThan(20);
        drawn.Should().Be(painted);
        undone.Should().BeNull();
        Plants.Field!.Count.Should().Be(painted);
        CountDrawn().Should().Be(painted);
    }

    [Fact]
    public void ASecondStrokeUndoneLeavesTheFirst()
    {
        ViewportViewModel viewport = Take(ViewportKey.B);
        _builder.Drag(ViewportViewModelLandscapeTestsBuilder.Middle, Beside);
        int first = Plants.Field!.Count;

        _builder.Drag(Beside, Beside + new Vector2(160, 0));
        int second = Plants.Field!.Count;
        viewport.Scene.History.Undo();

        second.Should().BeGreaterThan(first);
        Plants.Field!.Count.Should().Be(first);
        CountDrawn().Should().Be(first);
    }

    [Fact]
    public void SeveralPlantsArePaintedAtOnceAndEraseTakesOnlyThoseInHand()
    {
        Take(ViewportKey.B);
        Settings.Plants[1].ToggleCommand.Execute(null);
        PlantRule rule = Settings.Active!.Rule;
        rule.Spacing = 3;
        Settings.SetRule(Settings.Active, in rule);
        _builder.Drag(ViewportViewModelLandscapeTestsBuilder.Middle, Beside);
        int[] both = CountEntries();

        Settings.Plants[0].ToggleCommand.Execute(null);
        Settings.Plants[0].ToggleCommand.Execute(null);
        Settings.Chosen.Should().ContainSingle().Which.Name.Should().Be("Oak");
        _builder.Press(ViewportKey.E);
        _builder.Drag(ViewportViewModelLandscapeTestsBuilder.Middle, Beside);
        int[] left = CountEntries();

        both[0].Should().BeGreaterThan(0);
        both[1].Should().BeGreaterThan(0);
        left[0].Should().Be(both[0]);
        left[1].Should().Be(0);
    }

    [Fact]
    public void ThinLeavesAShareAndEscapeInAStrokeLeavesAll()
    {
        Take(ViewportKey.B);
        _builder.Viewport.Landscape.Strength = 1;
        _builder.Drag(ViewportViewModelLandscapeTestsBuilder.Middle, Beside);
        int all = Plants.Field!.Count;
        _builder.Viewport.Landscape.Strength = 0.5f;
        _builder.Press(ViewportKey.T);

        _builder.Hold(ViewportViewModelLandscapeTestsBuilder.Middle, 0.1f);
        int during = Plants.Field!.Count;
        _builder.Press(ViewportKey.Escape);
        int cancelled = Plants.Field!.Count;
        _builder.Drag(ViewportViewModelLandscapeTestsBuilder.Middle, Beside);

        during.Should().BeLessThan(all);
        cancelled.Should().Be(all);
        Plants.Field!.Count.Should().BeInRange(all / 4, (all * 9) / 10);
    }

    [Fact]
    public void EveryToolOfTheLandscapeAndEveryGroupHasItsIcon()
    {
        ViewportViewModel viewport = _builder.Build();

        foreach (ModeToolGroup group in viewport.Tools.Landscape.Groups)
        {
            LucideIcons.Find(group.Icon).Should().NotBeNull(group.Name + " is a button of its icon alone");
            foreach (LandscapeTool tool in group.Tools)
            {
                LucideIcons.Find(tool.Icon).Should().NotBeNull(tool.Name + " has one before its name");
            }
        }
    }

    [Fact]
    public void ThePlantsPaletteComesBeforeTheBrushsRowsWhichFold()
    {
        Take(ViewportKey.B);
        LandscapeToolsViewModel tools = _builder.Viewport.LandscapeTools;
        bool atFirst = tools.IsBrushOpen;
        tools.IsBrushOpen = true;
        _builder.Press(ViewportKey.U);
        tools.IsBrushOpen = false;
        _builder.Press(ViewportKey.B);

        atFirst.Should().BeFalse();
        tools.IsBrushOpen.Should().BeTrue("the plants' brushes keep it apart from the ground's");
    }

    [Fact]
    public void ABoxDraggedOverBareGroundPicksThePlantsInIt()
    {
        Take(ViewportKey.G);
        Vector2 middle = ViewportViewModelLandscapeTestsBuilder.Middle;
        _builder.Click(middle);
        _builder.Click(middle + new Vector2(60, 0));
        _builder.Click(middle + new Vector2(200, 0));

        _builder.Press(ViewportKey.Q);
        FoliageSelectTool select = (FoliageSelectTool)_builder.Mode.Tool!;
        _builder.Drag(middle + new Vector2(-60, -60), middle + new Vector2(110, 60));
        int boxed = select.Picked.Count;
        _builder.Drag(middle + new Vector2(120, -60), middle + new Vector2(130, 60));

        boxed.Should().Be(2);
        select.Picked.Count.Should().Be(0, "a box round nothing lets go of them");
        Plants.Field!.Count.Should().Be(3);
    }

    [Fact]
    public void SingleStandsOnePlantOfTheSizeSetThatSelectPicksMovesAndDeletes()
    {
        Take(ViewportKey.G);
        Settings.Plants[1].ToggleCommand.Execute(null);
        Settings.SingleScale = 1.5;
        _builder.Click(ViewportViewModelLandscapeTestsBuilder.Middle);
        FieldCopy placed = Single();

        _builder.Press(ViewportKey.Q);
        FoliageSelectTool select = (FoliageSelectTool)_builder.Mode.Tool!;
        _builder.Drag(ViewportViewModelLandscapeTestsBuilder.Middle, Beside);
        Vector3 moved = select.Picked[0].Place;
        select.SetScale(2);
        double scale = select.ReadScale();
        _builder.Press(ViewportKey.Delete);
        int deleted = Plants.Field!.Count;
        _builder.Viewport.Scene.History.Undo();

        placed.IsByHand.Should().BeTrue();
        placed.GetScale().Should().BeApproximately(1.5f, 0.02f);
        moved.Length().Should().BeGreaterThan(1);
        scale.Should().BeApproximately(2, 0.02);
        deleted.Should().Be(0);
        Plants.Field!.Count.Should().Be(1);
    }

    [Fact]
    public void PlantsPickedAreMadeThePlantInHand()
    {
        Take(ViewportKey.G);
        _builder.Click(ViewportViewModelLandscapeTestsBuilder.Middle);
        _builder.Press(ViewportKey.Q);
        _builder.Click(ViewportViewModelLandscapeTestsBuilder.Middle);
        Settings.Plants[1].ToggleCommand.Execute(null);

        Settings.ReplacePickedCommand.Execute(null);

        PlantRule[] palette = Plants.GetRules(Plants.FindEntity());
        palette[Single().Entry].Plant.Should().Be("Foliage/Oak.slfoliage");
    }

    [Fact]
    public void AnAreaDrawnByItsOutlineIsFilledWithThePlantsInHand()
    {
        ViewportViewModel viewport = Take(ViewportKey.H);
        Vector2 middle = ViewportViewModelLandscapeTestsBuilder.Middle;

        _builder.Click(middle + new Vector2(-150, -80));
        _builder.Click(middle + new Vector2(150, -80));
        _builder.Click(middle + new Vector2(0, 120));
        SceneEntity area = viewport.Scene.Selection.Selected!;
        int grass = CountDrawn();
        Settings.Plants[1].ToggleCommand.Execute(null);
        PlantRule[] rules = Plants.GetRules(area);

        JsonObject row = (JsonObject)area.Entry[FoliageDocument.AreaKind]!;
        row["shape"]!.GetValue<string>().Should().Be("outline");
        row["outline"]!.AsArray().Should().HaveCount(3);
        grass.Should().BeGreaterThan(20);
        rules.Select(rule => rule.Plant).Should().Equal("Foliage/Grass.slfoliage", "Foliage/Oak.slfoliage");
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    private ViewportViewModel Take(ViewportKey key)
    {
        ViewportViewModel viewport = _builder.BuildWithGround();
        _builder.Press(key);
        _builder.Mode.Tool.Should().NotBeNull();
        return viewport;
    }

    private int CountDrawn()
    {
        _builder.Viewport.Scene.ShowChanges();
        EditorView view = _builder.Viewport.Scene.View;
        byte[] pixels = new byte[view.Width * view.Height * 4];
        view.Render(_builder.Viewport.Camera, pixels);
        return Plants.Extension!.Plants.Count;
    }

    private int[] CountEntries()
    {
        int[] counts = new int[4];
        foreach (FieldCopy copy in Copies())
        {
            counts[copy.Entry]++;
        }

        return counts;
    }

    private FieldCopy Single()
    {
        return Copies().Should().ContainSingle().Which;
    }

    private List<FieldCopy> Copies()
    {
        List<FieldCopy> copies = new List<FieldCopy>();
        for (int row = -3; row < 3; row++)
        {
            for (int column = -3; column < 3; column++)
            {
                copies.AddRange(Plants.Field!.Get(column, row).ToArray());
            }
        }

        return copies;
    }
}
