using System.Numerics;
using Straylight.Engine.Graphics.Samplers;
using Straylight.Engine.Graphics.Textures;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Painting.Tests;

/// <summary>What a list holds is painted in order, every edge as solid as the part of the pixel it covers.</summary>
public sealed class PaintSurfaceTests
{
    private static readonly PaintColor Red = new PaintColor(255, 0, 0, 255);
    private static readonly PaintColor Blue = new PaintColor(0, 0, 255, 255);

    [Fact]
    public void ABoxFillsItsPixelsAndNoOthers()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        int group = builder.AddPlainGroup();
        builder.List.AddBox(group, new PaintBox(new Vector2(4, 2), new Vector2(8, 4), Red));

        uint[] pixels = builder.Draw(16, 16);

        Sum(pixels, 0).Should().Be(8 * 4 * 255);
        pixels[(2 * 16) + 4].Should().Be(Red.Packed);
        pixels[(5 * 16) + 11].Should().Be(Red.Packed);
        pixels[(1 * 16) + 4].Should().Be(0);
        pixels[(2 * 16) + 3].Should().Be(0);
    }

    [Fact]
    public void ABoxBetweenPixelsCoversEachByItsPart()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        int group = builder.AddPlainGroup();
        builder.List.AddBox(group, new PaintBox(new Vector2(4.25f, 4), new Vector2(0.5f, 4), Red));
        builder.List.AddBox(group, new PaintBox(new Vector2(8.5f, 4), new Vector2(2, 4), Red));

        uint[] pixels = builder.Draw(16, 16);

        Alpha(pixels[(5 * 16) + 4]).Should().BeInRange(127, 128);
        Alpha(pixels[(5 * 16) + 8]).Should().BeInRange(127, 128);
        Alpha(pixels[(5 * 16) + 9]).Should().Be(255);
        Alpha(pixels[(5 * 16) + 10]).Should().BeInRange(127, 128);
    }

    [Fact]
    public void InAGroupMadeWholeEdgesLieOnPixelsAndThinLinesStay()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        int group = builder.List.AddGroup(Matrix3x2.CreateScale(0.7f), 1, PaintList.None, true);
        PaintBox box = new PaintBox(new Vector2(3, 3), new Vector2(11, 11), PaintColor.Clear);
        box.Line = Red;
        box.LineWidths = new PaintSides(1);
        builder.List.AddBox(group, box);

        uint[] pixels = builder.Draw(16, 16);

        // From 2.1 to 9.8, so from 2 to 10, the line one whole pixel.
        for (int x = 0; x < 16; x++)
        {
            Alpha(pixels[(2 * 16) + x]).Should().Be(x >= 2 && x < 10 ? 255 : 0);
            Alpha(pixels[(5 * 16) + x]).Should().Be(x == 2 || x == 9 ? 255 : 0);
        }
    }

    [Fact]
    public void ALaterShapeLiesOverAnEarlierOne()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        int group = builder.AddPlainGroup();
        builder.List.AddBox(group, new PaintBox(Vector2.Zero, new Vector2(16), Red));
        builder.List.AddBox(group, new PaintBox(Vector2.Zero, new Vector2(16), new PaintColor(0, 0, 255, 128)));

        uint pixel = builder.Draw(16, 16)[100];

        ((int)new PaintColor(pixel).Red).Should().BeInRange(126, 128);
        ((int)new PaintColor(pixel).Blue).Should().BeInRange(127, 129);
        Alpha(pixel).Should().Be(255);
    }

    [Fact]
    public void ALineLiesInsideTheEdgeOverTheFillEachSideItsOwnWidth()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        int group = builder.AddPlainGroup();
        PaintBox box = new PaintBox(new Vector2(2, 2), new Vector2(12, 12), Red);
        box.Line = Blue;
        box.LineWidths = new PaintSides(3, 1, 0, 2);
        builder.List.AddBox(group, box);

        uint[] pixels = builder.Draw(16, 16);

        pixels[(8 * 16) + 4].Should().Be(Blue.Packed);
        pixels[(8 * 16) + 5].Should().Be(Red.Packed);
        pixels[(8 * 16) + 13].Should().Be(Red.Packed);
        pixels[(2 * 16) + 8].Should().Be(Blue.Packed);
        pixels[(3 * 16) + 8].Should().Be(Red.Packed);
        pixels[(12 * 16) + 8].Should().Be(Blue.Packed);
        pixels[(11 * 16) + 8].Should().Be(Red.Packed);
    }

    [Fact]
    public void CornersAreRoundedOrCut()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        int group = builder.AddPlainGroup();
        PaintBox round = new PaintBox(new Vector2(4, 4), new Vector2(40, 40), Red);
        round.Corners = new PaintCorners(20);
        PaintBox cut = new PaintBox(new Vector2(54, 4), new Vector2(40, 40), Red);
        cut.Corners = new PaintCorners(-10, 0, -10, 0);
        builder.List.AddBox(group, round);
        builder.List.AddBox(group, cut);

        uint[] pixels = builder.Draw(100, 48);

        Sum(pixels, 0, 0, 50, 100).Should().BeCloseTo((long)(MathF.PI * 400 * 255), 2000);
        Sum(pixels, 0, 50, 50, 100).Should().BeCloseTo((1600 - 100) * 255, 1000);
        Alpha(pixels[(5 * 100) + 55]).Should().Be(0);
        Alpha(pixels[(5 * 100) + 92]).Should().Be(255);
        Alpha(pixels[(42 * 100) + 92]).Should().Be(0);
    }

    [Fact]
    public void ARoundLineIsARing()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        int group = builder.AddPlainGroup();
        PaintBox ring = new PaintBox(new Vector2(4, 4), new Vector2(40, 40), PaintColor.Clear);
        ring.Corners = new PaintCorners(20);
        ring.Line = Red;
        ring.LineWidths = new PaintSides(4);
        builder.List.AddBox(group, ring);

        uint[] pixels = builder.Draw(48, 48);

        Sum(pixels, 0).Should().BeCloseTo((long)(MathF.PI * (400 - 256) * 255), 3000);
        pixels[(24 * 48) + 24].Should().Be(0);
    }

    [Theory]
    [InlineData(1f, 0f)]
    [InlineData(1.7f, 0f)]
    [InlineData(1f, 30f)]
    public void AnOutlineCoversItsArea(float scale, float degrees)
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        int circle = builder.AddOutline("M20 10A10 10 0 1 1 0 10A10 10 0 1 1 20 10ZM15 10A5 5 0 1 0 5 10A5 5 0 1 0 15 10Z");
        Matrix3x2 place = Matrix3x2.CreateRotation(degrees * MathF.PI / 180) * Matrix3x2.CreateScale(scale) * Matrix3x2.CreateTranslation(24, 12);
        int group = builder.List.AddGroup(place, 1, PaintList.None, false);
        builder.List.AddOutline(group, circle, Vector2.Zero, Vector2.One, Red, false, false);

        uint[] pixels = builder.Draw(64, 64);

        Sum(pixels, 0).Should().BeCloseTo((long)(MathF.PI * 75 * scale * scale * 255), 800);
    }

    [Theory]
    [InlineData("M0 0H10V10H0ZM2 2H8V8H2Z", 100 * 255)]
    [InlineData("F0M0 0H10V10H0ZM2 2H8V8H2Z", 64 * 255)]
    public void AnOutlineFillsByItsRule(string path, int sum)
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        int outline = builder.AddOutline(path);
        int group = builder.AddPlainGroup();
        builder.List.AddOutline(group, outline, new Vector2(3, 3), Vector2.One, Red, false, false);

        Sum(builder.Draw(16, 16), 0).Should().BeCloseTo(sum, 20);
    }

    [Fact]
    public void AnOutlineMadeWholeStandsOnAPixel()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        int square = builder.AddOutline("M0 0H4V-4H0Z");
        int group = builder.AddPlainGroup();
        builder.List.AddOutline(group, square, new Vector2(3.4f, 8.4f), Vector2.One, Red, false, true);

        uint[] pixels = builder.Draw(16, 16);

        Alpha(pixels[(7 * 16) + 5]).Should().Be(255);
        Alpha(pixels[(8 * 16) + 5]).Should().Be(0);
        Alpha(pixels[(6 * 16) + 3]).Should().BeInRange(152, 154, "across it keeps its own place");
    }

    [Fact]
    public void AGroupMovesFadesAndIsCutOff()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        int clip = builder.List.AddClip(Matrix3x2.Identity, new Vector2(4, 4), new Vector2(8, 8), default, PaintList.None, false);
        int inner = builder.List.AddClip(Matrix3x2.CreateTranslation(4, 0), new Vector2(4, 0), new Vector2(20, 20), default, clip, false);
        int group = builder.List.AddGroup(Matrix3x2.Identity, 1, inner, false);
        builder.List.AddBox(group, new PaintBox(Vector2.Zero, new Vector2(4), Red));
        builder.Draw(16, 16);

        builder.List.SetGroup(group, Matrix3x2.CreateScale(4), 0.5f, inner, false);
        uint[] pixels = builder.Draw(16, 16);

        // Cut to 4 to 12 by the outer clip, and from 8 by the inner one.
        Sum(pixels, 3).Should().BeInRange(4 * 8 * 127, 4 * 8 * 128);
        Alpha(pixels[(6 * 16) + 9]).Should().BeInRange(127, 128);
        Alpha(pixels[(6 * 16) + 7]).Should().Be(0);
    }

    [Fact]
    public void AWholeClipEndsWhereAWholeBoxDoes()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        Matrix3x2 place = Matrix3x2.CreateScale(0.7f);
        int clip = builder.List.AddClip(place, new Vector2(3, 3), new Vector2(11, 11), default, PaintList.None, true);
        int group = builder.List.AddGroup(Matrix3x2.Identity, 1, clip, false);
        builder.List.AddBox(group, new PaintBox(Vector2.Zero, new Vector2(16), Red));

        uint[] pixels = builder.Draw(16, 16);

        for (int i = 0; i < 16; i++)
        {
            Alpha(pixels[(5 * 16) + i]).Should().Be(i >= 2 && i < 10 ? 255 : 0);
            Alpha(pixels[(i * 16) + 5]).Should().Be(i >= 2 && i < 10 ? 255 : 0);
        }
    }

    [Fact]
    public void ARoundClipTurnsWithItsPlace()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        Matrix3x2 place = Matrix3x2.CreateRotation(1) * Matrix3x2.CreateTranslation(24, 24);
        int clip = builder.List.AddClip(place, new Vector2(-10), new Vector2(20), new PaintCorners(10), PaintList.None, false);
        int group = builder.List.AddGroup(Matrix3x2.Identity, 1, clip, false);
        builder.List.AddBox(group, new PaintBox(Vector2.Zero, new Vector2(48), Red));

        Sum(builder.Draw(48, 48), 0).Should().BeCloseTo((long)(MathF.PI * 100 * 255), 1200);
    }

    [Fact]
    public void AWholeGroupTurnedHalfRoundTurnsWhatFillsItsBoxes()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        PaintGradient gradient = default;
        gradient.End = new Vector2(1, 0);
        gradient.Color1 = Red;
        gradient.Color2 = Red;
        gradient.Color3 = Red;
        gradient.Stops = new Vector4(0, 1, 1, 1);
        Matrix3x2 turned = Matrix3x2.CreateRotation(MathF.PI) * Matrix3x2.CreateTranslation(64, 4);
        int group = builder.List.AddGroup(turned, 1, PaintList.None, true);
        PaintBox box = new PaintBox(Vector2.Zero, new Vector2(64, 4), PaintColor.Clear);
        box.FillEntry = builder.List.AddGradient(gradient);
        builder.List.AddBox(group, box);

        uint[] pixels = builder.Draw(64, 4);

        Alpha(pixels[64 + 2]).Should().BeGreaterThan(200);
        Alpha(pixels[64 + 61]).Should().BeLessThan(50);
    }

    [Fact]
    public void AGradientRunsBetweenItsColours()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        PaintGradient gradient = default;
        gradient.Start = new Vector2(0, 0);
        gradient.End = new Vector2(1, 0);
        gradient.Color0 = PaintColor.Black;
        gradient.Color1 = Red;
        gradient.Color2 = Red;
        gradient.Color3 = Red;
        gradient.Stops = new Vector4(0, 1, 1, 1);
        int group = builder.AddPlainGroup();
        PaintBox box = new PaintBox(Vector2.Zero, new Vector2(64, 4), PaintColor.Clear);
        box.FillEntry = builder.List.AddGradient(gradient);
        builder.List.AddBox(group, box);

        uint[] pixels = builder.Draw(64, 4);

        ((int)new PaintColor(pixels[0]).Red).Should().BeInRange(1, 3);
        ((int)new PaintColor(pixels[32]).Red).Should().BeInRange(128, 131);
        ((int)new PaintColor(pixels[63]).Red).Should().BeInRange(252, 254);
    }

    [Theory]
    [InlineData(PixelFormat.Rgba8UNorm)]
    [InlineData(PixelFormat.Rgba8UNormSrgb)]
    public void APictureShowsItsOwnColoursTimesItsTint(PixelFormat format)
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        TextureDescription description = new TextureDescription(2, 1, format, TextureUsage.ShaderRead);
        using GpuTexture texture = builder.Device.CreateTexture(description, new byte[] { 100, 40, 200, 255, 10, 250, 60, 255 });
        using GpuSampler sampler = builder.Device.CreateSampler(new SamplerDescription(SamplerFilter.Point, SamplerAddressMode.Clamp));
        PaintPicture picture = new PaintPicture(texture, sampler);
        picture.Tint = new PaintColor(255, 128, 255, 255);
        int group = builder.AddPlainGroup();
        PaintBox box = new PaintBox(Vector2.Zero, new Vector2(8, 4), PaintColor.Clear);
        box.FillEntry = builder.List.AddPicture(picture);
        builder.List.AddBox(group, box);

        uint[] pixels = builder.Draw(8, 4);

        PaintColor left = new PaintColor(pixels[1]);
        PaintColor right = new PaintColor(pixels[6]);
        ((int)left.Red).Should().BeInRange(99, 101);
        ((int)left.Green).Should().BeInRange(19, 21);
        ((int)left.Blue).Should().BeInRange(199, 201);
        ((int)right.Green).Should().BeInRange(124, 127);
    }

    [Fact]
    public void ASurfaceIsDrawnAgainOnlyWhenItsListOrSizeChanged()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        int group = builder.AddPlainGroup();
        builder.List.AddBox(group, new PaintBox(Vector2.Zero, new Vector2(4), Red));

        builder.Draw(16, 16);
        bool first = builder.Surface.Redrew;
        uint[] still = builder.Draw(16, 16);
        bool second = builder.Surface.Redrew;
        builder.List.SetGroup(group, Matrix3x2.CreateTranslation(1, 0), 1, PaintList.None, false);
        builder.Draw(16, 16);
        bool third = builder.Surface.Redrew;
        builder.Draw(17, 16);

        first.Should().BeTrue();
        second.Should().BeFalse();
        still[0].Should().Be(Red.Packed, "it keeps its last drawing");
        third.Should().BeTrue();
        builder.Surface.Redrew.Should().BeTrue();
    }

    [Fact]
    public void ALiveAreaAloneIsDrawnAgainWhileNothingElseChanged()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        TextureDescription description = new TextureDescription(1, 1, PixelFormat.Rgba8UNorm, TextureUsage.ShaderRead | TextureUsage.CopyDestination);
        using GpuTexture texture = builder.Device.CreateTexture(description, new byte[] { 200, 0, 0, 255 });
        using GpuSampler sampler = builder.Device.CreateSampler(new SamplerDescription(SamplerFilter.Point, SamplerAddressMode.Clamp));
        int group = builder.AddPlainGroup();
        PaintBox box = new PaintBox(Vector2.Zero, new Vector2(8), PaintColor.Clear);
        box.FillEntry = builder.List.AddPicture(new PaintPicture(texture, sampler));
        builder.List.AddBox(group, box);
        builder.List.AddBox(group, new PaintBox(Vector2.Zero, new Vector2(8), new PaintColor(0, 0, 255, 128)));
        uint[] before = builder.Draw(8, 8);
        builder.Fill(texture, new byte[] { 0, 200, 0, 255 });

        uint[] still = builder.Draw(8, 8);
        uint[] live = builder.Draw(8, 8, new PaintArea(-4, 2, 8, 3));

        still.Should().Equal(before);
        builder.Surface.Redrew.Should().BeFalse();
        live[0].Should().Be(before[0]);
        live[(3 * 8) + 4].Should().Be(before[0]);
        PaintColor changed = new PaintColor(live[(3 * 8) + 3]);
        ((int)changed.Red).Should().Be(0);
        ((int)changed.Green).Should().BeInRange(98, 101, "what lies over it is laid over it again, once");
        ((int)changed.Blue).Should().BeInRange(127, 129);
    }

    [Fact]
    public void OutlinesAddedLaterReachTheGpuHoweverManyThereAre()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();
        int group = builder.AddPlainGroup();
        int first = builder.AddOutline("M0 0H4V4H0Z");
        builder.List.AddOutline(group, first, Vector2.Zero, Vector2.One, Red, false, false);
        builder.Draw(16, 16);
        int last = first;
        while (builder.Outlines.Words.Length * 4 < 300_000)
        {
            last = builder.AddOutline("M0 0H4V4H0Z");
        }

        builder.List.AddOutline(group, last, new Vector2(8, 0), Vector2.One, Red, false, false);

        Sum(builder.Draw(16, 16), 0).Should().Be(2 * 16 * 255);
    }

    [Fact]
    public void AListOfNothingLeavesTheSurfaceClear()
    {
        using PaintSurfaceTestsBuilder builder = new PaintSurfaceTestsBuilder();

        Sum(builder.Draw(8, 8), 3).Should().Be(0);
    }

    private static int Alpha(uint pixel)
    {
        return (int)(pixel >> 24);
    }

    private static long Sum(uint[] pixels, int channel)
    {
        return Sum(pixels, channel, 0, pixels.Length, pixels.Length);
    }

    /// <summary>A channel's sum over the pixels, or over the columns from one by a count of lines a width long.</summary>
    private static long Sum(uint[] pixels, int channel, int from, int count, int width)
    {
        long sum = 0;
        for (int i = 0; i < pixels.Length; i++)
        {
            int column = i % width;
            if (column >= from && column < from + count)
            {
                sum += (pixels[i] >> (channel * 8)) & 255;
            }
        }

        return sum;
    }
}
