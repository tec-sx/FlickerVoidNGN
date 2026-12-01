using System.Numerics;

using FlickerVoid.Engine.Ui.Text;

using SkiaSharp;

namespace FlickerVoid.Engine.Ui.Tests.Text;

public sealed class TextLayoutTests : IDisposable
{
    private readonly TextLayoutTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void ShapesTheAdvancesSkiaMeasures()
    {
        TextLayout layout = _builder.Layout("Leave the cellar");

        Vector2 size = layout.Measure();

        using SKFont font = _builder.Face.CreateSkiaFont(17);
        float measured = font.MeasureText("Leave the cellar");
        size.X.Should().BeApproximately(measured, 0.05f);
    }

    [Fact]
    public void ShapesTheSameAfterTheGarbageCollectorMovesAndReusesMemory()
    {
        float before = _builder.Layout("Leave the cellar").Measure().X;

        for (int round = 0; round < 3; round++)
        {
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
            for (int index = 0; index < 64; index++)
            {
                byte[] garbage = GC.AllocateUninitializedArray<byte>(16 * 1024);
                garbage.AsSpan().Fill(0xFF);
            }
        }

        float after = _builder.Layout("Leave the cellar").Measure().X;
        after.Should().Be(before);
    }

    [Fact]
    public void AddsTheLetterSpacingAfterEveryGlyph()
    {
        TextLayout plain = _builder.Layout("OBJECTIVES");
        TextLayout spaced = _builder.Layout("OBJECTIVES");
        spaced.LetterSpacing = 2;

        float plainWidth = plain.Measure().X;
        float spacedWidth = spaced.Measure().X;

        spacedWidth.Should().BeApproximately(plainWidth + (10 * 2), 0.01f);
    }

    [Fact]
    public void MakesLinesAsTallAsTheFacesAscenderDescenderAndLineGap()
    {
        TextLayout layout = _builder.Layout("Line\nLine");

        Vector2 size = layout.Measure();

        FontFace face = _builder.Face;
        float lineHeight = (face.Ascender - face.Descender + face.LineGap) * 17f / face.UnitsPerEm;
        layout.LineHeight.Should().BeApproximately(lineHeight, 0.001f);
        layout.LineCount.Should().Be(2);
        size.Y.Should().BeApproximately(lineHeight * 2, 0.001f);
    }

    [Fact]
    public void BreaksLinesAfterTheLastSpaceThatFits()
    {
        TextLayout layout = _builder.Layout("Find the key to the");
        float fitting = layout.Measure().X;
        layout.Text = "Find the key to the cellar door";

        layout.MaxWidth = fitting + 2;

        layout.LineCount.Should().Be(2);
        layout.GetLineWidth(0).Should().BeLessThanOrEqualTo(layout.MaxWidth);
        Lines(layout).Should().Equal("Find the key to the ", "cellar door");
    }

    [Fact]
    public void BreaksAWordLongerThanTheWidthInsideIt()
    {
        TextLayout layout = _builder.Layout("Unbreakable");
        float fullWidth = layout.Measure().X;

        layout.MaxWidth = fullWidth / 2;

        layout.LineCount.Should().BeGreaterThan(1);
        for (int line = 0; line < layout.LineCount; line++)
        {
            layout.GetLineWidth(line).Should().BeLessThanOrEqualTo(layout.MaxWidth + 0.01f);
        }
    }

    [Fact]
    public void LaysOutAgainOnlyWhenSomethingItDependsOnChanges()
    {
        TextLayout layout = _builder.Layout("Talk");
        layout.Measure();

        layout.Text = "Talk";
        layout.Size = 17;
        layout.Measure();
        int unchanged = layout.Layouts;
        layout.Text = "Leave";
        layout.Measure();

        unchanged.Should().Be(1);
        layout.Layouts.Should().Be(2);
    }

    [Fact]
    public void MeasuresAnEmptyTextAsOneEmptyLine()
    {
        TextLayout layout = _builder.Layout(string.Empty);

        Vector2 size = layout.Measure();

        size.X.Should().Be(0);
        layout.LineCount.Should().Be(1);
    }

    /// <summary>The text of each line, rebuilt from the glyphs' lines (Rajdhani maps each letter to one glyph).</summary>
    private static List<string> Lines(TextLayout layout)
    {
        List<int> lineOfGlyph = [.. layout.GetGlyphs().Select(glyph => glyph.Line)];
        List<string> lines = [];
        int start = 0;
        for (int line = 0; line < layout.LineCount; line++)
        {
            int count = lineOfGlyph.Count(index => index == line);
            lines.Add(layout.Text.Substring(start, count));
            start += count;
        }

        return lines;
    }
}
