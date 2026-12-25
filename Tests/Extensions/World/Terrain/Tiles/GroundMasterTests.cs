using System.Numerics;
using Straylight.Extensions.Terrain.Ground;

namespace Straylight.Extensions.Terrain.Tests.Tiles;

/// <summary>The master <c>Ground</c>, drawn: what its layers, tone, damp, cliffs and scattering do to a picture.</summary>
public sealed class GroundMasterTests : IDisposable
{
    private const int Grass = 0;
    private const int Dirt = 1;
    private const string Mine = "Materials/Mine.slmat";

    private readonly GroundMasterTestsBuilder _builder = new GroundMasterTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ALayerShowsItsPainting()
    {
        _builder.Build();

        _builder.Ground.PaintAll(Grass);
        Vector3 grass = _builder.DrawMean();
        _builder.Ground.PaintAll(Dirt);
        Vector3 dirt = _builder.DrawMean();

        grass.Y.Should().BeGreaterThan(grass.X).And.BeGreaterThan(grass.Z * 1.5f);
        dirt.X.Should().BeGreaterThan(dirt.Y * 1.15f).And.BeGreaterThan(dirt.Z * 1.5f);
    }

    [Fact]
    public void TheToneMultipliesThePaintAndDampDarkensIt()
    {
        _builder.Build();
        Vector3 plain = _builder.DrawMean();

        _builder.Tone(64, 64, 64, 0);
        Vector3 dark = _builder.DrawMean();
        _builder.Tone(192, 128, 64, 0);
        Vector3 warm = _builder.DrawMean();
        _builder.Tone(128, 128, 128, 255);
        Vector3 damp = _builder.DrawMean();

        dark.Y.Should().BeInRange(plain.Y * 0.35f, plain.Y * 0.65f, "half the middle is half the paint, before the picture is graded");
        warm.X.Should().BeGreaterThan(plain.X * 1.2f);
        warm.Z.Should().BeLessThan(plain.Z * 0.8f);
        damp.Y.Should().BeInRange(plain.Y * 0.4f, plain.Y * 0.72f, "damp takes 45 in the hundred");
    }

    [Fact]
    public void ALayerTakesItsAutumnsAndItsWintersColourWithTheMoodsLeaves()
    {
        TerrainTable table = _builder.Build();
        TerrainLayer[] layers = table.Layers.ToArray();
        layers[Grass].Autumn = new Vector3(0.45f, 0.2f, 0.05f);
        layers[Grass].Winter = new Vector3(0.3f, 0.3f, 0.3f);
        table.SetLayers(layers);
        _builder.Ground.PaintAll(Grass);

        Vector3 summer = _builder.DrawMean();
        _builder.SetSeason(1, 0);
        Vector3 autumn = _builder.DrawMean();
        _builder.SetSeason(1, 1);
        Vector3 winter = _builder.DrawMean();
        _builder.Ground.PaintAll(Dirt);
        Vector3 dirt = _builder.DrawMean();
        _builder.SetSeason(0, 0);

        summer.Y.Should().BeGreaterThan(summer.X);
        autumn.X.Should().BeGreaterThan(autumn.Y * 1.5f).And.BeGreaterThan(autumn.Z * 3);
        winter.X.Should().BeApproximately(winter.Y, winter.Y * 0.2f);
        winter.Z.Should().BeGreaterThan(winter.Y * 0.6f);
        Vector3.Distance(dirt, _builder.DrawMean()).Should().BeLessThan(0.02f, "dirt names no colour for the year");
    }

    [Fact]
    public void SteepGroundShowsTheCliffsLayerWhateverIsPaintedOnIt()
    {
        _builder.Build();
        _builder.Ground.Shape((x, z) => x * MathF.Tan(25 * MathF.PI / 180));
        _builder.LookAt(new Vector3(16, 8, 16));
        Vector3 slope = _builder.DrawMean();

        _builder.Ground.Shape((x, z) => x * MathF.Tan(65 * MathF.PI / 180));
        _builder.LookAt(new Vector3(16, 34, 16));
        Vector3 cliff = _builder.DrawMean();

        (slope.Y / slope.Z).Should().BeGreaterThan(2, "a slope is still a meadow");
        (cliff.Y / cliff.Z).Should().BeLessThan(1.6f, "a cliff is rock");
    }

    [Fact]
    public void AScatteredPaintingIsNotSeenToRepeatAndOneLaidSideBySideIs()
    {
        const string Laid = """
            { "parent": "Extensions/Terrain/Materials/Ground.slmat", "parameters": { "scale1": 2, "scatter1": 0, "scale2": 2, "layer2": "Extensions/Terrain/Paintings/Dirt.jpg", "cliff": -1 } }
            """;
        _builder.WithMaterial(Mine, Laid).Build();
        const int Repeat = (int)(2 * GroundMasterTestsBuilder.Size / GroundMasterTestsBuilder.Across);

        _builder.Ground.PaintAll(Dirt);
        float laid = GroundMasterTestsBuilder.AlikeAside(_builder.Draw(), Repeat);
        _builder.Ground.PaintAll(2);
        float scattered = GroundMasterTestsBuilder.AlikeAside(_builder.Draw(), Repeat);

        laid.Should().BeGreaterThan(0.6f);
        scattered.Should().BeLessThan(0.25f);
    }

    [Fact]
    public void WhereTwoLayersMeetEachKeepsItsOwnSide()
    {
        TerrainTable table = _builder.Build();
        for (int z = 0; z < table.SamplesZ; z++)
        {
            for (int x = 32; x < table.SamplesX; x++)
            {
                table.BaseControl[(z * table.SamplesX) + x] = Dirt;
            }
        }

        table.MarkChanged(0, 0, table.SamplesX - 1, table.SamplesZ - 1, Terrain.Ground.TerrainDataType.Control);
        table.SettleNow();

        Vector3[] pixels = _builder.Draw();

        const int Half = GroundMasterTestsBuilder.Size / 2;
        Vector3 west = GroundMasterTestsBuilder.Mean(pixels, 0, Half - 20);
        Vector3 east = GroundMasterTestsBuilder.Mean(pixels, Half + 20, GroundMasterTestsBuilder.Size);
        west.Y.Should().BeGreaterThan(west.X);
        east.X.Should().BeGreaterThan(east.Y);
    }

    [Fact]
    public void AMaterialThatIsMissingIsToldAndTheExtensionsOwnIsDrawn()
    {
        _builder.Ground.WithMaterial("Materials/Lost.slmat");
        _builder.Build();

        Vector3 grass = _builder.DrawMean();

        _builder.Ground.Warnings().Should().Contain("Materials/Lost.slmat");
        grass.Y.Should().BeGreaterThan(grass.X);
    }
}
