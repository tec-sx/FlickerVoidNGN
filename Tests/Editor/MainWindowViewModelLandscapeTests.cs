using System;
using System.IO;
using System.Numerics;

using Straylight.Editor.Viewports;
using Straylight.Extensions.Terrain;

namespace Straylight.Editor.Tests;

[Collection(GameCollection.Name)]
public sealed class MainWindowViewModelLandscapeTests : IDisposable
{
    private const string Head = "Scenes/Room.slterrain";
    private const string Tile = "Scenes/Room.tiles/x01z01.sltile";

    private readonly MainWindowViewModelTestsBuilder _builder = new MainWindowViewModelTestsBuilder();

    [Fact]
    public void AGroundIsOneUnsavedFileUntilCtrlSWritesItWithTheScene()
    {
        MainWindowViewModel main = _builder.ViewModel;
        CreateAndSculpt(main.Viewport);
        List<string> unsaved = new List<string>(main.UnsavedPaths);

        main.SaveShownCommand.Execute(null);

        unsaved.Should().BeEquivalentTo([MainWindowViewModelTestsBuilder.Room, "Materials/Ground/Room.slmat", Head]);
        main.HasUnsavedChanges.Should().BeFalse();
        string content = main.Viewport.Scene.Project.SourceContent;
        File.Exists(Path.Combine(content, Head)).Should().BeTrue();
        File.Exists(Path.Combine(content, Tile)).Should().BeTrue();
        File.ReadAllText(Path.Combine(content, MainWindowViewModelTestsBuilder.Room)).Should().Contain(Head);
    }

    [Fact]
    public void DiscardingTheAssetsGivesBackTheGroundAsItIsOnTheDisk()
    {
        MainWindowViewModel main = _builder.ViewModel;
        CreateAndSculpt(main.Viewport);
        main.SaveShownCommand.Execute(null);
        TerrainTable table = main.Viewport.Landscape.Ground.Table!;
        float saved = FindHeight(table);
        Sculpt(main.Viewport);
        float higher = FindHeight(table);

        main.DiscardAssetsCommand.Execute(null);
        main.Viewport.Scene.ShowChanges();

        higher.Should().BeGreaterThan(saved + 0.5f);
        FindHeight(table).Should().BeApproximately(saved, 0.01f);
        main.HasUnsavedChanges.Should().BeFalse();
    }

    [Fact]
    public void TheToolTabShowsWhileLandscapeIsOn()
    {
        MainWindowViewModel main = _builder.ViewModel;

        main.Viewport.ChooseLandscape();
        bool shown = main.ShowsTool;
        main.Viewport.ChooseComposition();

        shown.Should().BeTrue();
        main.ShowsTool.Should().BeFalse();
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    private static void CreateAndSculpt(ViewportViewModel viewport)
    {
        viewport.ChooseLandscape();
        viewport.LandscapeTools.SizeIndex = 0;
        viewport.LandscapeTools.CellIndex = 2;
        viewport.LandscapeTools.CreateGround();
        Sculpt(viewport);
    }

    private static void Sculpt(ViewportViewModel viewport)
    {
        Vector2 middle = new Vector2(400, 300);
        viewport.PointerMoved(middle, 800, 600);
        viewport.PointerPressed(middle, 800, 600, false, false);
        for (int i = 0; i < 30; i++)
        {
            viewport.Update(default, 1f / 60, 600);
        }

        viewport.PointerReleased();
    }

    private static float FindHeight(TerrainTable table)
    {
        table.SettleNow();
        float height;
        table.TryGetHeight(1, 1, out height).Should().BeTrue();
        return height;
    }
}
