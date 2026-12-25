using System.Numerics;

using Straylight.Editor.Assets.Models;

namespace Straylight.Editor.Assets.Tests.Models;

public sealed class PreviewPainterTests
{
    private const int Size = 16;

    private static readonly byte[] Orange = new byte[] { 245, 166, 35, 255 };

    [Fact]
    public void PaintsALineAcrossThePixelsItCovers()
    {
        byte[] pixels = new byte[Size * Size * 4];

        PreviewPainter.Line(pixels, Size, Size, new Vector2(2, 8), new Vector2(14, 8), 2, Orange);

        pixels[((8 * Size) + 8) * 4].Should().Be(245);
        pixels[((2 * Size) + 8) * 4].Should().Be(0, "a row far off the line keeps its colour");
    }

    [Fact]
    public void BlendsADotByItsAlphaAndKeepsInsideThePicture()
    {
        byte[] pixels = new byte[Size * Size * 4];
        byte[] half = new byte[] { 200, 100, 0, 128 };

        PreviewPainter.Dot(pixels, Size, Size, new Vector2(0, 0), 3, half);

        pixels[0].Should().BeInRange(99, 101);
        pixels[3].Should().Be(255);
    }
}
