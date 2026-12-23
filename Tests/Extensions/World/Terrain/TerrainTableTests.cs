using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Terrain.Ground;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Tests;

namespace Straylight.Extensions.Terrain.Tests;

/// <summary>What the ground says of itself, and how it takes changes.</summary>
public sealed class TerrainTableTests : IDisposable
{
    private readonly TerrainTableTestsBuilder _builder = new TerrainTableTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ANewGroundIsFlatAtItsEntitysPlace()
    {
        TerrainTable table = _builder.WithTiles(2, 3).At(new Vector3(10, 5, -20)).Build();

        table.HasGround.Should().BeTrue();
        table.SamplesX.Should().Be(129);
        table.SamplesZ.Should().Be(193);
        table.Cell.Should().Be(0.5f);
        table.Box.Min.Should().Be(new Vector3(10, 5, -20));
        table.Box.Max.Should().Be(new Vector3(74, 5, 76));
        float height;
        table.TryGetHeight(42, 7, out height).Should().BeTrue();
        height.Should().Be(5);
    }

    [Fact]
    public void AHeightIsTheTriangleItsPlaceLiesIn()
    {
        TerrainTable table = _builder.WithCell(1).Build();
        // One square twisted: its corners a and d at 0, b at 1 and c at 4.
        table.BaseHeights[1] = 1;
        table.BaseHeights[table.SamplesX] = 4;
        table.MarkChanged(0, 0, 1, 1, TerrainDataType.Heights);
        table.SettleNow();

        HeightAt(1, 0).Should().Be(1);
        HeightAt(0.5f, 0).Should().Be(0.5f);
        HeightAt(0.5f, 0.5f).Should().Be(0);
        HeightAt(0.75f, 0.25f).Should().BeApproximately(0.5f, 1e-5f);
        HeightAt(0.25f, 0.75f).Should().BeApproximately(2, 1e-5f);
    }

    [Fact]
    public void ThereIsNoHeightOutsideTheGroundNorInAHole()
    {
        TerrainTable table = _builder.Build();
        _builder.CutCell(4, 6);

        float height;
        table.TryGetHeight(32, 32, out height).Should().BeTrue();
        table.TryGetHeight(32.001f, 32, out height).Should().BeFalse();
        table.TryGetHeight(-0.001f, 3, out height).Should().BeFalse();
        table.TryGetHeight(float.NaN, 3, out height).Should().BeFalse();
        table.TryGetHeight(2.2f, 3.2f, out height).Should().BeFalse();
        table.TryGetHeight(2.6f, 3.2f, out height).Should().BeTrue();
    }

    [Fact]
    public void HeightsAreReadOnAGridWithNothingWhereThereIsNoGround()
    {
        _builder.WithCell(1).Build();
        _builder.Shape((x, z) => x + (10 * z));
        _builder.CutCell(2, 0);

        float[] heights = new float[8];
        _builder.Table.GetHeights(-0.5f, 0.5f, 1, 4, 2, heights);

        float.IsNaN(heights[0]).Should().BeTrue();
        heights[1].Should().BeApproximately(5.5f, 1e-4f);
        heights[2].Should().BeApproximately(6.5f, 1e-4f);
        float.IsNaN(heights[3]).Should().BeTrue();
        heights[7].Should().BeApproximately(17.5f, 1e-4f);
    }

    [Fact]
    public void ANormalLeansWithTheSlope()
    {
        TerrainTable table = _builder.Build();
        Vector3 normal;
        table.TryGetNormal(9.3f, 4.4f, out normal).Should().BeTrue();
        normal.Should().Be(Vector3.UnitY);

        _builder.Shape((x, z) => x);

        table.TryGetNormal(9.3f, 4.4f, out normal).Should().BeTrue();
        Vector3 expected = Vector3.Normalize(new Vector3(-1, 1, 0));
        Vector3.Distance(normal, expected).Should().BeLessThan(1e-5f);
    }

    [Fact]
    public void LayersWeighByWhatIsPaintedAroundAPlace()
    {
        TerrainTable table = _builder.Build();
        _builder.Paint(10, 10, 1, 2, 64);

        float[] weights = new float[3];
        table.GetLayerWeights(5, 5, weights).Should().Be(3);
        weights[1].Should().BeApproximately(0.749f, 0.001f);
        weights[2].Should().BeApproximately(0.251f, 0.001f);
        table.GetLayerWeights(5.25f, 5, weights);
        weights[0].Should().BeApproximately(0.5f, 0.001f);
        (weights[0] + weights[1] + weights[2]).Should().BeApproximately(1, 1e-5f);
        table.GetLayerWeights(-5, 5, weights).Should().Be(0);
    }

    [Fact]
    public void TheHeaviestLayerGivesThePlaceItsSurface()
    {
        TerrainTable table = _builder.Build();
        _builder.Paint(10, 10, 1, 2, 200);

        int layer;
        Tag surface;
        table.TryGetSurface(5, 5, out layer, out surface).Should().BeTrue();
        layer.Should().Be(2);
        surface.Should().Be(_builder.Game.Tags.Get("Surface.Stone"));
        table.TryGetSurface(20, 20, out layer, out surface).Should().BeTrue();
        layer.Should().Be(0);
        table.TryGetSurface(-1, 0, out layer, out surface).Should().BeFalse();
    }

    [Fact]
    public void TheColourIsTheLayersTimesTheTone()
    {
        TerrainTable table = _builder.Build();
        _builder.PaintAll(1);
        table.Tone[0] = 0x00404040;
        table.MarkChanged(0, 0, 0, 0, TerrainDataType.Tone);

        Vector3 color;
        table.TryGetColor(5, 5, out color).Should().BeTrue();
        color.Should().Be(TerrainTableTestsBuilder.DirtColor);
        table.TryGetColor(0, 0, out color).Should().BeTrue();
        color.Should().Be(TerrainTableTestsBuilder.DirtColor * 0.5f);

        table.Tone[0] = 0xFF808080;
        table.TryGetColor(0, 0, out color).Should().BeTrue();
        color.X.Should().BeApproximately(TerrainTableTestsBuilder.DirtColor.X * 0.55f, 1e-5f, "damp ground is darker");
    }

    [Fact]
    public void ARayMeetsAHillBeforeThePlainBehindIt()
    {
        TerrainTable table = _builder.WithTiles(4, 4).Build();
        _builder.Shape((x, z) => 6 * MathF.Exp(-((x - 60) * (x - 60)) / 40));

        Vector3 point;
        Vector3 normal;
        Ray level = new Ray(new Vector3(-20, 3, 50.2f), Vector3.UnitX);
        table.Raycast(in level, 500, out point, out normal).Should().BeTrue();
        point.X.Should().BeInRange(52, 60);
        HeightAt(point.X, point.Z).Should().BeApproximately(3, 0.001f);
        normal.X.Should().BeLessThan(0);
        Ray over = new Ray(new Vector3(-20, 7, 50.2f), Vector3.UnitX);
        table.Raycast(in over, 500, out point, out normal).Should().BeFalse();
        table.Raycast(in level, 60, out point, out normal).Should().BeFalse();
    }

    [Fact]
    public void ARayFromAnywhereMeetsTheHeightItsPointHas()
    {
        TerrainTable table = _builder.WithTiles(3, 2).At(new Vector3(-40, 2, 11)).Build();
        _builder.Shape((x, z) => (3 * MathF.Sin(x * 0.3f)) + (2 * MathF.Cos(z * 0.41f)));
        Random random = new Random(3);
        int hits = 0;
        for (int i = 0; i < 2000; i++)
        {
            Vector3 from = new Vector3((random.NextSingle() * 140) - 60, 20, (random.NextSingle() * 100) - 10);
            Vector3 to = new Vector3((random.NextSingle() * 90) - 38, 2, (random.NextSingle() * 60) + 13);
            Ray ray = new Ray(from, Vector3.Normalize(to - from));
            Vector3 point;
            Vector3 normal;
            if (table.Raycast(in ray, 400, out point, out normal))
            {
                hits++;
                HeightAt(point.X, point.Z).Should().BeApproximately(point.Y, 0.001f);
            }
        }

        hits.Should().BeGreaterThan(1500);
    }

    [Fact]
    public void ARayPassesThroughAHole()
    {
        TerrainTable table = _builder.Build();
        _builder.CutCell(10, 10);

        Vector3 point;
        Vector3 normal;
        Ray through = new Ray(new Vector3(5.2f, 9, 5.2f), -Vector3.UnitY);
        table.Raycast(in through, 100, out point, out normal).Should().BeFalse();
        Ray beside = new Ray(new Vector3(5.7f, 9, 5.2f), -Vector3.UnitY);
        table.Raycast(in beside, 100, out point, out normal).Should().BeTrue();
        point.Y.Should().BeApproximately(0, 1e-5f);
    }

    [Fact]
    public async Task ThreadsMayAskWhileTheGroundRises()
    {
        TerrainTable table = _builder.Build();
        using CancellationTokenSource stop = new CancellationTokenSource();
        Task<int>[] askers = new Task<int>[4];
        for (int i = 0; i < askers.Length; i++)
        {
            askers[i] = Task.Run(() => Ask(table, stop.Token), TestContext.Current.CancellationToken);
        }

        for (int round = 1; round <= 50; round++)
        {
            _builder.Shape((x, z) => round);
        }

        await stop.CancelAsync();
        int[] wrong = await Task.WhenAll(askers);
        wrong.Should().AllBeEquivalentTo(0);
    }

    [Fact]
    public void ChangesAreToldForOneFrame()
    {
        TerrainTable table = _builder.WithTiles(2, 2).Build();
        int generation = table.Generation;
        _builder.Run(1);
        table.Changes.Length.Should().Be(1);
        table.Changes[0].Should().Be(table.Box);
        _builder.Run(1);
        table.Changes.Length.Should().Be(0);

        table.BaseHeights[(20 * table.SamplesX) + 30] = 2;
        table.MarkChanged(30, 20, 30, 20, TerrainDataType.Heights);
        _builder.Run(1);

        table.Changes.Length.Should().Be(1);
        table.Changes[0].Min.Should().Be(new Vector3(14.5f, 0, 9.5f));
        table.Changes[0].Max.Should().Be(new Vector3(15.5f, 2, 10.5f));
        table.MarkChanged(30, 20, 30, 20, TerrainDataType.Heights);
        _builder.Run(1);
        table.Changes.Length.Should().Be(0, "what was written is what was there");
        table.Unload();
        table.Generation.Should().BeGreaterThan(generation);
        _builder.Run(1);
        table.Changes.Length.Should().Be(1);
    }

    [Fact]
    public void TheGroundGoesWithItsEntityButNeverTurns()
    {
        TerrainTable table = _builder.Build();
        _builder.Run(2);
        Transform place = Transform.Identity;
        place.Position = new Vector3(100, 1, 0);
        place.Rotation = Quaternion.CreateFromYawPitchRoll(1, 0, 0);

        _builder.Game.Transforms.SetLocal(table.Ground, in place);
        _builder.Run(1);

        table.Box.Min.Should().Be(new Vector3(100, 1, 0));
        table.Changes.Length.Should().Be(2);
        _builder.Game.Transforms.GetLocal(table.Ground).Rotation.Should().Be(Quaternion.Identity);
        _builder.Warnings().Should().Contain("turned");
    }

    [Fact]
    public void ADestroyedEntityTakesTheGroundWithIt()
    {
        TerrainTable table = _builder.Build();

        _builder.Game.Entities.Destroy(table.Ground);
        _builder.Run(1);

        table.HasGround.Should().BeFalse();
    }

    [Fact]
    public void ACopiedTileIsLaidBackAsItWas()
    {
        TerrainTable table = _builder.WithTiles(2, 1).Build();
        _builder.Shape((x, z) => x * z);
        byte[] kept = new byte[65 * 65 * 4];
        table.CopyTile(1, 0, TerrainDataType.Heights, kept);
        float before = HeightAt(40, 9);

        _builder.Shape((x, z) => 0);
        table.PasteTile(1, 0, TerrainDataType.Heights, kept);
        table.SettleNow();

        HeightAt(40, 9).Should().Be(before);
        HeightAt(31, 9).Should().Be(0);
    }

    [Fact]
    public void AResizedGroundKeepsWhatStillFits()
    {
        TerrainTable table = _builder.WithTiles(2, 2).Build();
        _builder.Shape((x, z) => x + (100 * z));

        table.Resize(3, 1, 1, -1);
        table.SettleNow();

        table.SamplesX.Should().Be(193);
        table.SamplesZ.Should().Be(65);
        HeightAt(5, 5).Should().Be(0);
        HeightAt(32 + 5, 5).Should().Be(5 + (100 * (32 + 5)));
        table.LayerNames.Length.Should().Be(3);
    }

    [Fact]
    public void AMapPictureShadesTheSlopesAndLeavesHolesClear()
    {
        TerrainTable table = _builder.Build();
        _builder.Shape((x, z) => MathF.Abs(x - 16));
        _builder.CutCell(63, 63);

        byte[] rgba = new byte[64 * 64 * 4];
        table.WritePicture(rgba, 64, 64);

        int lit = rgba[(32 * 64 + 50) * 4 + 1];
        int shaded = rgba[(32 * 64 + 10) * 4 + 1];
        lit.Should().BeGreaterThan(shaded + 10, "the light comes from the north-west");
        rgba[^1].Should().Be(0);
        rgba[3].Should().Be(255);
    }

    [Fact]
    public void AFrameWithNothingChangedMakesNothing()
    {
        TerrainTable table = _builder.WithTiles(4, 4).Build();
        _builder.Run(3);
        float[] weights = new float[3];
        float sum = 0;

        long bytes = Allocations.Least(() =>
        {
            table.Update();
            float height;
            Vector3 normal;
            int layer;
            Tag surface;
            table.TryGetHeight(3, 4, out height);
            table.TryGetNormal(3, 4, out normal);
            table.GetLayerWeights(3, 4, weights);
            table.TryGetSurface(3, 4, out layer, out surface);
            sum += height;
        });

        bytes.Should().Be(0);
    }

    // How many heights were neither one the ground had nor one between two.
    private static int Ask(TerrainTable table, CancellationToken stop)
    {
        int wrong = 0;
        int asked = 0;
        while (!stop.IsCancellationRequested || asked < 1000)
        {
            float height;
            asked++;
            if (!table.TryGetHeight(asked % 31, asked % 29, out height) || height < 0 || height > 50)
            {
                wrong++;
            }
        }

        return wrong;
    }

    private float HeightAt(float x, float z)
    {
        float height;
        _builder.Table.TryGetHeight(x, z, out height).Should().BeTrue();
        return height;
    }
}
