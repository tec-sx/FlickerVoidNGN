using System.Numerics;
using Straylight.Extensions.Terrain.Brushes;
using Straylight.Extensions.Terrain.Ground;

namespace Straylight.Extensions.Terrain.Tests.Brushes;

/// <summary>What a stamp of each brush does to the sculpted and painted ground.</summary>
public sealed class TerrainBrushesTests : IDisposable
{
    private delegate void Brush(TerrainTable ground, in BrushStamp stamp);

    private readonly TerrainTableTestsBuilder _builder = new TerrainTableTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ABrushWeighsAllInItsMiddleHalfInTheMiddleOfItsSoftRimAndNothingAtItsEnd()
    {
        TerrainBrushes.Weight(0, 8, 0.5f).Should().Be(1);
        TerrainBrushes.Weight(4, 8, 0.5f).Should().Be(1);
        TerrainBrushes.Weight(6, 8, 0.5f).Should().BeApproximately(0.5f, 1e-6f);
        TerrainBrushes.Weight(8, 8, 0.5f).Should().Be(0);
        TerrainBrushes.Weight(7.9f, 8, 0).Should().Be(1, "without a falloff it is hard to its end");
        TerrainBrushes.Weight(8.1f, 8, 0).Should().Be(0);
    }

    [Fact]
    public void RaiseLiftsEightMetresASecondAndLowersWhenInverted()
    {
        TerrainTable table = _builder.At(new Vector3(100, 5, -20)).Build();
        BrushStamp stamp = At(116, -4);

        TerrainBrushes.Raise(table, in stamp);
        Sample(32, 32).Should().BeApproximately(4, 1e-4f, "half as strong for a second");
        Sample(32, 44).Should().BeApproximately(2, 1e-4f, "in the middle of its soft rim");
        Sample(32, 48).Should().Be(0);

        stamp.IsInverted = true;
        TerrainBrushes.Raise(table, in stamp);
        Sample(32, 32).Should().BeApproximately(0, 1e-4f);
    }

    [Theory]
    [InlineData("Raise")]
    [InlineData("Level")]
    [InlineData("Noise")]
    [InlineData("Damp")]
    [InlineData("Paint")]
    public void ASecondIsTheSameHoweverManyFramesItTakes(string name)
    {
        TerrainTable table = _builder.Build();
        Brush brush = Find(name);
        Lay(brush, 10, 0.3f);
        float[] few = Values(table);
        Reset(table);
        Lay(brush, 100, 0.3f);
        float[] many = Values(table);

        few.Max(MathF.Abs).Should().BeGreaterThan(0.3f);
        float apart = 0;
        for (int i = 0; i < few.Length; i++)
        {
            apart = MathF.Max(apart, MathF.Abs(few[i] - many[i]));
        }

        // Paint and damp have 8 bits, so they are off by some of their 255 steps here and there, and by none on the whole.
        bool isRounded = name == "Damp" || name == "Paint";
        apart.Should().BeLessThan(isRounded ? 0.12f : 0.001f);
        few.Average().Should().BeApproximately(many.Average(), 0.002f);
    }

    [Fact]
    public void AWeakBrushStillPaintsAtAHighFrameRate()
    {
        TerrainTable table = _builder.Build();
        BrushStamp stamp = At(16, 16);
        stamp.Strength = 0.02f;
        stamp.Seconds = 1f / 240;
        for (int i = 0; i < 480; i++)
        {
            stamp.Number = (uint)i;
            TerrainBrushes.Paint(table, in stamp, 1);
        }

        float mean = 0;
        for (int x = 28; x <= 36; x++)
        {
            mean += Blend(x, 32) / 9;
        }

        mean.Should().BeApproximately(1 - MathF.Exp(-0.4f), 0.03f);
    }

    [Fact]
    public void SmoothLowersASpikeAndRaisesNothingAboveIt()
    {
        TerrainTable table = _builder.Build();
        _builder.Shape((x, z) => x == 16 && z == 16 ? 9 : 0);
        BrushStamp stamp = At(16, 16);
        for (int i = 0; i < 30; i++)
        {
            TerrainBrushes.Smooth(table, in stamp);
        }

        table.BaseHeights.ToArray().Max().Should().BeLessThan(2);
        table.BaseHeights.ToArray().Min().Should().BeGreaterThanOrEqualTo(0);
        Sample(31, 31).Should().BeApproximately(Sample(33, 33), 1e-4f, "it does not hang on the order of its samples");
        Sample(31, 32).Should().BeApproximately(Sample(32, 31), 1e-4f);
    }

    [Fact]
    public void LevelComesToTheHeightAndStops()
    {
        TerrainTable table = _builder.At(new Vector3(0, 3, 0)).Build();
        _builder.Shape((x, z) => MathF.Sin(x) + 2);
        BrushStamp stamp = At(16, 16);
        stamp.Strength = 1;
        for (int i = 0; i < 20; i++)
        {
            TerrainBrushes.Level(table, in stamp, 4.5f);
        }

        Sample(30, 32).Should().BeApproximately(1.5f, 1e-4f, "the height is the world's");
        Sample(0, 0).Should().Be(2);
    }

    [Fact]
    public void ATerraceIsMadeOfWholeSteps()
    {
        TerrainTable table = _builder.Build();
        _builder.Shape((x, z) => x * 0.37f);
        BrushStamp stamp = At(16, 16);
        stamp.Strength = 1;
        for (int i = 0; i < 20; i++)
        {
            TerrainBrushes.Terrace(table, in stamp, 1.5f, 1);
        }

        for (int x = 20; x < 44; x++)
        {
            float steps = Sample(x, 32) / 1.5f;
            steps.Should().BeApproximately(MathF.Round(steps), 1e-3f);
        }

        Sample(43, 32).Should().BeGreaterThan(Sample(21, 32));
    }

    [Fact]
    public void ErosionIsTheSameForTheSameStrokeAndStaysUnderTheBrush()
    {
        TerrainTable table = _builder.WithTiles(2, 2).Build();
        _builder.Shape((x, z) => (0.5f * x) + (2 * MathF.Sin(z * 0.5f)));
        float[] before = table.BaseHeights.ToArray();
        BrushStamp stamp = new BrushStamp();
        stamp.Centre = new Vector2(32, 32);
        stamp.Radius = 14;
        stamp.Falloff = 0.4f;
        stamp.Strength = 1;
        stamp.Seconds = 0.1f;
        Erode(table, stamp);
        float[] first = table.BaseHeights.ToArray();
        before.CopyTo(table.BaseHeights);
        Erode(table, stamp);

        table.BaseHeights.ToArray().Should().Equal(first);
        double sumBefore = 0;
        double sumAfter = 0;
        double moved = 0;
        for (int i = 0; i < first.Length; i++)
        {
            float x = (i % table.SamplesX) * table.Cell;
            float z = (i / table.SamplesX) * table.Cell;
            if (Vector2.Distance(new Vector2(x, z), stamp.Centre) > stamp.Radius)
            {
                first[i].Should().Be(before[i]);
            }

            sumBefore += before[i];
            sumAfter += first[i];
            moved += Math.Abs(first[i] - before[i]);
        }

        moved.Should().BeGreaterThan(100);
        sumAfter.Should().BeInRange(sumBefore * 0.98, sumBefore, "it carries ground down and out from under the brush, and makes none");
        first.Should().OnlyContain(height => float.IsFinite(height));
    }

    [Fact]
    public void AHoleIsTheCellsUnderTheBrushAndIsMended()
    {
        TerrainTable table = _builder.Build();
        BrushStamp stamp = At(16, 16);
        stamp.Radius = 1;

        TerrainBrushes.Hole(table, in stamp);
        table.SettleNow();
        float height;
        table.TryGetHeight(16.3f, 15.7f, out height).Should().BeFalse();
        table.TryGetHeight(16.9f, 16.9f, out height).Should().BeTrue();
        table.BaseCells.ToArray().Count(cell => cell != 0).Should().Be(12);

        stamp.IsInverted = true;
        TerrainBrushes.Hole(table, in stamp);
        table.BaseCells.ToArray().Should().OnlyContain(cell => cell == 0);
    }

    [Fact]
    public void PaintingALayerForLongMakesItTheOnlyOne()
    {
        TerrainTable table = _builder.Build();
        _builder.Paint(32, 32, 0, 1, 150);
        Paint(2, 2, false);

        table.BaseControl[(32 * table.SamplesX) + 32].Should().Be(2);
        table.BaseControl[0].Should().Be(0);
        table.SettleNow();
        Span<float> weights = stackalloc float[3];
        table.GetLayerWeights(16, 16, weights);
        weights[2].Should().Be(1);
    }

    [Fact]
    public void PaintingAThirdLayerEatsTheWeakerOfTheTwoThereWereFirst()
    {
        TerrainTable table = _builder.Build();
        table.BaseControl.Fill(0 | (1 << 8) | (64 << 16));
        Paint(2, 0.1f, false);

        int[] weights = Weights(32, 32);
        weights[0].Should().BeGreaterThan(100, "the stronger stays below");
        weights[1].Should().Be(0);
        weights[2].Should().BeGreaterThan(40);

        table.BaseControl.Fill(0 | (1 << 8) | (200 << 16));
        Paint(2, 0.1f, false);
        weights = Weights(32, 32);
        weights[0].Should().Be(0);
        weights[1].Should().BeGreaterThan(100);
        weights[2].Should().BeGreaterThan(40);
    }

    [Fact]
    public void AnInvertedPaintBrushTakesItsLayerAway()
    {
        TerrainTable table = _builder.Build();
        table.BaseControl.Fill(0 | (1 << 8) | (200 << 16));
        Paint(1, 2, true);
        Weights(32, 32).Should().Equal(255, 0, 0);

        table.BaseControl.Fill(0 | (1 << 8) | (50 << 16));
        Paint(0, 2, true);
        Weights(32, 32).Should().Equal(0, 255, 0);

        Paint(1, 2, true);
        Weights(32, 32).Should().Equal(0, 255, 0);
    }

    [Fact]
    public void ToneMultipliesThePaintAndDampIsKeptApart()
    {
        TerrainTable table = _builder.Build();
        BrushStamp stamp = At(16, 16);
        stamp.Strength = 1;
        for (int i = 0; i < 3; i++)
        {
            stamp.Number = (uint)i;
            TerrainBrushes.Tone(table, in stamp, new Vector3(0.5f, 1, 1.5f));
            TerrainBrushes.Damp(table, in stamp);
        }

        uint tone = table.Tone[(32 * table.SamplesX) + 32];
        (tone & 255).Should().Be(64);
        ((tone >> 8) & 255).Should().Be(128);
        ((tone >> 16) & 255).Should().Be(192);
        (tone >> 24).Should().Be(255);

        stamp.IsInverted = true;
        for (int i = 0; i < 3; i++)
        {
            TerrainBrushes.Tone(table, in stamp, Vector3.Zero);
            TerrainBrushes.Damp(table, in stamp);
        }

        table.Tone[(32 * table.SamplesX) + 32].Should().Be(TerrainGrid.NoTone);
    }

    [Fact]
    public void ARampGoesEvenlyFromOneEndToTheOther()
    {
        TerrainTable table = _builder.At(new Vector3(0, 1, 0)).Build();

        TerrainBrushes.Ramp(table, new Vector3(4, 1, 16), new Vector3(28, 9, 16), 3, 0.5f);

        Sample(8, 32).Should().BeApproximately(0, 1e-4f);
        Sample(32, 32).Should().BeApproximately(4, 1e-4f);
        Sample(56, 32).Should().BeApproximately(8, 1e-4f);
        Sample(32, 35).Should().BeApproximately(4, 1e-4f);
        Sample(32, 38).Should().Be(0);
        Sample(32, 36).Should().BeInRange(1, 3.9f);
    }

    [Fact]
    public void AStampLaysAPictureTurnedAtItsPlace()
    {
        TerrainTable table = _builder.Build();
        _builder.Shape((x, z) => 1);

        // White along one side, black on the other.
        float[] picture = new float[] { 0, 1, 0, 1 };
        TerrainBrushes.Stamp(table, picture, 2, new Vector3(16, 1, 16), 8, 0, 6, TerrainModifierModeType.Raise);
        Sample(24, 32).Should().BeApproximately(1, 1e-4f);
        Sample(32, 32).Should().BeApproximately(4, 1e-4f);
        Sample(40, 32).Should().BeApproximately(7, 1e-4f);
        Sample(41, 32).Should().Be(1);

        _builder.Shape((x, z) => 1);
        TerrainBrushes.Stamp(table, picture, 2, new Vector3(16, 1, 16), 8, MathF.PI / 2, 6, TerrainModifierModeType.Lower);
        Sample(32, 40).Should().BeApproximately(-5, 1e-3f, "turned a quarter, what lay east lies south");
        Sample(32, 25).Should().BeInRange(-1, 1);
    }

    [Fact]
    public void HeightsStayWithinTheirRangeAndTheTilesUnderTheBrushWait()
    {
        TerrainTable table = _builder.WithTiles(3, 1).Build();
        table.SettleNow();
        BrushStamp stamp = At(48, 16);
        stamp.Radius = 4;
        stamp.Seconds = 1e6f;
        stamp.Strength = 1;

        TerrainBrushes.Raise(table, in stamp);
        Sample(96, 32).Should().Be(8000);
        (table.Waiting[0] & TileFlags.Ground).Should().Be(TileFlags.None);
        (table.Waiting[1] & TileFlags.Ground).Should().Be(TileFlags.Ground);
        (table.Waiting[2] & TileFlags.Ground).Should().Be(TileFlags.None);

        stamp.IsInverted = true;
        TerrainBrushes.Raise(table, in stamp);
        TerrainBrushes.Raise(table, in stamp);
        Sample(96, 32).Should().Be(-2000);
    }

    [Theory]
    [InlineData("Raise")]
    [InlineData("Smooth")]
    [InlineData("Level")]
    [InlineData("Noise")]
    [InlineData("Terrace")]
    [InlineData("Erode")]
    [InlineData("Paint")]
    [InlineData("Tone")]
    [InlineData("Damp")]
    [InlineData("Hole")]
    public void AStampAllocatesNothingAndMayLieOffTheGround(string name)
    {
        TerrainTable table = _builder.Build();
        Brush brush = Find(name);
        BrushStamp stamp = At(0, 0);
        brush(table, in stamp);

        Allocations.Least(() => brush(table, in stamp)).Should().Be(0);
        BrushStamp off = At(500, -500);
        brush(table, in off);
    }

    private static BrushStamp At(float x, float z)
    {
        BrushStamp stamp = new BrushStamp();
        stamp.Centre = new Vector2(x, z);
        stamp.Radius = 8;
        stamp.Falloff = 0.5f;
        stamp.Strength = 0.5f;
        stamp.Seconds = 1;
        return stamp;
    }

    private static Brush Find(string name)
    {
        return name switch
        {
            "Raise" => TerrainBrushes.Raise,
            "Smooth" => TerrainBrushes.Smooth,
            "Level" => (TerrainTable ground, in BrushStamp stamp) => TerrainBrushes.Level(ground, in stamp, 3),
            "Noise" => (TerrainTable ground, in BrushStamp stamp) => TerrainBrushes.Noise(ground, in stamp, 6, 5),
            "Terrace" => (TerrainTable ground, in BrushStamp stamp) => TerrainBrushes.Terrace(ground, in stamp, 1, 0.5f),
            "Erode" => TerrainBrushes.Erode,
            "Paint" => (TerrainTable ground, in BrushStamp stamp) => TerrainBrushes.Paint(ground, in stamp, 1),
            "Tone" => (TerrainTable ground, in BrushStamp stamp) => TerrainBrushes.Tone(ground, in stamp, new Vector3(0.4f)),
            "Hole" => TerrainBrushes.Hole,
            _ => TerrainBrushes.Damp,
        };
    }

    private static void Erode(TerrainTable table, BrushStamp stamp)
    {
        for (int i = 0; i < 20; i++)
        {
            stamp.Number = (uint)i;
            TerrainBrushes.Erode(table, in stamp);
        }
    }

    private static void Reset(TerrainTable table)
    {
        table.BaseHeights.Clear();
        table.BaseControl.Clear();
        table.Tone.Fill(TerrainGrid.NoTone);
    }

    private static float[] Values(TerrainTable table)
    {
        float[] values = new float[table.BaseHeights.Length];
        for (int i = 0; i < values.Length; i++)
        {
            uint control = table.BaseControl[i];
            float cover = (control & 255) == 1 ? 1 : ((control >> 16) & 255) / 255f;
            values[i] = table.BaseHeights[i] + cover + ((table.Tone[i] >> 24) / 255f);
        }

        return values;
    }

    private void Lay(Brush brush, int steps, float strength)
    {
        BrushStamp stamp = At(16, 16);
        stamp.Strength = strength;
        stamp.Seconds = 1f / steps;
        for (int i = 0; i < steps; i++)
        {
            stamp.Number = (uint)i;
            brush(_builder.Table, in stamp);
        }
    }

    private void Paint(int layer, float seconds, bool inverted)
    {
        BrushStamp stamp = At(16, 16);
        stamp.Strength = 1;
        stamp.IsInverted = inverted;
        stamp.Seconds = 1f / 60;
        for (int i = 0; i < seconds * 60; i++)
        {
            stamp.Number = (uint)i;
            TerrainBrushes.Paint(_builder.Table, in stamp, layer);
        }
    }

    private float Sample(int x, int z)
    {
        return _builder.Table.BaseHeights[(z * _builder.Table.SamplesX) + x];
    }

    private float Blend(int x, int z)
    {
        return ((_builder.Table.BaseControl[(z * _builder.Table.SamplesX) + x] >> 16) & 255) / 255f;
    }

    private int[] Weights(int x, int z)
    {
        uint control = _builder.Table.BaseControl[(z * _builder.Table.SamplesX) + x];
        int blend = (int)((control >> 16) & 255);
        int[] weights = new int[3];
        weights[control & 255] += 255 - blend;
        weights[(control >> 8) & 255] += blend;
        return weights;
    }
}
