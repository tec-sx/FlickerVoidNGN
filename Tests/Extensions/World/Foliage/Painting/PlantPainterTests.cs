using Straylight.Extensions.Foliage.Painting;
using Straylight.Extensions.Foliage.Plants;

namespace Straylight.Extensions.Foliage.Tests.Painting;

public sealed class PlantPainterTests
{
    private const int Side = PlantPainter.AtlasSize;

    [Theory]
    [InlineData(StrokeType.Broad, false)]
    [InlineData(StrokeType.Pointed, false)]
    [InlineData(StrokeType.Needle, false)]
    [InlineData(StrokeType.Frond, false)]
    [InlineData(StrokeType.Petal, false)]
    [InlineData(StrokeType.Blade, false)]
    [InlineData(StrokeType.Reed, false)]
    [InlineData(StrokeType.Blade, true)]
    [InlineData(StrokeType.Reed, true)]
    public void AStrokeCoversItsTileInSeveralValuesAndFarLevelsKeepItsCover(StrokeType stroke, bool heads)
    {
        byte[] texels = new byte[PlantPainter.CountBytes(Side)];

        PlantPainter.PaintAtlas(stroke, heads, 1, texels);

        float cover = CoverOf(texels, 0, Side);
        cover.Should().BeInRange(0.04f, 0.85f);
        int start = 0;
        int side = Side;
        while (side > 32)
        {
            start += side * side * 4;
            side /= 2;
        }

        CoverOf(texels, start, side).Should().BeApproximately(cover, 0.08f);
        HashSet<int> values = new HashSet<int>();
        for (int i = 0; i < Side * Side; i++)
        {
            if (texels[(i * 4) + 3] > 200)
            {
                values.Add(texels[i * 4] / 32);
            }
        }

        values.Count.Should().BeGreaterThan(3);
    }

    [Fact]
    public void TheLowerTilesOfAClumpAreTheUpperOnesDarker()
    {
        byte[] texels = new byte[PlantPainter.CountBytes(Side)];
        PlantPainter.PaintAtlas(StrokeType.Broad, false, 1, texels);
        int upper = ((128 * Side) + 128) * 4;
        int lower = (((128 + 256) * Side) + 128) * 4;

        texels[lower].Should().BeLessThan(texels[upper]);
        texels[lower + 3].Should().Be(texels[upper + 3]);
    }

    [Fact]
    public void BarkRepeatsWithoutASeam()
    {
        byte[] texels = new byte[PlantPainter.CountBytes(PlantPainter.BarkSize)];
        PlantPainter.PaintBark(1, texels);

        int across = 0;
        for (int y = 0; y < PlantPainter.BarkSize; y++)
        {
            int row = y * PlantPainter.BarkSize * 4;
            across += Math.Abs(texels[row] - texels[row + ((PlantPainter.BarkSize - 1) * 4)]);
        }

        (across / PlantPainter.BarkSize).Should().BeLessThan(16);
    }

    private static float CoverOf(byte[] texels, int start, int side)
    {
        int covered = 0;
        for (int i = 0; i < side * side; i++)
        {
            if (texels[start + (i * 4) + 3] >= 128)
            {
                covered++;
            }
        }

        return (float)covered / (side * side);
    }
}
