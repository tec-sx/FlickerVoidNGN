using System.Numerics;

using FlickerVoid.Engine.Ui.Drawing;
using FlickerVoid.Engine.Ui.Tests.Text;
using FlickerVoid.Engine.Ui.Text;

using SkiaSharp;

namespace FlickerVoid.Engine.Ui.Tests.Drawing;

public sealed class UiCanvasTests : IDisposable
{
    private static readonly UiColor Panel = new(8, 10, 16, 196);
    private static readonly UiColor Faint = new(255, 255, 255, 89);
    private static readonly UiColor Accent = UiColor.Parse("#E8A700");

    private readonly UiCanvasTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void DrawsAFilledBoxAsSkiaPaintsIt()
    {
        _builder.List.Add(UiQuad.Box(new UiRect(20, 10, 100, 60), Accent));

        uint[] actual = _builder.Render();
        uint[] expected = UiCanvasTestsBuilder.Paint(canvas =>
        {
            using SKPaint fill = UiCanvasTestsBuilder.Fill(Accent);
            canvas.DrawRect(20, 10, 100, 60, fill);
        });

        UiCanvasTestsBuilder.Compare(actual, expected).Should().Be(new FrameDifference(0, 0, 1));
    }

    [Fact]
    public void DrawsABoxWithCutCornersAndAnOutlineAsAPenDrawsItsPath()
    {
        // The game's HUD frame: a see-through fill inside a 1 pixel outline, the top left and bottom right corners cut 10 pixels.
        UiRect rect = new(20, 20, 200, 100);
        _builder.List.Add(UiQuad.Box(rect, Panel, corners: UiCorners.Cut(10, 0, 10, 0), stroke: Faint, strokeWidth: 1));

        uint[] actual = _builder.Render();
        uint[] expected = UiCanvasTestsBuilder.Paint(canvas =>
        {
            using SKPath path = new();
            path.MoveTo(20.5f + 10, 20.5f);
            path.LineTo(219.5f, 20.5f);
            path.LineTo(219.5f, 119.5f - 10);
            path.LineTo(219.5f - 10, 119.5f);
            path.LineTo(20.5f, 119.5f);
            path.LineTo(20.5f, 20.5f + 10);
            path.Close();
            using SKPaint fill = UiCanvasTestsBuilder.Fill(Panel);
            using SKPaint stroke = UiCanvasTestsBuilder.Stroke(Faint, 1);
            canvas.DrawPath(path, fill);
            canvas.DrawPath(path, stroke);
        });

        UiCanvasTestsBuilder.Save(TestContext.Current.TestCase!.TestMethodName!, actual, expected);
        FrameDifference difference = UiCanvasTestsBuilder.Compare(actual, expected);
        difference.Differing.Should().BeLessThan(20, "only the cut corners' smoothed edges may differ a little");
        difference.Largest.Should().BeLessThan(40);
    }

    [Fact]
    public void DrawsRoundCornersEllipsesAndOutlinesAsSkiaPaintsThem()
    {
        _builder.List.Add(UiQuad.Box(new UiRect(10, 10, 90, 60), UiColor.Black, corners: UiCorners.Round(8), stroke: UiColor.White, strokeWidth: 2));
        _builder.List.Add(UiQuad.Ellipse(new UiRect(120, 10, 120, 80), Accent, stroke: UiColor.White, strokeWidth: 1));
        _builder.List.Add(UiQuad.Ellipse(new UiRect(30, 90, 60, 60), Faint));

        uint[] actual = _builder.Render();
        uint[] expected = UiCanvasTestsBuilder.Paint(canvas =>
        {
            using SKPaint black = UiCanvasTestsBuilder.Fill(UiColor.Black);
            using SKPaint white = UiCanvasTestsBuilder.Stroke(UiColor.White, 2);
            canvas.DrawRoundRect(new SKRect(11, 11, 99, 69), 7, 7, black);
            canvas.DrawRoundRect(new SKRect(11, 11, 99, 69), 7, 7, white);
            using SKPaint accent = UiCanvasTestsBuilder.Fill(Accent);
            using SKPaint outline = UiCanvasTestsBuilder.Stroke(UiColor.White, 1);
            canvas.DrawOval(new SKRect(120.5f, 10.5f, 239.5f, 89.5f), accent);
            canvas.DrawOval(new SKRect(120.5f, 10.5f, 239.5f, 89.5f), outline);
            using SKPaint faint = UiCanvasTestsBuilder.Fill(Faint);
            canvas.DrawOval(new SKRect(30, 90, 90, 150), faint);
        });

        UiCanvasTestsBuilder.Save(TestContext.Current.TestCase!.TestMethodName!, actual, expected);
        FrameDifference difference = UiCanvasTestsBuilder.Compare(actual, expected);
        difference.Largest.Should().BeLessThan(100, "the kit covers an outline's edge pixels exactly where Skia's oval edges cover diagonals a little less");
        difference.Weight.Should().BeApproximately(1, 0.002, "the outlines weigh the same");
    }

    [Fact]
    public void DrawsPolygonsAndLinesAsSkiaPaintsThem()
    {
        // The minimap's tracked marker (a diamond) and its arrow, and a hub Close cross of two lines with square caps.
        Vector2 centre = new(60, 60);
        Vector2[] diamond = [centre + new Vector2(0, -24), centre + new Vector2(24, 0), centre + new Vector2(0, 24), centre + new Vector2(-24, 0)];
        Vector2 tip = new(150, 60);
        Vector2[] arrow = [tip + new Vector2(0, -28), tip + new Vector2(20, 24), tip + new Vector2(0, 12), tip + new Vector2(-20, 24)];
        _builder.List.Add(UiQuad.Polygon(diamond, Accent));
        _builder.List.Add(UiQuad.Polygon(arrow, UiColor.White));
        _builder.List.Add(UiQuad.Line(new Vector2(200, 40), new Vector2(232, 72), 2, UiColor.White));
        _builder.List.Add(UiQuad.Line(new Vector2(232, 40), new Vector2(200, 72), 2, UiColor.White));
        _builder.List.Add(UiQuad.Line(new Vector2(20, 120), new Vector2(120, 120), 2, Accent));

        uint[] actual = _builder.Render();
        uint[] expected = UiCanvasTestsBuilder.Paint(canvas =>
        {
            using SKPaint accent = UiCanvasTestsBuilder.Fill(Accent);
            using SKPaint white = UiCanvasTestsBuilder.Fill(UiColor.White);
            using SKPath diamondPath = PathOf(diamond);
            using SKPath arrowPath = PathOf(arrow);
            canvas.DrawPath(diamondPath, accent);
            canvas.DrawPath(arrowPath, white);
            using SKPaint pen = UiCanvasTestsBuilder.Stroke(UiColor.White, 2);
            pen.StrokeCap = SKStrokeCap.Square;
            canvas.DrawLine(200, 40, 232, 72, pen);
            canvas.DrawLine(232, 40, 200, 72, pen);
            using SKPaint line = UiCanvasTestsBuilder.Stroke(Accent, 2);
            line.StrokeCap = SKStrokeCap.Square;
            canvas.DrawLine(20, 120, 120, 120, line);
        });

        UiCanvasTestsBuilder.Save(TestContext.Current.TestCase!.TestMethodName!, actual, expected);
        FrameDifference difference = UiCanvasTestsBuilder.Compare(actual, expected);
        difference.Differing.Should().BeLessThan(10, "only smoothed edges may differ");
        difference.Largest.Should().BeLessThan(64);
    }

    [Fact]
    public void DrawsImagesStretchedTiledAndAsMasks()
    {
        // An 8 by 8 image in quarters: red, green, blue and see-through white. Stretched over 64 pixels a texel covers 8; tiled every
        // 8 pixels a texel covers 1, and the tiles start half a tile in.
        uint red = UiCanvasTestsBuilder.Pack(255, 0, 0);
        uint green = UiCanvasTestsBuilder.Pack(0, 255, 0);
        uint blue = UiCanvasTestsBuilder.Pack(0, 0, 255);
        uint clear = UiCanvasTestsBuilder.Pack(255, 255, 255, 0);
        uint[] texels = Quarters(red, green, blue, clear);
        uint image = _builder.Texture(8, 8, texels).BindlessIndex;
        _builder.List.Add(UiQuad.Image(new UiRect(0, 0, 64, 64), image, UiQuad.WholeTexture, UiColor.White));
        _builder.List.Add(UiQuad.Image(new UiRect(80, 0, 64, 64), image, new Vector4(0.5f, 0, 8.5f, 8), UiColor.White, tiled: true));
        _builder.List.Add(UiQuad.Mask(new UiRect(160, 0, 64, 64), image, UiQuad.WholeTexture, Accent));

        uint[] pixels = _builder.Render();

        UiCanvasTestsBuilder.At(pixels, 8, 8).Should().Be(red, "the image's top left quarter covers its top left");
        UiCanvasTestsBuilder.At(pixels, 56, 8).Should().Be(green);
        UiCanvasTestsBuilder.At(pixels, 8, 56).Should().Be(blue);
        UiCanvasTestsBuilder.At(pixels, 56, 56).Should().Be(UiCanvasTestsBuilder.BackgroundPixel, "a see-through texel shows the scene");
        UiCanvasTestsBuilder.At(pixels, 80, 1).Should().Be(green, "the tiles start half a tile in");
        UiCanvasTestsBuilder.At(pixels, 84, 1).Should().Be(red, "tiles repeat every 8 pixels");
        UiCanvasTestsBuilder.At(pixels, 166, 8).Should().Be(UiCanvasTestsBuilder.Pack(Accent.R, Accent.G, Accent.B), "a mask shows its colour where the image is opaque");
        UiCanvasTestsBuilder.At(pixels, 216, 56).Should().Be(UiCanvasTestsBuilder.BackgroundPixel, "and nothing where it is see-through");
    }

    [Fact]
    public void MovesTurnsFadesAndClipsQuadsByTheirPlacement()
    {
        int moved = _builder.List.AddPlacement(UiPlacement.At(new Vector2(100, 50)));
        Matrix3x2 turn = Matrix3x2.CreateRotation(MathF.PI / 2) * Matrix3x2.CreateTranslation(60, 0);
        int turned = _builder.List.AddPlacement(new UiPlacement(turn));
        int faded = _builder.List.AddPlacement(new UiPlacement(Matrix3x2.CreateTranslation(0, 120), Opacity: 0.5f));
        int clipped = _builder.List.AddPlacement(new UiPlacement(Matrix3x2.Identity, Clip: UiClip.Rectangle, ClipRect: new UiRect(200, 0, 10, 10)));
        _builder.List.Add(UiQuad.Box(new UiRect(0, 0, 20, 10), UiColor.White, moved));
        _builder.List.Add(UiQuad.Box(new UiRect(0, 0, 20, 10), UiColor.White, turned));
        _builder.List.Add(UiQuad.Box(new UiRect(0, 0, 20, 10), UiColor.White, faded));
        _builder.List.Add(UiQuad.Box(new UiRect(190, 0, 40, 40), UiColor.White, clipped));

        uint[] pixels = _builder.Render();

        UiCanvasTestsBuilder.At(pixels, 110, 55).Should().Be(UiCanvasTestsBuilder.Pack(255, 255, 255));
        UiCanvasTestsBuilder.At(pixels, 5, 5).Should().Be(UiCanvasTestsBuilder.BackgroundPixel, "the moved box left the origin");
        UiCanvasTestsBuilder.At(pixels, 55, 15).Should().Be(UiCanvasTestsBuilder.Pack(255, 255, 255), "turned a quarter, the box stands 10 wide and 20 tall left of x 60");
        UiCanvasTestsBuilder.At(pixels, 45, 5).Should().Be(UiCanvasTestsBuilder.BackgroundPixel);
        uint half = UiCanvasTestsBuilder.At(pixels, 10, 125);
        ((int)(half & 255)).Should().BeInRange(140, 145, "half of white over the background's 30");
        UiCanvasTestsBuilder.At(pixels, 205, 5).Should().Be(UiCanvasTestsBuilder.Pack(255, 255, 255));
        UiCanvasTestsBuilder.At(pixels, 215, 5).Should().Be(UiCanvasTestsBuilder.BackgroundPixel, "the clip cuts the box at x 210");
        UiCanvasTestsBuilder.At(pixels, 205, 15).Should().Be(UiCanvasTestsBuilder.BackgroundPixel);
    }

    [Fact]
    public void CutsQuadsToARoundClip()
    {
        int round = _builder.List.AddPlacement(new UiPlacement(Matrix3x2.Identity, Clip: UiClip.Ellipse, ClipRect: new UiRect(20, 20, 100, 100)));
        _builder.List.Add(UiQuad.Box(new UiRect(0, 0, 140, 140), UiColor.White, round));

        uint[] pixels = _builder.Render();

        UiCanvasTestsBuilder.At(pixels, 70, 70).Should().Be(UiCanvasTestsBuilder.Pack(255, 255, 255));
        UiCanvasTestsBuilder.At(pixels, 70, 22).Should().Be(UiCanvasTestsBuilder.Pack(255, 255, 255));
        UiCanvasTestsBuilder.At(pixels, 25, 25).Should().Be(UiCanvasTestsBuilder.BackgroundPixel, "the corner of the clip's square is outside its circle");
    }

    [Fact]
    public void WritesOnlyThePlacementsWhenOnlyAPlacementChanges()
    {
        int needle = _builder.List.AddPlacement(UiPlacement.Identity);
        _builder.List.Add(UiQuad.Box(new UiRect(0, 0, 8, 40), UiColor.White, needle));
        for (int frame = 0; frame < UiCanvas.FramesInFlight; frame++)
        {
            _builder.List.SetPlacement(needle, UiPlacement.At(new Vector2(frame, 0)));
            _builder.Render();
        }

        _builder.List.SetPlacement(needle, UiPlacement.At(new Vector2(100, 0)));
        uint[] pixels = _builder.Render();

        _builder.Canvas.LastFrame.Should().Be(new UiCanvasCounts(0, 2, true), "every slot holds the quads by now");
        UiCanvasTestsBuilder.At(pixels, 104, 20).Should().Be(UiCanvasTestsBuilder.Pack(255, 255, 255));
        UiCanvasTestsBuilder.At(pixels, 4, 20).Should().Be(UiCanvasTestsBuilder.BackgroundPixel);
    }

    [Fact]
    public void DrawsItsTextureAgainOnlyWhenTheListChangesAndShowsItEveryFrame()
    {
        _builder.List.Add(UiQuad.Box(new UiRect(0, 0, 20, 20), UiColor.White));
        _builder.Render();
        bool first = _builder.Canvas.LastFrame.Redrawn;

        uint[] unchanged = _builder.Render();
        bool second = _builder.Canvas.LastFrame.Redrawn;
        _builder.List.Add(UiQuad.Box(new UiRect(40, 0, 20, 20), UiColor.White));
        uint[] added = _builder.Render();
        bool third = _builder.Canvas.LastFrame.Redrawn;

        first.Should().BeTrue();
        second.Should().BeFalse();
        third.Should().BeTrue();
        UiCanvasTestsBuilder.At(unchanged, 10, 10).Should().Be(UiCanvasTestsBuilder.Pack(255, 255, 255), "the kept texture is shown");
        UiCanvasTestsBuilder.At(added, 50, 10).Should().Be(UiCanvasTestsBuilder.Pack(255, 255, 255));
    }

    [Theory]
    [InlineData("Rajdhani", 17f, 0f)]
    [InlineData("Rajdhani", 13f, 2f)]
    [InlineData("GlitchGoblin", 24f, 1f)]
    public void DrawsTextAsSkiaPaintsItsGlyphs(string font, float size, float letterSpacing)
    {
        FontFace face = _builder.Font(font == "Rajdhani" ? TestFonts.Rajdhani : TestFonts.GlitchGoblin);
        using TextLayout layout = new(face, size) { Text = "The cellar key: 3 objectives", LetterSpacing = letterSpacing };
        Vector2 origin = new(10.3f, 20);
        layout.Draw(_builder.List, _builder.Canvas.Glyphs, origin, UiColor.White);

        uint[] actual = _builder.Render();
        uint[] expected = UiCanvasTestsBuilder.Paint(canvas => PaintText(canvas, layout, origin));

        UiCanvasTestsBuilder.Save(TestContext.Current.TestCase!.TestMethodName!, actual, expected);
        FrameDifference difference = UiCanvasTestsBuilder.Compare(actual, expected);
        difference.Differing.Should().BeLessThan(10, "glyphs are Skia's own drawings, placed where Skia places them");
    }

    [Fact]
    public void DrawsEachGlyphIntoTheAtlasOnce()
    {
        FontFace face = _builder.Font(TestFonts.Rajdhani);
        using TextLayout layout = new(face, 17) { Text = "aaaa" };
        layout.Draw(_builder.List, _builder.Canvas.Glyphs, Vector2.Zero, UiColor.White);
        int afterFirst = _builder.Canvas.Glyphs.GlyphsDrawn;

        layout.Draw(_builder.List, _builder.Canvas.Glyphs, Vector2.Zero, UiColor.White);

        afterFirst.Should().BeInRange(1, 4, "one glyph at up to four quarter-pixel offsets");
        _builder.Canvas.Glyphs.GlyphsDrawn.Should().Be(afterFirst);
    }

    [Fact]
    public void DrawsNothingForAnEmptyList()
    {
        uint[] pixels = _builder.Render();

        pixels.Should().OnlyContain(pixel => pixel == UiCanvasTestsBuilder.BackgroundPixel);
    }

    /// <summary>Skia's drawing of the layout's glyphs at the positions the canvas puts them: quarter pixels on whole-pixel baselines.</summary>
    private static void PaintText(SKCanvas canvas, TextLayout layout, Vector2 origin)
    {
        using SKFont font = layout.Face.CreateSkiaFont(layout.Size);
        using SKPaint paint = UiCanvasTestsBuilder.Fill(UiColor.White);
        foreach ((int line, ushort glyph, float x) in layout.GetGlyphs())
        {
            float pen = MathF.Round((origin.X + x) * 4) / 4;
            float baseline = MathF.Round(origin.Y + (line * layout.LineHeight) + layout.Baseline);
            using SKTextBlobBuilder builder = new();
            SKPositionedRunBuffer run = builder.AllocatePositionedRun(font, 1);
            ReadOnlySpan<ushort> glyphs = [glyph];
            ReadOnlySpan<SKPoint> positions = [new SKPoint(pen, baseline)];
            run.SetGlyphs(glyphs);
            run.SetPositions(positions);
            using SKTextBlob? blob = builder.Build();
            if (blob is not null)
            {
                canvas.DrawText(blob, 0, 0, paint);
            }
        }
    }

    private static uint[] Quarters(uint topLeft, uint topRight, uint bottomLeft, uint bottomRight)
    {
        uint[] texels = new uint[64];
        for (int y = 0; y < 8; y++)
        {
            for (int x = 0; x < 8; x++)
            {
                uint top = x < 4 ? topLeft : topRight;
                uint bottom = x < 4 ? bottomLeft : bottomRight;
                texels[(y * 8) + x] = y < 4 ? top : bottom;
            }
        }

        return texels;
    }

    private static SKPath PathOf(Vector2[] points)
    {
        SKPath path = new();
        path.MoveTo(points[0].X, points[0].Y);
        for (int index = 1; index < points.Length; index++)
        {
            path.LineTo(points[index].X, points[index].Y);
        }

        path.Close();
        return path;
    }
}
