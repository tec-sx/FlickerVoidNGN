using System.Numerics;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Painting.Tests;

/// <summary>Glows, cuts and patterns, by how much of the picture they cover and where.</summary>
public sealed class PaintEffectTests
{
    private const int Side = 100;
    private static readonly PaintColor Red = new PaintColor(255, 0, 0, 255);
    private static readonly PaintColor Blue = new PaintColor(0, 0, 255, 255);

    [Fact]
    public void AGlowFallsFromTheEdgeToItsReachAndLeavesTheBoxAlone()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        PaintBox box = new PaintBox(new Vector2(30, 30), new Vector2(40, 40), PaintColor.Clear);
        builder.List.AddGlow(builder.AddPlainGroup(), box, new PaintGlow { Reach = 20, Color = Red });

        uint[] pixels = builder.Draw(Side, Side);

        At(pixels, 50, 50).Should().Be(0);
        At(pixels, 50, 29).Should().BeGreaterThan(235);
        At(pixels, 50, 19).Should().BeInRange(50, 70);
        At(pixels, 50, 9).Should().Be(0);
        At(pixels, 20, 20).Should().BeLessThan(At(pixels, 50, 20));
    }

    [Fact]
    public void AShadowLiesAsideAndAGlowInsideStaysInTheBox()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        int group = builder.AddPlainGroup();
        PaintBox box = new PaintBox(new Vector2(10, 10), new Vector2(30, 30), PaintColor.Clear);
        builder.List.AddGlow(group, box, new PaintGlow { Offset = new Vector2(0, 8), Reach = 1, Color = Red });
        PaintBox other = new PaintBox(new Vector2(60, 10), new Vector2(30, 30), PaintColor.Clear);
        builder.List.AddGlow(group, other, new PaintGlow { Reach = 10, Color = Red, IsInside = true });

        uint[] pixels = builder.Draw(Side, Side);

        At(pixels, 25, 44).Should().Be(255);
        At(pixels, 25, 30).Should().Be(0);
        At(pixels, 25, 8).Should().Be(0);
        At(pixels, 25, 49).Should().Be(0);
        At(pixels, 75, 10).Should().BeGreaterThan(220);
        At(pixels, 75, 9).Should().Be(0);
        At(pixels, 75, 25).Should().Be(0);
    }

    [Fact]
    public void AFrameGlowsOnBothSidesOfItsLine()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        PaintBox frame = new PaintBox(new Vector2(20, 20), new Vector2(60, 60), PaintColor.Clear);
        frame.Line = Red;
        frame.LineWidths = new PaintSides(5);
        builder.List.AddGlow(builder.AddPlainGroup(), frame, new PaintGlow { Reach = 10, Color = Red });

        uint[] pixels = builder.Draw(Side, Side);

        At(pixels, 50, 19).Should().BeGreaterThan(220);
        At(pixels, 50, 22).Should().Be(0, "the line itself lies there");
        At(pixels, 50, 25).Should().BeGreaterThan(220);
        At(pixels, 50, 30).Should().BeInRange(40, 70);
        At(pixels, 50, 50).Should().Be(0);
    }

    [Fact]
    public void AnOutlinesGlowIsMeasuredFromItsCurves()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        int group = builder.AddPlainGroup();

        // A ring of two circles of 20 and 10, in units of two pixels.
        int ring = builder.AddOutline("M 0 -10 A 10 10 0 0 1 0 10 A 10 10 0 0 1 0 -10 Z M 0 -5 A 5 5 0 0 0 0 5 A 5 5 0 0 0 0 -5 Z");
        int curves = builder.Outlines.FindCurves(ring);
        builder.List.AddOutlineGlow(group, curves, new Vector2(50, 50), new Vector2(2), new PaintGlow { Reach = 20, Color = Red }, false, false);

        uint[] pixels = builder.Draw(Side, Side);

        builder.Outlines.FindCurves(ring).Should().Be(curves);
        At(pixels, 50, 29).Should().BeGreaterThan(235);
        At(pixels, 70, 50).Should().BeGreaterThan(225);
        At(pixels, 50, 19).Should().BeInRange(50, 75);
        At(pixels, 50, 9).Should().Be(0);
        At(pixels, 50, 50).Should().BeInRange(60, 75, "the middle is 10 from the inner circle");
    }

    [Theory]
    [InlineData(0, 90, 0.25)]
    [InlineData(0, 270, 0.75)]
    [InlineData(-45, 45, 0.25)]
    [InlineData(0, 360, 1)]
    [InlineData(90, 90, 0)]
    public void ASweepKeepsItsPartOfACircle(float from, float to, float part)
    {
        PaintCut cut = PaintCut.CreateWhole();
        cut.SweepFrom = from;
        cut.SweepTo = to;

        uint[] pixels = DrawCircle(cut);

        Cover(pixels).Should().BeApproximately(MathF.PI * 1600 * part, 12);
        At(pixels, 53, 20).Should().Be(from <= 0 && to > 10 ? 255 : 0);
        At(pixels, 80, 47).Should().Be(from < 80 && to > 80 ? 255 : 0);
    }

    [Fact]
    public void SegmentsRoundACircleHaveGapsOfOneWidth()
    {
        PaintCut cut = PaintCut.CreateWhole();
        cut.Segments = 4;
        cut.Gap = 6;
        cut.Way = PaintSegmentType.Around;

        uint[] pixels = DrawCircle(cut);

        At(pixels, 50, 15).Should().Be(0);
        At(pixels, 52, 15).Should().Be(0);
        At(pixels, 53, 15).Should().Be(255);
        At(pixels, 53, 44).Should().Be(255);
        At(pixels, 15, 50).Should().Be(0);
        At(pixels, 25, 25).Should().Be(255);
    }

    [Fact]
    public void SegmentsOfASweepHaveGapsOnlyBetweenThem()
    {
        PaintCut cut = PaintCut.CreateWhole();
        cut.SweepTo = 180;
        cut.Segments = 2;
        cut.Gap = 6;
        cut.Way = PaintSegmentType.Around;

        uint[] pixels = DrawCircle(cut);

        At(pixels, 50, 15).Should().Be(255);
        At(pixels, 85, 50).Should().Be(0);
        At(pixels, 50, 85).Should().Be(255);
        At(pixels, 45, 15).Should().Be(0);
    }

    [Fact]
    public void SegmentsOfABarStandUprightOrLean()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        Vector2 size = new Vector2(80, 20);
        PaintCut cut = PaintCut.CreateWhole();
        cut.Segments = 4;
        cut.Gap = 4;
        AddCutBox(builder, new Vector2(10, 10), size, cut);
        cut.Lean = 45;
        AddCutBox(builder, new Vector2(10, 40), size, cut);

        uint[] pixels = builder.Draw(Side, Side);

        for (int x = 10; x < 90; x++)
        {
            bool isGap = x is >= 28 and < 32 or >= 48 and < 52 or >= 68 and < 72;
            At(pixels, x, 15).Should().Be(isGap ? 0 : 255, "x is {0}", x);
        }

        // Leaning, a gap stands further right at the top than at the bottom, and is as wide across.
        At(pixels, 39, 40).Should().Be(0);
        At(pixels, 30, 49).Should().Be(0);
        At(pixels, 21, 58).Should().Be(0);
        At(pixels, 21, 41).Should().Be(255);
    }

    [Theory]
    [InlineData(0, 0.25f, 12, 50)]
    [InlineData(180, 0.25f, 87, 50)]
    [InlineData(90, 0.5f, 50, 12)]
    public void AWipeShowsThePartItHasComeTo(float turn, float share, int x, int y)
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        PaintCut cut = PaintCut.CreateWhole();
        cut.Reveal = share;
        cut.RevealTurn = turn;
        AddCutBox(builder, new Vector2(10, 10), new Vector2(80, 80), cut);

        uint[] pixels = builder.Draw(Side, Side);

        Cover(pixels).Should().BeApproximately(6400 * share, 1);
        At(pixels, x, y).Should().Be(255);
        At(pixels, 99 - x, 99 - y).Should().Be(0);
    }

    [Fact]
    public void ACutLiesInsideTheClipAroundItAndMovesWithItsPlace()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        PaintList list = builder.List;
        PaintCut cut = PaintCut.CreateWhole();
        cut.Reveal = 0.5f;
        int clip = list.AddClip(Matrix3x2.Identity, Vector2.Zero, new Vector2(100, 20), default, PaintList.None, false);
        int inside = list.AddCut(Matrix3x2.Identity, new Vector2(10, 10), new Vector2(80, 80), cut, clip);
        int group = list.AddGroup(Matrix3x2.Identity, 1, inside, false);
        list.AddBox(group, new PaintBox(new Vector2(10, 10), new Vector2(80, 80), Red));
        Cover(builder.Draw(Side, Side)).Should().BeApproximately(40 * 10, 1);

        list.SetCut(inside, Matrix3x2.CreateTranslation(20, 0), new Vector2(10, 10), new Vector2(80, 80), cut);

        Cover(builder.Draw(Side, Side)).Should().BeApproximately(60 * 10, 1);
    }

    [Theory]
    [InlineData(PaintPatternType.Stripes, 10, 3, 0.3)]
    [InlineData(PaintPatternType.Grid, 10, 2, 0.36)]
    [InlineData(PaintPatternType.Dots, 10, 4, 0.5027)]
    [InlineData(PaintPatternType.Hexagons, 20, 2, 0.19)]
    [InlineData(PaintPatternType.Halftone, 10, 0, 0.46)]
    public void APatternCoversItsShareAndLeavesTheRestToWhatIsBehind(PaintPatternType type, float cell, float width, float share)
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        PaintPattern pattern = new PaintPattern { Type = type, Turn = 45, Cell = cell, Width = width, Color = Red, Behind = Blue };
        PaintBox box = new PaintBox(Vector2.Zero, new Vector2(Side), PaintColor.Clear);
        box.FillEntry = builder.List.AddPattern(pattern, box.Size);
        builder.List.AddBox(builder.AddPlainGroup(), box);

        uint[] pixels = builder.Draw(Side, Side);

        float red = pixels.Sum(pixel => (float)new PaintColor(pixel).Red) / 255;
        float blue = pixels.Sum(pixel => (float)new PaintColor(pixel).Blue) / 255;
        (red / 10000).Should().BeApproximately(share, 0.03f);
        (red + blue).Should().BeApproximately(10000, 40);
    }

    [Fact]
    public void AGridsLinesLieOnItsCellsAndAHalftoneGrows()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        int group = builder.AddPlainGroup();
        PaintBox box = new PaintBox(Vector2.Zero, new Vector2(Side, 50), PaintColor.Clear);
        box.FillEntry = builder.List.AddPattern(new PaintPattern { Type = PaintPatternType.Grid, Cell = 20, Width = 2, Color = Red }, box.Size);
        builder.List.AddBox(group, box);
        box.Position = new Vector2(0, 50);
        box.FillEntry = builder.List.AddPattern(new PaintPattern { Type = PaintPatternType.Halftone, Cell = 8, Color = Red }, box.Size);
        builder.List.AddBox(group, box);

        uint[] pixels = builder.Draw(Side, Side);

        At(pixels, 19, 30).Should().Be(255);
        At(pixels, 20, 30).Should().Be(255);
        At(pixels, 21, 30).Should().Be(0);
        At(pixels, 30, 39).Should().Be(255);
        At(pixels, 30, 30).Should().Be(0);
        float left = 0;
        float right = 0;
        for (int y = 50; y < 100; y++)
        {
            for (int x = 0; x < 20; x++)
            {
                left += At(pixels, x, y);
                right += At(pixels, 80 + x, y);
            }
        }

        (left / (1000 * 255)).Should().BeLessThan(0.06f);
        (right / (1000 * 255)).Should().BeGreaterThan(0.9f);
    }

    private static uint[] DrawCircle(in PaintCut cut)
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        AddCutBox(builder, new Vector2(10, 10), new Vector2(80, 80), cut, 40);
        return builder.Draw(Side, Side);
    }

    private static void AddCutBox(PaintSurfaceTestsBuilder builder, Vector2 position, Vector2 size, in PaintCut cut, float corners = 0)
    {
        int clip = builder.List.AddCut(Matrix3x2.Identity, position, size, cut, PaintList.None);
        int group = builder.List.AddGroup(Matrix3x2.Identity, 1, clip, false);
        PaintBox box = new PaintBox(position, size, Red);
        box.Corners = new PaintCorners(corners);
        builder.List.AddBox(group, box);
    }

    private static int At(uint[] pixels, int x, int y) => (int)(pixels[(y * Side) + x] >> 24);

    /// <summary>The pixels covered, those in part by their part.</summary>
    private static float Cover(uint[] pixels) => pixels.Sum(pixel => (float)(pixel >> 24)) / 255;
}
