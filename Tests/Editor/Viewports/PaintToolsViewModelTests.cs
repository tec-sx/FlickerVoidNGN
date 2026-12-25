using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Paint;
using Straylight.Editor.Core.Viewports;
using Straylight.Editor.Viewports;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Tests.Viewports;

public sealed class PaintToolsViewModelTests : IDisposable
{
    private const string Brick = ViewportViewModelPaintTestsBuilder.Brick;
    private const string Stone = ViewportViewModelPaintTestsBuilder.Stone;
    private const string Plaster = "Engine/Rendering/Materials/Plaster.slmat";

    private const string Painted = "{ \"id\": \"0000000000000001\", \"name\": \"Wall\", \"transform\": { \"position\": [0, 0, -0.25] }, \"solid\": { \"box\": [6, 4, 0.5] }, \"coat\": { \"layers\": [\"" + Brick + "\", \"" + Stone + "\"] } }";
    private const string Shelf = "{ \"id\": \"0000000000000002\", \"name\": \"Shelf\", \"parent\": \"0000000000000001\", \"transform\": { \"position\": [0, 2, 0.4] }, \"solid\": { \"box\": [1, 0.1, 0.3] } }";
    private const string Post = "{ \"id\": \"0000000000000003\", \"name\": \"Post\", \"transform\": { \"position\": [2, 0, 1] }, \"solid\": { \"box\": [0.3, 3, 0.3] }, \"coat\": { \"layers\": [\"" + Plaster + "\", \"" + Stone + "\"] } }";
    private const string Bare = "{ \"id\": \"0000000000000004\", \"name\": \"Bare\", \"transform\": { \"position\": [-2, 0, 1] }, \"solid\": { \"box\": [0.3, 3, 0.3] } }";

    private static readonly Vector3 Middle = new Vector3(0, 1, 0);

    private readonly ViewportViewModelPaintTestsBuilder _builder = new ViewportViewModelPaintTestsBuilder();

    [Fact]
    public void ItIsTheToolInHand()
    {
        ViewportViewModel viewport = _builder.Build();
        PaintToolsViewModel panel = viewport.PaintTools;

        panel.Title.Should().Be("Paint");
        panel.Icon.Should().Be("Brush");
        panel.ShowsBrush.Should().BeTrue();
        panel.Panel.Should().BeSameAs(_builder.Settings);
        panel.Tabs.Should().Equal(PaintTabType.Brush, PaintTabType.Layers);
        panel.IsToolTab.Should().BeTrue();

        _builder.Press(ViewportKey.E);
        panel.Title.Should().Be("Erase");

        _builder.Press(ViewportKey.Escape);
        panel.Title.Should().Be("Select");
        panel.Panel.Should().BeNull();
    }

    [Fact]
    public void ItsFirstTabIsTheToolsKindsAndComesUpWithIt()
    {
        ViewportViewModel viewport = _builder.Build();
        PaintToolsViewModel panel = viewport.PaintTools;
        DecalTool decal = FindDecalTool(viewport);

        panel.Tab = PaintTabType.Layers;
        _builder.Press(ViewportKey.E);
        PaintTabType erasing = panel.Tab;
        _builder.Press(ViewportKey.D);

        erasing.Should().Be(PaintTabType.Layers, "another brush has the same cards");
        panel.Title.Should().Be("Decal");
        panel.Icon.Should().Be("Stamp");
        panel.ShowsBrush.Should().BeFalse();
        panel.Panel.Should().BeSameAs(decal.Settings);
        panel.Tabs.Should().Equal(PaintTabType.Decal, PaintTabType.Layers);
        panel.Tab.Should().Be(PaintTabType.Decal);
        panel.IsToolTab.Should().BeTrue();

        _builder.Press(ViewportKey.Escape);
        panel.Tabs.Should().Equal(PaintTabType.Decal, PaintTabType.Layers);
        panel.Panel.Should().BeNull();

        _builder.Press(ViewportKey.P);
        panel.Tabs.Should().Equal(PaintTabType.Brush, PaintTabType.Layers);
        panel.Tab.Should().Be(PaintTabType.Brush);
    }

    [Fact]
    public void ItsLayersFollowWhatIsSelectedWhateverIsInHand()
    {
        ViewportViewModel viewport = _builder.Build(Painted + ", " + Post);
        PaintToolsViewModel panel = viewport.PaintTools;
        viewport.Selection.Select(_builder.Find("Wall"));
        _builder.Update();

        viewport.TakeTool(ViewportModeType.Paint, FindDecalTool(viewport));
        panel.Tab = PaintTabType.Layers;
        viewport.Selection.Select(_builder.Find("Post"));
        _builder.Update();
        string[] withDecal = List();
        viewport.TakeTool(ViewportModeType.Paint, null);
        viewport.Selection.Select(_builder.Find("Wall"));
        _builder.Update();

        withDecal.Should().Equal("2 Stone", "1 Plaster");
        List().Should().Equal("2 Stone", "1 Brick");
        panel.HasLayers.Should().BeTrue();
    }

    [Fact]
    public void ItsLayersAreThereWithNoBrushTakenYet()
    {
        using ViewportViewModelGreyboxTestsBuilder builder = new ViewportViewModelGreyboxTestsBuilder();
        ViewportViewModel viewport = builder.Build(Painted);
        PaintToolsViewModel panel = viewport.PaintTools;

        viewport.TakeTool(ViewportModeType.Paint, FindDecalTool(viewport));
        viewport.Selection.Select(viewport.Scene.Find("Wall"));
        panel.Tab = PaintTabType.Layers;
        viewport.Update(new ViewportInput(), 1f / 60, 600);

        panel.Tabs.Should().Equal(PaintTabType.Decal, PaintTabType.Layers);
        panel.Settings.Layers.Should().HaveCount(2);
    }

    [Fact]
    public void TheTilesAreTheLayersOfWhatIsSelectedByNumberThenTheOthersOfTheSceneThenThePicker()
    {
        ViewportViewModel viewport = _builder.Build(Painted + ", " + Shelf + ", " + Post + ", " + Bare);

        viewport.Selection.Select(_builder.Find("Wall"));
        _builder.Update();
        string wall = Describe();
        string wallName = _builder.Settings.ThingName;
        viewport.Selection.Select(_builder.Find("Post"));
        _builder.Update();
        string post = Describe();
        viewport.Selection.Select(_builder.Find("Bare"));
        _builder.Update();
        string bare = Describe();
        viewport.Selection.Select(_builder.Find("Shelf"));
        _builder.Update();
        string shelf = Describe();
        string shelfName = _builder.Settings.ThingName;

        wall.Should().Be("1 Brick*, 2 Stone, 0 Plaster");
        wallName.Should().Be("Wall");
        post.Should().Be("1 Plaster, 2 Stone, 0 Brick*");
        bare.Should().Be("0 Brick*, 0 Plaster, 0 Stone");
        shelf.Should().Be("1 Brick*, 2 Stone, 0 Plaster", "it wears the wall's paint");
        shelfName.Should().Be("Wall");
        _builder.Settings.Cells[3].Should().BeSameAs(_builder.Settings.Picker);
    }

    [Fact]
    public void AMaterialPickedIsInHandAndBecomesALayerWithItsFirstStroke()
    {
        ViewportViewModel viewport = _builder.Build();
        PaintToolSettings settings = _builder.Settings;

        settings.Picker.IsOpen = true;
        IReadOnlyList<string> offered = settings.Picker.Matches;
        settings.Picker.Choose(Stone);
        _builder.Update();
        string picked = Describe();
        int steps = _builder.CountSteps();
        _builder.Hold(Middle, 0.3f);
        _builder.Update();

        offered.Should().Contain(Stone).And.Contain(Plaster);
        settings.Material.Should().Be(Stone);
        viewport.Status.Should().StartWith("Drag to paint Stone.");
        picked.Should().Be("0 Stone*");
        steps.Should().Be(0);
        Describe().Should().Be("1 Stone*");
    }

    [Fact]
    public void WithNothingInHandTheFirstTileIs()
    {
        _builder.Build(Painted + ", " + Post);
        _builder.Settings.Material = string.Empty;

        _builder.Update();
        _builder.Update();

        _builder.Settings.MaterialName.Should().Be("Brick");
    }

    [Fact]
    public void ATileAndANumberTakeTheirMaterialInHand()
    {
        ViewportViewModel viewport = _builder.Build(Painted);
        viewport.Selection.Select(_builder.Find("Wall"));
        _builder.Update();

        _builder.Settings.Tiles[1].ChooseCommand.Execute(null);
        string clicked = Describe();
        _builder.Press(ViewportKey.One);
        string pressed = Describe();
        _builder.Press(ViewportKey.Seven);

        clicked.Should().Be("1 Brick, 2 Stone*");
        pressed.Should().Be("1 Brick*, 2 Stone");
        _builder.Settings.MaterialName.Should().Be("Brick", "it has no seventh layer");
    }

    [Fact]
    public void PicturesAreDrawnOneAFrameAndAgainWhenAMaterialChanged()
    {
        const string Own = "Materials/Own.slmat";
        ViewportViewModel viewport = _builder.Build(Painted);
        viewport.Scene.ShowFile(Own, "{ \"parent\": \"Engine/Rendering/Masters/Painted.slmaster\", \"parameters\": { \"tint\": [0.9, 0.02, 0.02] } }");
        _builder.Settings.Material = Own;

        _builder.Update();
        int first = CountPictures();
        _builder.Update();
        _builder.Update();
        int all = CountPictures();
        PaintTile own = _builder.Settings.Tiles[2];
        byte red = own.Picture!.Pixels[0];
        viewport.Scene.ShowFile(Own, "{ \"parent\": \"Engine/Rendering/Masters/Painted.slmaster\", \"parameters\": { \"tint\": [0.02, 0.02, 0.9] } }");
        _builder.Update();
        _builder.Update();
        _builder.Update();

        first.Should().BeLessThan(all);
        all.Should().Be(3);
        own.Picture!.Pixels[0].Should().BeLessThan((byte)(red / 2));
    }

    [Fact]
    public void TheListHasTheTopmostLayerFirstAndTheChosenOneMovesAndGoes()
    {
        ViewportViewModel viewport = _builder.Build(Painted + ", " + Post);
        PaintToolsViewModel panel = viewport.PaintTools;
        Entity wall = _builder.Find("Wall");
        viewport.Selection.Select(wall);
        _builder.Update();
        panel.Tab = PaintTabType.Layers;

        string[] before = List();
        panel.Layer!.Tile.Name.Should().Be("Brick");
        panel.OverText.Should().Be("Lay it over Stone");
        panel.CanRaise.Should().BeTrue();
        panel.CanLower.Should().BeFalse();
        panel.RaiseLayer();
        _builder.RunFrame();
        string[] raised = List();
        panel.UnderText.Should().Be("Lay it under Stone");
        panel.CanRaise.Should().BeFalse();
        panel.RemoveLayer();
        _builder.RunFrame();
        string[] removed = List();
        panel.Layer.Should().BeNull("the brick in hand is no layer of the wall now");
        _builder.Undo();
        _builder.Undo();
        _builder.Update();

        before.Should().Equal("2 Stone", "1 Brick");
        raised.Should().Equal("2 Brick", "1 Stone");
        removed.Should().Equal("1 Stone");
        List().Should().Equal(before);
    }

    [Fact]
    public void ALayerTakesAnotherMaterialAndKeepsItsPaintButNotOneTheThingHasAlready()
    {
        ViewportViewModel viewport = _builder.Build();
        PaintToolsViewModel panel = viewport.PaintTools;
        _builder.Hold(Middle, 0.5f);
        _builder.Settings.Material = Stone;
        _builder.Hold(new Vector3(-2, 1, 0), 0.5f);
        _builder.Update();
        int painted = _builder.ReadWall(2, -2, 1);

        panel.LayerMaterial.Current.Should().Be(Stone);
        panel.LayerMaterial.Choose(Plaster);
        _builder.RunFrame();
        string[] changed = List();
        string inHand = _builder.Settings.Material;
        int kept = _builder.ReadWall(2, -2, 1);
        panel.LayerMaterial.Choose(Brick);
        _builder.RunFrame();

        painted.Should().BeGreaterThan(200);
        changed.Should().Equal("2 Plaster", "1 Brick");
        inHand.Should().Be(Plaster);
        kept.Should().Be(painted);
        List().Should().Equal(changed);
        viewport.Status.Should().Be("Wall has a layer of Brick already.");
        panel.LayerMaterial.Current.Should().Be(Plaster);
        _builder.CountSteps().Should().Be(3);
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    private static DecalTool FindDecalTool(ViewportViewModel viewport)
    {
        return (DecalTool)viewport.Tools.Paint.Groups[1].Tools[0];
    }

    private string Describe()
    {
        List<string> tiles = new List<string>();
        foreach (PaintTile tile in _builder.Settings.Tiles)
        {
            tiles.Add(tile.Number + " " + tile.Name + (tile.IsChosen ? "*" : string.Empty));
        }

        return string.Join(", ", tiles);
    }

    private string[] List()
    {
        return _builder.Settings.Layers.Select(row => row.Number + " " + row.Tile.Name).ToArray();
    }

    private int CountPictures()
    {
        return _builder.Settings.Tiles.Count(tile => tile.Picture is not null);
    }
}
