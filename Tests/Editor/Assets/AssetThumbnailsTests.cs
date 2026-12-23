using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

using Straylight.Editor.Assets.References;
using Straylight.Editor.Game;
using Straylight.Editor.Tests;

namespace Straylight.Editor.Assets.Tests;

public sealed class AssetThumbnailsTests
{
    [Theory]
    [InlineData("Wall.PNG", true)]
    [InlineData("Textures/Wall.jpeg", true)]
    [InlineData("Wall.jpg", true)]
    [InlineData("Wall.bmp", true)]
    [InlineData("Sun.slenv", true)]
    [InlineData("Gold.slmat", true)]
    [InlineData("Fox.GLTF", true)]
    [InlineData("Fox.glb", true)]
    [InlineData("Oak.slfoliage", true)]
    [InlineData("Fox.slmodel", false)]
    [InlineData("Gold.slmaterial", false)]
    [InlineData("Wall.png.sltexture", false)]
    public void OffersPreviewsOnlyForSupportedSources(string name, bool expected)
    {
        AssetThumbnails.Supports(name).Should().Be(expected);
    }

    [Fact]
    public async Task APlantIsDrawnByTheGameShownAndKeepsAskingUntilItCan()
    {
        await HeadlessEditor.Session.Dispatch(CheckPlant, CancellationToken.None);
    }

    private static void CheckPlant()
    {
        using AssetThumbnailsTestsBuilder builder = new AssetThumbnailsTestsBuilder();
        string drawn = string.Empty;
        AssetThumbnailView tile = builder.Tile;
        tile.DataContext = builder.Write("Oak.slfoliage", "{ \"seed\": 4 }");
        builder.Wait();
        tile.Preview.IsLoading.Should().BeTrue("no game is there to draw it yet");

        builder.Cache.PlantPainter = (text, width, height) =>
        {
            drawn = text;
            return new PlantPicture(new byte[width * height * 4], width, height);
        };
        builder.Cache.Refresh();
        builder.Settle();

        drawn.Should().Be("{ \"seed\": 4 }");
        tile.Preview.Image.Should().NotBeNull();

        builder.Write("Oak.slfoliage", "{ \"seed\": ");
        builder.Cache.Refresh();
        builder.Settle();
        tile.Preview.HasFailed.Should().BeTrue();
    }

    [Fact]
    public async Task ARecycledTileRejectsOldWorkAndRecoversAfterEditingABrokenFile()
    {
        await HeadlessEditor.Session.Dispatch(CheckRecycling, CancellationToken.None);
    }

    private static void CheckRecycling()
    {
        using AssetThumbnailsTestsBuilder builder = new AssetThumbnailsTestsBuilder();
        AssetThumbnailView tile = builder.Tile;
        tile.DataContext = builder.Model();
        tile.Preview.IsLoading.Should().BeTrue();
        Dispatcher.UIThread.RunJobs();
        tile.DataContext = builder.Write("Day.slenv", "{");
        tile.Preview.Image.Should().BeNull();
        builder.Settle();
        tile.Preview.HasFailed.Should().BeTrue();
        tile.Preview.Image.Should().BeNull();
        tile.GetControl<TextBlock>("Failure").IsVisible.Should().BeTrue();

        builder.Write("Day.slenv", """{"values":{}}""");
        builder.Cache.Refresh();
        builder.Settle();
        tile.Preview.Image.Should().NotBeNull();
        tile.Preview.HasFailed.Should().BeFalse();
        tile.IsVisible = false;
        builder.Cache.ActiveCount.Should().Be(0);
        tile.IsVisible = true;
        builder.Settle();
        tile.Preview.Image.Should().NotBeNull();
        tile.DataContext = new AssetEntry("folder", "folder", AssetTypes.Folder);
        tile.Preview.Image.Should().BeNull();
        tile.Preview.IsLoading.Should().BeFalse();
        builder.Cache.ActiveCount.Should().Be(0);
    }

    [Fact]
    public async Task ReadsTheAuthoredLightAndMaterialInsteadOfUsingAStockPicture()
    {
        await HeadlessEditor.Session.Dispatch(CheckColors, CancellationToken.None);
    }

    private static void CheckColors()
    {
        using AssetThumbnailsTestsBuilder builder = new AssetThumbnailsTestsBuilder();
        AssetEntry day = builder.Write("Day.slenv", """
            { "values": { "skyZenith": { "keys": [
                { "time": 0, "value": [0, 0, 1] }, { "time": 12, "value": [1, 0, 0] }
            ] } } }
            """);
        ThumbnailSource strip = new ThumbnailSource(day.Thumbnail!, CancellationToken.None);
        uint[] sky = strip.Render();
        sky[0].Should().Be(0xff0000ff);
        sky[ThumbnailSource.Width / 2].Should().Be(0xffff0000);

        AssetEntry material = builder.Write("Green.slmat", """{"parameters":{"tint":[0,1,0]}}""");
        ThumbnailSource sphere = new ThumbnailSource(material.Thumbnail!, CancellationToken.None);
        uint[] surface = sphere.Render();
        int center = (ThumbnailSource.Height / 2) * ThumbnailSource.Width + ThumbnailSource.Width / 2;
        (surface[center] & 0x00ff00).Should().BePositive();
        (surface[center] & 0xff00ff).Should().Be(0);
    }

    [Fact]
    public async Task RefreshesExternalGeometryAndKeepsASecondViewerAliveWhenOneIsRecycled()
    {
        await HeadlessEditor.Session.Dispatch(CheckExternalBuffer, CancellationToken.None);
    }

    private static void CheckExternalBuffer()
    {
        using AssetThumbnailsTestsBuilder builder = new AssetThumbnailsTestsBuilder();
        AssetEntry model = builder.Write("Triangle.gltf", """
            { "asset":{"version":"2.0"}, "scene":0, "scenes":[{"nodes":[0]}], "nodes":[{"mesh":0}],
              "meshes":[{"primitives":[{"attributes":{"POSITION":0}}]}],
              "accessors":[{"bufferView":0,"componentType":5126,"count":3,"type":"VEC3","min":[0,0,0],"max":[1,1,0]}],
              "bufferViews":[{"buffer":0,"byteLength":36}], "buffers":[{"uri":"Triangle.bin","byteLength":36}] }
            """);
        string path = Path.ChangeExtension(model.Thumbnail!, ".bin");
        float[] points = new float[] { 0, 0, 0, 1, 0, 0, 0, 1, 0 };
        byte[] bytes = new byte[36];
        Buffer.BlockCopy(points, 0, bytes, 0, bytes.Length);
        File.WriteAllBytes(path, bytes);
        AssetThumbnailViewModel other = new AssetThumbnailViewModel(builder.Cache);
        other.Bind(model.Thumbnail);
        builder.Tile.DataContext = model;
        builder.Settle();
        other.Image.Should().NotBeNull();
        other.Image.Should().BeSameAs(builder.Tile.Preview.Image);
        builder.Cache.DecodeCount.Should().Be(1);
        other.Bind(null);
        File.Delete(path);
        builder.Cache.Refresh();
        builder.Settle();
        builder.Tile.Preview.HasFailed.Should().BeTrue();
        File.WriteAllBytes(path, bytes);
        builder.Cache.Refresh();
        builder.Settle();
        builder.Tile.Preview.Image.Should().NotBeNull();
    }

    [Fact]
    public async Task ReusesUnchangedBitmapsEvictsTheOldestAndRechecksAnIdleSource()
    {
        await HeadlessEditor.Session.Dispatch(CheckCache, CancellationToken.None);
    }

    private static void CheckCache()
    {
        using AssetThumbnailsTestsBuilder builder = new AssetThumbnailsTestsBuilder();
        AssetEntry image = builder.Image();
        AssetEntry model = builder.Model();
        AssetEntry material = builder.Write("Red.slmat", """{"parameters":{"tint":[1,0,0]}}""");
        AssetThumbnailView tile = builder.Tile;
        tile.DataContext = image;
        builder.Settle();
        Bitmap? first = tile.Preview.Image;
        first.Should().NotBeNull();
        tile.DataContext = model;
        builder.Settle();
        tile.Preview.Image.Should().NotBeNull();
        tile.DataContext = new ReferenceNodeViewModel("key", image.Path, image.Name, image.Type, "Texture", "", "", ReferenceSide.Focus, 0)
        {
            Thumbnail = image.Thumbnail,
        };
        builder.Settle();
        tile.Preview.Image.Should().BeSameAs(first);
        tile.Preview.Type.Should().Be(AssetTypes.Texture);
        tile.DataContext = material;
        builder.Settle();
        tile.Preview.Image.Should().NotBeNull();
        tile.DataContext = null;
        builder.Cache.CachedCount.Should().Be(2);
        builder.Cache.DecodeCount.Should().Be(3);
        tile.DataContext = model;
        builder.Settle();
        builder.Cache.DecodeCount.Should().Be(4);
        builder.Write("Red.slmat", "bad");
        tile.DataContext = material;
        builder.Settle();
        tile.Preview.HasFailed.Should().BeTrue();
        tile.Preview.Image.Should().BeNull();
    }
}
