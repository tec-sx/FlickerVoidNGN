using System.Numerics;

using FlickerVoid.Engine.Ui.Drawing;

using HarfBuzzSharp;

using SkiaSharp;

using Buffer = HarfBuzzSharp.Buffer;

namespace FlickerVoid.Engine.Ui.Text;

/// <summary>
/// A text set in a face at a size: shaped by HarfBuzz, with a letter spacing added after every glyph as Avalonia adds it, broken into
/// lines at the newlines and, past a width, after the last space that fits (inside a word when none does). Lines are as tall as the
/// face's ascender, descender and line gap. It is laid out again only when something it depends on changes. Sizes are in the
/// interface's units; <see cref="Scale"/> is how many pixels a unit covers, so glyphs are drawn sharp at that size.
/// </summary>
public sealed class TextLayout : IDisposable
{
    private readonly List<PlacedGlyph> _glyphs = [];
    private readonly List<Line> _lines = [];
    private readonly Buffer _buffer = new();
    private FontFace _face;
    private string _text = string.Empty;
    private float _size;
    private float _letterSpacing;
    private float _maxWidth = float.PositiveInfinity;
    private float _scale = 1;
    private bool _laidOut;
    private float _width;

    public TextLayout(FontFace face, float size)
    {
        _face = face;
        _size = size;
    }

    public FontFace Face
    {
        get => _face;
        set => Change(ref _face, value);
    }

    public string Text
    {
        get => _text;
        set => Change(ref _text, value ?? string.Empty);
    }

    /// <summary>The font size: the em, in units.</summary>
    public float Size
    {
        get => _size;
        set => Change(ref _size, value);
    }

    /// <summary>Added after every glyph, in units.</summary>
    public float LetterSpacing
    {
        get => _letterSpacing;
        set => Change(ref _letterSpacing, value);
    }

    /// <summary>The width lines break at; infinite keeps each paragraph on one line.</summary>
    public float MaxWidth
    {
        get => _maxWidth;
        set => Change(ref _maxWidth, value);
    }

    /// <summary>Pixels per unit, which glyphs are drawn and placed at.</summary>
    public float Scale
    {
        get => _scale;
        set => Change(ref _scale, value);
    }

    /// <summary>Draws a line under each line of text, where the face says.</summary>
    public bool Underline { get; set; }

    /// <summary>How many times the text was laid out.</summary>
    public int Layouts { get; private set; }

    public float LineHeight => (_face.Ascender - _face.Descender + _face.LineGap) * Em;

    /// <summary>How far the first baseline is below the top.</summary>
    public float Baseline => _face.Ascender * Em;

    public int LineCount
    {
        get
        {
            Layout();
            return _lines.Count;
        }
    }

    /// <summary>The widest line without its trailing spaces, and the height of the lines.</summary>
    public Vector2 Measure()
    {
        Layout();
        return new Vector2(_width, _lines.Count * LineHeight);
    }

    /// <summary>The width of a line without its trailing spaces.</summary>
    public float GetLineWidth(int line)
    {
        Layout();
        return _lines[line].Width;
    }

    /// <summary>The glyphs' pen positions from the start of their line, in units, in order.</summary>
    public IEnumerable<(int Line, ushort Glyph, float X)> GetGlyphs()
    {
        Layout();
        foreach (PlacedGlyph glyph in _glyphs)
        {
            yield return (glyph.Line, glyph.Glyph, glyph.X);
        }
    }

    /// <summary>
    /// Adds a quad per visible glyph, and the underlines, with the text's top left at an origin in the placement's units. Glyphs are
    /// placed at quarter pixels and the baselines at whole pixels, as Skia places them.
    /// </summary>
    public void Draw(DrawList list, GlyphAtlas atlas, Vector2 origin, UiColor color, int placement = 0)
    {
        Layout();
        float pixelSize = _size * _scale;
        foreach (PlacedGlyph glyph in _glyphs)
        {
            float baseline = MathF.Round((origin.Y + (glyph.Line * LineHeight) + Baseline - glyph.Rise) * _scale);
            float pen = MathF.Round((origin.X + glyph.X) * _scale * GlyphAtlas.Subpixels) / GlyphAtlas.Subpixels;
            float whole = MathF.Floor(pen);
            int subpixel = (int)((pen - whole) * GlyphAtlas.Subpixels);
            AtlasGlyph drawn = atlas.Get(_face, pixelSize, glyph.Glyph, subpixel);
            if (drawn.IsEmpty)
            {
                continue;
            }

            UiRect rect = new((whole + drawn.Left) / _scale, (baseline + drawn.Top) / _scale, drawn.Width / _scale, drawn.Height / _scale);
            UiQuad quad = UiQuad.Glyph(rect, drawn.Texture, drawn.Uv, color, placement);
            list.Add(quad);
        }

        if (Underline)
        {
            DrawUnderlines(list, origin, color, placement);
        }
    }

    public void Dispose() => _buffer.Dispose();

    private float Em => _size / _face.UnitsPerEm;

    private void DrawUnderlines(DrawList list, Vector2 origin, UiColor color, int placement)
    {
        using SKFont font = _face.CreateSkiaFont(_size);
        SKFontMetrics metrics = font.Metrics;
        float position = metrics.UnderlinePosition ?? (_size * 0.1f);
        float thickness = metrics.UnderlineThickness ?? (_size / 18);
        for (int line = 0; line < _lines.Count; line++)
        {
            float y = origin.Y + (line * LineHeight) + Baseline + position;
            UiRect rect = new(origin.X, y, _lines[line].Width, thickness);
            UiQuad quad = UiQuad.Box(rect, color, placement);
            list.Add(quad);
        }
    }

    private void Change<T>(ref T field, T value)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        _laidOut = false;
    }

    private void Layout()
    {
        if (_laidOut)
        {
            return;
        }

        _laidOut = true;
        Layouts++;
        _glyphs.Clear();
        _lines.Clear();
        _width = 0;
        int start = 0;
        while (true)
        {
            int end = _text.IndexOf('\n', start);
            int length = end < 0 ? _text.Length - start : end - start;
            LayoutParagraph(start, length);
            if (end < 0)
            {
                break;
            }

            start = end + 1;
        }
    }

    private void LayoutParagraph(int start, int length)
    {
        int first = _glyphs.Count;
        if (length > 0)
        {
            Shape(start, length);
        }

        int lineStart = first;
        int lastBreak = -1;
        for (int index = first; index < _glyphs.Count; index++)
        {
            PlacedGlyph glyph = _glyphs[index];
            float lineLeft = _glyphs[lineStart].X;
            float right = glyph.X + glyph.Advance - lineLeft;
            if (!glyph.IsSpace && right > _maxWidth + 0.01f && index > lineStart)
            {
                int breakAt = lastBreak > lineStart ? lastBreak : index;
                EndLine(lineStart, breakAt);
                lineStart = breakAt;
                lastBreak = -1;
                index = breakAt - 1;
                continue;
            }

            if (glyph.IsSpace)
            {
                lastBreak = index + 1;
            }
        }

        EndLine(lineStart, _glyphs.Count);
    }

    /// <summary>Makes the glyphs from start to end a line: their positions from its start, and its width without trailing spaces.</summary>
    private void EndLine(int start, int end)
    {
        int line = _lines.Count;
        float left = start < end ? _glyphs[start].X : 0;
        float width = 0;
        for (int index = start; index < end; index++)
        {
            PlacedGlyph glyph = _glyphs[index];
            float x = glyph.X - left;
            _glyphs[index] = glyph with { X = x, Line = line };
            if (!glyph.IsSpace)
            {
                width = x + glyph.Advance;
            }
        }

        _lines.Add(new Line(width));
        _width = Math.Max(_width, width);
    }

    private void Shape(int start, int length)
    {
        _buffer.Reset();
        _buffer.AddUtf16(_text, start, length);
        _buffer.GuessSegmentProperties();
        Font font = _face.Shaper;
        font.Shape(_buffer);
        font.GetScale(out int xScale, out _);
        float em = _size / xScale;
        ReadOnlySpan<GlyphInfo> infos = _buffer.GetGlyphInfoSpan();
        ReadOnlySpan<GlyphPosition> positions = _buffer.GetGlyphPositionSpan();
        float pen = 0;
        for (int index = 0; index < infos.Length; index++)
        {
            GlyphInfo info = infos[index];
            GlyphPosition position = positions[index];
            float advance = (position.XAdvance * em) + _letterSpacing;
            float x = pen + (position.XOffset * em);
            float rise = position.YOffset * em;
            int cluster = (int)info.Cluster;
            bool space = cluster < _text.Length && char.IsWhiteSpace(_text[cluster]);
            _glyphs.Add(new PlacedGlyph((ushort)info.Codepoint, x, rise, advance, space, 0));
            pen += advance;
        }
    }

    private readonly record struct PlacedGlyph(ushort Glyph, float X, float Rise, float Advance, bool IsSpace, int Line);

    private readonly record struct Line(float Width);
}
