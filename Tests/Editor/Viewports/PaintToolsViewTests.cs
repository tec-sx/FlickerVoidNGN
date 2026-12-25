using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Avalonia.Controls;
using Avalonia.Controls.Primitives;

using Straylight.Editor.Controls;
using Straylight.Editor.Core.Paint;
using Straylight.Editor.Inspector;
using Straylight.Editor.Viewports;

namespace Straylight.Editor.Tests.Viewports;

public sealed class PaintToolsViewTests
{
    private const string Brick = ViewportViewModelPaintTestsBuilder.Brick;
    private const string Stone = ViewportViewModelPaintTestsBuilder.Stone;
    private const string Plaster = "Engine/Rendering/Materials/Plaster.slmat";
    private const string Wall = "{ \"id\": \"0000000000000001\", \"name\": \"Wall\", \"transform\": { \"position\": [0, 0, -0.25] }, \"solid\": { \"box\": [6, 4, 0.5] }, \"coat\": { \"layers\": [\"" + Brick + "\", \"" + Stone + "\"] } }";
    private const string Spot = "{ \"id\": \"0000000000000005\", \"name\": \"Spot\", \"transform\": { \"position\": [1, 1, 0] }, \"volume\": { \"size\": [0.5, 0.5, 0.2] }, \"decal\": { \"material\": \"" + Stone + "\", \"opacity\": 0.8 } }";
    private const string Post = "{ \"id\": \"0000000000000003\", \"name\": \"Post\", \"transform\": { \"position\": [2, 0, 1] }, \"solid\": { \"box\": [0.3, 3, 0.3] }, \"coat\": { \"layers\": [\"" + Plaster + "\"] } }";

    [Fact]
    public async Task ItsTilesAreThreeARowWithTheOneInHandRingedAndTheLayersNumbered()
    {
        await HeadlessEditor.Session.Dispatch(CheckTiles, CancellationToken.None);
    }

    [Fact]
    public async Task ItsLastTileOpensTheListOfMaterialsAndOneChosenIsInHand()
    {
        await HeadlessEditor.Session.Dispatch(CheckPicker, CancellationToken.None);
    }

    [Fact]
    public async Task ItsLayersTabHasTheLayersInOrderAndTheChosenOnesMaterial()
    {
        await HeadlessEditor.Session.Dispatch(CheckLayers, CancellationToken.None);
    }

    [Fact]
    public async Task WithNoToolInHandItSaysWhatToDo()
    {
        await HeadlessEditor.Session.Dispatch(CheckSelect, CancellationToken.None);
    }

    [Fact]
    public async Task WithTheDecalToolItHasTheDecalsAndHowTheNextOneLies()
    {
        await HeadlessEditor.Session.Dispatch(CheckDecal, CancellationToken.None);
    }

    private static void CheckTiles()
    {
        using PaintToolsViewTestsBuilder builder = new PaintToolsViewTestsBuilder();
        builder.Show(Wall + ", " + Post, "Wall");

        ToggleButton brick = builder.FindAll<ToggleButton>("Brick")[0];
        ToggleButton stone = builder.FindAll<ToggleButton>("Stone")[0];
        ToggleButton plaster = builder.FindAll<ToggleButton>("Plaster")[0];
        ToggleButton another = builder.FindAll<ToggleButton>("Pick another material")[0];
        double brickTop = builder.GetPlace(brick).Y;
        List<string> brickTexts = builder.ReadTexts(brick);
        List<string> plasterTexts = builder.ReadTexts(plaster);
        List<string> anotherTexts = builder.ReadTexts(another);
        bool brickBefore = brick.IsChecked == true;
        builder.Click(stone);

        brickTexts.Should().Equal("1", "Brick");
        plasterTexts.Should().Equal("Plaster");
        anotherTexts.Should().Equal("Add");
        builder.GetPlace(stone).Y.Should().Be(brickTop);
        builder.GetPlace(plaster).Y.Should().Be(brickTop, "a panel of the usual width has room for three");
        builder.GetPlace(another).Y.Should().BeGreaterThan(brickTop);
        brickBefore.Should().BeTrue();
        builder.Settings.Material.Should().Be(Stone);
        stone.IsChecked.Should().BeTrue();
        brick.IsChecked.Should().BeFalse();
    }

    private static void CheckPicker()
    {
        using PaintToolsViewTestsBuilder builder = new PaintToolsViewTestsBuilder();
        builder.Show(Wall, "Wall");

        ToggleButton another = builder.FindAll<ToggleButton>("Pick another material")[0];
        builder.Click(another);
        bool isOpen = builder.Settings.Picker.IsOpen;
        builder.Settings.Picker.Choose(Plaster);
        builder.Update();

        isOpen.Should().BeTrue();
        builder.Settings.Picker.IsOpen.Should().BeFalse();
        builder.FindAll<ToggleButton>("Plaster")[0].IsChecked.Should().BeTrue();
    }

    private static void CheckLayers()
    {
        using PaintToolsViewTestsBuilder builder = new PaintToolsViewTestsBuilder();
        Window window = builder.Show(Wall, "Wall");

        builder.Viewport.PaintTools.Tab = PaintTabType.Layers;
        window.UpdateLayout();
        ListBox list = builder.FindAll<ListBox>("The layers, the topmost first")[0];
        List<string> rows = builder.ReadTexts(list);
        List<PanelCard> cards = builder.FindAll<PanelCard>(null);
        Button higher = builder.FindAll<Button>("Lay it higher")[0];
        Button lower = builder.FindAll<Button>("Lay it lower")[0];
        bool canGoHigher = higher.IsEffectivelyEnabled;
        bool canGoLower = lower.IsEffectivelyEnabled;
        builder.Click(higher);
        builder.Update();
        List<string> after = builder.ReadTexts(list);

        rows.Should().Equal("Stone", "2", "Brick", "1");
        cards.Should().HaveCount(2);
        cards[1].Header.Should().Be("Brick", "it is in hand");
        canGoHigher.Should().BeTrue();
        canGoLower.Should().BeFalse();
        after.Should().Equal("Brick", "2", "Stone", "1");
    }

    private static void CheckDecal()
    {
        using PaintToolsViewTestsBuilder builder = new PaintToolsViewTestsBuilder();
        Window window = builder.Show(Wall + ", " + Spot, "Spot");
        DecalToolSettings settings = builder.Decals;

        builder.TakeDecalTool();
        builder.Update();
        SideRail rail = builder.FindAll<SideRail>(null)[0];
        List<PanelCard> cards = builder.FindAll<PanelCard>(null);
        List<string> texts = builder.ReadTexts(window);
        List<DragNumberBox> numbers = builder.FindAll<DragNumberBox>(null);
        ToggleButton turns = builder.FindAll<ToggleButton>("Random turn")[0];
        string[] shown = numbers.Select(number => number.Text + " " + number.Unit).ToArray();
        string summary = settings.Summary;
        numbers[0].Value = 1.25;
        builder.Click(turns);
        cards[1].IsExpanded = false;
        window.UpdateLayout();

        rail.Items.Should().Equal(PaintTabType.Decal, PaintTabType.Layers);
        rail.SelectedItem.Should().Be(PaintTabType.Decal);
        cards.Select(card => card.Header).Should().Equal("Decal", "Place");
        builder.FindAll<ToggleButton>("Stone")[0].IsChecked.Should().BeTrue("it was selected as the tool was taken");
        texts.Should().ContainInOrder("Decal", "Stone", "Other", "Place", "Width", "Turn", "Depth", "Opacity", "Random turn");
        texts.Should().NotContain(summary, "that is for the card when it is folded");
        summary.Should().Be("0.5 m, 0°");
        shown.Should().Equal("0.50 m", "0 °", "0.20 m", "80 %");
        settings.Width.Should().Be(1.25);
        settings.TurnsAtRandom.Should().BeTrue();
        builder.ReadTexts(cards[1]).Should().Equal("Place", settings.Summary);
        settings.Summary.Should().StartWith("1.25 m, ");

        rail.SelectedIndex = 1;
        window.UpdateLayout();
        builder.Viewport.PaintTools.Tab.Should().Be(PaintTabType.Layers);
        builder.FindAll<PanelCard>(null)[0].Header.Should().Be("Layers");

        builder.Viewport.Paint.Choose(builder.Viewport.Tools.Paint.Groups[0].Tools[0]);
        window.UpdateLayout();
        rail.Items.Should().Equal(PaintTabType.Brush, PaintTabType.Layers);
        rail.SelectedItem.Should().Be(PaintTabType.Brush);
        builder.FindAll<PanelCard>(null)[0].Header.Should().Be("Brush");
    }

    private static void CheckSelect()
    {
        using PaintToolsViewTestsBuilder builder = new PaintToolsViewTestsBuilder();
        Window window = builder.Show(Wall, "Wall");

        builder.Viewport.Paint.Choose(null);
        window.UpdateLayout();

        builder.FindAll<PanelCard>(null).Should().BeEmpty();
        builder.ReadTexts(window).Should().Contain(builder.Viewport.Paint.IdleHint);
    }
}
