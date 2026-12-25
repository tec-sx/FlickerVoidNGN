using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Terrain.Ground;
using Straylight.Extensions.Terrain.Modifiers;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Terrain.Tests;

/// <summary>What owners lay over the ground without touching what was sculpted: paths, areas and holes.</summary>
public sealed class TerrainModifiersTests : IDisposable
{
    private static readonly float[] Narrow = new float[] { 2, 2 };

    private readonly TerrainTableTestsBuilder _builder = new TerrainTableTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void APathIsFlatWithinItsHalfWidthAndEasesBackToTheGroundOverItsBank()
    {
        TerrainTable table = _builder.At(new Vector3(-3, 10, 7)).Build();
        _builder.Shape(Slope);
        Entity road = _builder.AddOwner(1);
        Vector3[] points = new Vector3[] { new Vector3(13, 14, 7), new Vector3(13, 18, 39) };

        _builder.Modifiers.SetPath(road, points, Narrow, 4, TerrainModifierModeType.Set);
        table.SettleNow();

        for (int z = 0; z <= 32; z++)
        {
            float target = 14 + (z / 32f * 4);
            for (int x = 0; x <= 32; x++)
            {
                float height = Height(x - 3, z + 7);
                float ground = 10 + Slope(x, z);
                float off = MathF.Abs(x - 16);
                if (off <= 2)
                {
                    height.Should().BeApproximately(target, 1e-4f);
                }
                else if (off >= 6)
                {
                    height.Should().BeApproximately(ground, 1e-5f);
                }
                else
                {
                    height.Should().BeInRange(MathF.Min(ground, target) - 1e-4f, MathF.Max(ground, target) + 1e-4f);
                }
            }
        }

        Height(17 - 3 + 3, 16 + 7).Should().BeApproximately((16 + 10 + Slope(20, 16)) / 2, 1e-4f, "halfway through its bank the two weigh the same");
    }

    [Fact]
    public void APathLiesBetweenItsPointsInHeightAndWidth()
    {
        TerrainTable table = _builder.Build();
        Entity road = _builder.AddOwner(1);
        Vector3[] points = new Vector3[] { new Vector3(4, 2, 16), new Vector3(16, 4, 16), new Vector3(28, 4, 16) };
        float[] halfWidths = new float[] { 1, 5, 5 };

        _builder.Modifiers.SetPath(road, points, halfWidths, 0, TerrainModifierModeType.Set);
        table.SettleNow();

        Height(10, 16).Should().BeApproximately(3, 1e-4f);
        Height(10, 18.5f).Should().BeApproximately(3, 1e-4f, "it is three metres to either side there");
        Height(10, 19.5f).Should().Be(0, "without a bank its edge is a step");
        Height(22, 20.5f).Should().BeApproximately(4, 1e-4f);
        Height(31, 16).Should().BeApproximately(4, 1e-4f, "it ends round");
        Height(4, 18).Should().Be(0);
    }

    [Fact]
    public void LowerNeverRaisesAndRaiseNeverLowers()
    {
        TerrainTable table = _builder.Build();
        _builder.Shape(Waves);
        Vector3[] river = new Vector3[] { new Vector3(0, 0, 10), new Vector3(32, 0, 10) };
        Vector3[] dyke = new Vector3[] { new Vector3(0, 0, 22), new Vector3(32, 0, 22) };

        _builder.Modifiers.SetPath(_builder.AddOwner(1), river, Narrow, 3, TerrainModifierModeType.Lower);
        _builder.Modifiers.SetPath(_builder.AddOwner(2), dyke, Narrow, 3, TerrainModifierModeType.Raise);
        table.SettleNow();

        int lowered = 0;
        int raised = 0;
        for (float z = 0; z <= 32; z += 0.5f)
        {
            for (float x = 0; x <= 32; x += 0.5f)
            {
                float height = Height(x, z);
                float ground = Waves(x, z);
                if (z < 16)
                {
                    height.Should().BeLessThanOrEqualTo(ground);
                    lowered += Convert.ToInt32(height < ground);
                }
                else
                {
                    height.Should().BeGreaterThanOrEqualTo(ground);
                    raised += Convert.ToInt32(height > ground);
                }
            }
        }

        lowered.Should().BeGreaterThan(100);
        raised.Should().BeGreaterThan(100);
    }

    [Fact]
    public void AnAreaIsLevelInsideItsOutlineWhicheverWayItRuns()
    {
        TerrainTable table = _builder.WithTiles(2, 1).At(new Vector3(0, 1, 0)).Build();
        Vector2[] corner = new Vector2[]
        {
            new Vector2(24, 8), new Vector2(40, 8), new Vector2(40, 16), new Vector2(32, 16), new Vector2(32, 24), new Vector2(24, 24),
        };
        Entity pad = _builder.AddOwner(1);

        _builder.Modifiers.SetArea(pad, corner, 5, 2, TerrainModifierModeType.Set);
        table.SettleNow();

        Height(28, 20).Should().BeApproximately(5, 1e-4f);
        Height(38, 12).Should().BeApproximately(5, 1e-4f, "it crosses the border of two tiles");
        Height(33, 17).Should().BeInRange(1.1f, 4.9f, "the bank runs round its inner corner");
        Height(36, 20).Should().Be(1);
        Height(23, 16).Should().BeApproximately(3, 1e-4f);

        Array.Reverse(corner);
        _builder.Modifiers.SetArea(pad, corner, 5, 2, TerrainModifierModeType.Set);
        table.SettleNow();
        Height(28, 20).Should().BeApproximately(5, 1e-4f);
        Height(36, 20).Should().Be(1);
    }

    [Fact]
    public void WhatAnOwnerLaidIsGoneWithoutATraceWhenItIsRemoved()
    {
        TerrainTable table = _builder.WithTiles(2, 2).Build();
        _builder.Shape(Waves);
        float[] before = Heights(table);
        Entity owner = _builder.AddOwner(1);
        Vector3[] points = new Vector3[] { new Vector3(20, 9, 20), new Vector3(44, 9, 44) };
        Vector2[] square = Square(8, 8, 6);
        _builder.Modifiers.SetPath(owner, points, Narrow, 3, TerrainModifierModeType.Set);
        _builder.Modifiers.SetArea(owner, square, 4, 3, TerrainModifierModeType.Set);
        _builder.Modifiers.SetHole(owner, square);
        _builder.Modifiers.SetLayer(owner, "Rock");
        _builder.Run(2);
        _builder.Modifiers.Has(owner).Should().BeTrue();
        Heights(table).Should().NotEqual(before);
        float height;
        table.TryGetHeight(8, 8, out height).Should().BeFalse();

        _builder.Modifiers.Remove(owner);
        table.IsSettled.Should().BeFalse();
        _builder.Run(1);

        _builder.Modifiers.Has(owner).Should().BeFalse();
        Heights(table).Should().Equal(before);
        table.TryGetHeight(8, 8, out height).Should().BeTrue();
        Layer(32, 32).Should().Be(0);
        Bounds whole = Bounds.Empty;
        foreach (Bounds change in table.Changes)
        {
            whole = whole.Include(in change);
        }

        whole.Min.X.Should().Be(0);
        whole.Max.X.Should().BeInRange(48, 50);
    }

    [Fact]
    public void AnOwnerHasOnePathOneAreaAndOneHole()
    {
        TerrainTable table = _builder.Build();
        Entity owner = _builder.AddOwner(1);
        Vector3[] west = new Vector3[] { new Vector3(4, 3, 4), new Vector3(4, 3, 28) };
        Vector3[] east = new Vector3[] { new Vector3(28, 3, 4), new Vector3(28, 3, 28) };

        _builder.Modifiers.SetPath(owner, west, Narrow, 0, TerrainModifierModeType.Set);
        _builder.Modifiers.SetArea(owner, Square(16, 16, 2), 2, 0, TerrainModifierModeType.Set);
        table.SettleNow();
        Height(4, 16).Should().BeApproximately(3, 1e-4f);
        Height(16, 16).Should().BeApproximately(2, 1e-4f);

        _builder.Modifiers.SetPath(owner, east, Narrow, 0, TerrainModifierModeType.Set);
        table.SettleNow();
        Height(4, 16).Should().Be(0, "its second path takes the place of the first");
        Height(28, 16).Should().BeApproximately(3, 1e-4f);
        Height(16, 16).Should().BeApproximately(2, 1e-4f, "its area is another thing");
    }

    [Fact]
    public void TheGroundIsTheSameInWhateverOrderTheCallsCame()
    {
        TerrainTable table = _builder.Build();
        _builder.Shape(Waves);
        Entity river = _builder.AddOwner(9);
        Entity road = _builder.AddOwner(8);
        Entity other = _builder.AddOwner(7);
        Entity pad = _builder.AddOwner(6);
        Entity cellar = _builder.AddOwner(5);
        Action[] calls = new Action[]
        {
            () => _builder.Modifiers.SetPath(river, new Vector3[] { new Vector3(0, -3, 16), new Vector3(32, -3, 16) }, Narrow, 4, TerrainModifierModeType.Lower),
            () => _builder.Modifiers.SetPath(road, new Vector3[] { new Vector3(16, 2, 0), new Vector3(16, 2, 32) }, Narrow, 4, TerrainModifierModeType.Set),
            () => _builder.Modifiers.SetPath(other, new Vector3[] { new Vector3(0, 1, 0), new Vector3(32, 1, 32) }, Narrow, 4, TerrainModifierModeType.Set),
            () => _builder.Modifiers.SetArea(pad, Square(14, 14, 4), 4, 3, TerrainModifierModeType.Set),
            () => _builder.Modifiers.SetHole(cellar, Square(14, 14, 2)),
        };
        foreach (Action call in calls)
        {
            call();
        }

        table.SettleNow();
        float[] heights = Heights(table);
        Height(16, 17).Should().BeApproximately(4, 1e-4f, "a pad wins over the river and the roads");
        Height(16, 24).Should().BeApproximately(2, 1e-4f, "of two roads the one with the greater id comes last");
        float height;
        table.TryGetHeight(14, 14, out height).Should().BeFalse();

        foreach (Entity owner in new Entity[] { river, road, other, pad, cellar })
        {
            _builder.Modifiers.Remove(owner);
        }

        table.SettleNow();
        for (int i = calls.Length - 1; i >= 0; i--)
        {
            calls[i]();
        }

        table.SettleNow();
        Heights(table).Should().Equal(heights);
        table.TryGetHeight(14, 14, out height).Should().BeFalse();
    }

    [Fact]
    public void AHoleCutsTheCellsThatLieWhollyInItsOutline()
    {
        TerrainTable table = _builder.Build();

        _builder.Modifiers.SetHole(_builder.AddOwner(1), new Vector2[] { new Vector2(8.2f, 8.2f), new Vector2(11.9f, 8.2f), new Vector2(11.9f, 10.1f), new Vector2(8.2f, 10.1f) });
        table.SettleNow();

        for (float z = 0.25f; z < 32; z += 0.5f)
        {
            for (float x = 0.25f; x < 32; x += 0.5f)
            {
                float height;
                bool isCut = x > 8.5f && x < 11.5f && z > 8.5f && z < 10;
                table.TryGetHeight(x, z, out height).Should().Be(!isCut);
            }
        }
    }

    [Fact]
    public void ALayerLiesWhereItsOwnerIsFlat()
    {
        TerrainTable table = _builder.Build();
        _builder.PaintAll(1);
        Entity road = _builder.AddOwner(1);
        Vector3[] points = new Vector3[] { new Vector3(16, 0, 0), new Vector3(16, 0, 32) };

        _builder.Modifiers.SetLayer(road, "Rock");
        _builder.Modifiers.SetPath(road, points, Narrow, 8, TerrainModifierModeType.Set);
        table.SettleNow();

        Layer(16, 16).Should().Be(2);
        Layer(17.9f, 16).Should().Be(2);
        Weight(19, 16, 2).Should().BeInRange(0.3f, 0.7f, "it fades over the bank's first quarter");
        Weight(20.5f, 16, 2).Should().Be(0);

        _builder.Modifiers.SetLayer(road, "Asphalt");
        table.SettleNow();
        Layer(16, 16).Should().Be(1, "this ground has no such layer");

        _builder.Modifiers.SetLayer(road, "Grass");
        table.SettleNow();
        Layer(16, 16).Should().Be(0);
    }

    [Fact]
    public void ALayerTakesTheWeakestOfThreeLayersPlace()
    {
        TerrainTable table = _builder.Build();
        table.BaseControl.Fill(0 | (1 << 8) | (77 << 16));
        table.MarkChanged(0, 0, table.SamplesX - 1, table.SamplesZ - 1, TerrainDataType.Control);
        Entity road = _builder.AddOwner(1);

        _builder.Modifiers.SetLayer(road, "Rock");
        _builder.Modifiers.SetPath(road, new Vector3[] { new Vector3(16, 0, 0), new Vector3(16, 0, 32) }, Narrow, 16, TerrainModifierModeType.Set);
        table.SettleNow();

        Span<float> weights = stackalloc float[3];
        table.GetLayerWeights(18.5f, 16, weights);
        weights[2].Should().BeGreaterThan(0.9f);
        weights[1].Should().Be(0, "dirt was the weaker of the two it was laid over");
        table.GetLayerWeights(21.5f, 16, weights);
        weights[1].Should().BeApproximately(0.3f, 0.01f, "where the road is all but gone the two stay as they were");
        weights[2].Should().Be(0);
    }

    [Fact]
    public void TwoTilesComeToTheSameWhereTheyMeet()
    {
        TerrainTable table = _builder.WithTiles(2, 2).At(new Vector3(0.1f, 0.7f, -3.3f)).Build();
        _builder.Shape(Waves);
        Random random = new Random(3);
        for (int i = 0; i < 12; i++)
        {
            Entity owner = _builder.AddOwner((ulong)i + 1);
            Vector3[] points = new Vector3[5];
            float[] halfWidths = new float[5];
            for (int p = 0; p < points.Length; p++)
            {
                points[p] = new Vector3(random.NextSingle() * 64, random.NextSingle() * 5, random.NextSingle() * 60);
                halfWidths[p] = random.NextSingle() * 4;
            }

            _builder.Modifiers.SetPath(owner, points, halfWidths, random.NextSingle() * 6, (TerrainModifierModeType)(i % 3));
            _builder.Modifiers.SetLayer(owner, "Rock");
            _builder.Modifiers.SetArea(owner, Square(random.NextSingle() * 64, random.NextSingle() * 60, 3), 2, 5, TerrainModifierModeType.Set);
        }

        table.SettleNow();
        float[] west = new float[65 * 65];
        float[] east = new float[65 * 65];
        uint[] westControl = new uint[65 * 65];
        uint[] eastControl = new uint[65 * 65];
        byte[] cells = new byte[64 * 64];
        ModifierRaster raster = new ModifierRaster();
        raster.Lay(table.Grid, 0, 1, _builder.Modifiers.Order, west, westControl, cells);
        raster.Lay(table.Grid, 1, 1, _builder.Modifiers.Order, east, eastControl, cells);

        int shaped = 0;
        for (int row = 0; row < 65; row++)
        {
            east[row * 65].Should().Be(west[(row * 65) + 64]);
            eastControl[row * 65].Should().Be(westControl[(row * 65) + 64]);
            shaped += Convert.ToInt32(west[(row * 65) + 64] != 0);
        }

        shaped.Should().BeGreaterThan(20);
    }

    [Fact]
    public void WhatWasLaidBeforeAGroundWasLoadedIsThereWhenItIs()
    {
        TerrainTable table = _builder.Build();
        Entity owner = _builder.AddOwner(1);
        table.Unload();

        _builder.Modifiers.SetArea(owner, Square(16, 16, 4), 6, 1, TerrainModifierModeType.Set);
        _builder.Run(1);
        _builder.Create();

        Height(16, 16).Should().BeApproximately(6, 1e-4f);

        table.Unload();
        _builder.Game.Entities.Destroy(owner);
        _builder.Run(2);
        _builder.Modifiers.Has(owner).Should().BeFalse("an owner may also go while there is no ground");
    }

    [Fact]
    public void ADestroyedOwnerTakesWhatItLaidWithIt()
    {
        _builder.Build();
        Entity owner = _builder.AddOwner(1);
        _builder.Modifiers.SetArea(owner, Square(16, 16, 4), 6, 1, TerrainModifierModeType.Set);
        _builder.Run(1);
        Height(16, 16).Should().BeApproximately(6, 1e-4f);

        _builder.Game.Entities.Destroy(owner);
        _builder.Run(2);

        Height(16, 16).Should().Be(0);
        _builder.Modifiers.Has(owner).Should().BeFalse();
    }

    [Fact]
    public void MoreOwnersThanTheMostAreToldAndLeftOut()
    {
        TerrainTable table = _builder.Build();
        for (int i = 0; i < TerrainModifiers.MostOwners; i++)
        {
            _builder.Modifiers.SetArea(_builder.AddOwner((ulong)i + 1), Square(4, 4, 1), 1, 0, TerrainModifierModeType.Set);
        }

        Entity last = _builder.AddOwner(90000);
        _builder.Modifiers.SetArea(last, Square(16, 16, 4), 6, 0, TerrainModifierModeType.Set);
        table.SettleNow();

        _builder.Modifiers.Has(last).Should().BeFalse();
        Height(16, 16).Should().Be(0);
        _builder.Warnings().Should().Contain("4096");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1025)]
    public void APathOfTooFewOrTooManyPointsIsToldAndLeftOut(int count)
    {
        TerrainTable table = _builder.Build();
        Entity owner = _builder.AddOwner(1);
        _builder.Modifiers.SetPath(owner, new Vector3[] { new Vector3(0, 5, 0), new Vector3(32, 5, 32) }, Narrow, 0, TerrainModifierModeType.Set);

        _builder.Modifiers.SetPath(owner, new Vector3[count], new float[count], 0, TerrainModifierModeType.Set);
        table.SettleNow();

        Height(16, 16).Should().Be(0);
        _builder.Warnings().Should().Contain("Owner");
    }

    [Fact]
    public void AMovedOwnerSetAnewAllocatesNothing()
    {
        TerrainTable table = _builder.Build();
        Entity owner = _builder.AddOwner(1);
        Vector2[] square = Square(16, 16, 4);
        float height = 1;
        Action move = () =>
        {
            height += 0.01f;
            _builder.Modifiers.SetArea(owner, square, height, 2, TerrainModifierModeType.Set);
        };
        move();
        table.SettleNow();

        Allocations.Least(move).Should().Be(0);
    }

    private static float Slope(float x, float z)
    {
        return (0.3f * x) - (0.1f * z);
    }

    private static float Waves(float x, float z)
    {
        return (2 * MathF.Sin(x * 0.7f)) + MathF.Cos(z * 1.1f);
    }

    private static Vector2[] Square(float x, float z, float half)
    {
        return new Vector2[] { new Vector2(x - half, z - half), new Vector2(x + half, z - half), new Vector2(x + half, z + half), new Vector2(x - half, z + half) };
    }

    private static float[] Heights(TerrainTable table)
    {
        float[] heights = new float[table.SamplesX * table.SamplesZ];
        for (int i = 0; i < heights.Length; i++)
        {
            table.TryGetHeight(table.Origin.X + (i % table.SamplesX * table.Cell), table.Origin.Z + (i / table.SamplesX * table.Cell), out heights[i]);
        }

        return heights;
    }

    private float Height(float x, float z)
    {
        float height;
        _builder.Table.TryGetHeight(x, z, out height).Should().BeTrue();
        return height;
    }

    private int Layer(float x, float z)
    {
        int layer;
        Tag surface;
        _builder.Table.TryGetSurface(x, z, out layer, out surface).Should().BeTrue();
        return layer;
    }

    private float Weight(float x, float z, int layer)
    {
        Span<float> weights = stackalloc float[3];
        _builder.Table.GetLayerWeights(x, z, weights);
        return weights[layer];
    }
}
