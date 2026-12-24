using System;
using Straylight.Framework.Painting.Fonts;
using Straylight.Framework.Painting.Outlines;

namespace Straylight.Framework.Elements.Texts;

/// <summary>A font at one weight, its letters' widths and outlines kept as texts first use them.</summary>
internal sealed class FontFace
{
    private const int Unknown = -2;

    public readonly string Family;
    public readonly int Weight;
    public readonly Font Font;

    private readonly OutlineTable _outlines;
    private readonly Outline _pen = new Outline();
    private readonly int[] _drawn;

    public FontFace(string family, int weight, Font font, OutlineTable outlines)
    {
        Family = family;
        Weight = weight;
        Font = font;
        _outlines = outlines;
        _drawn = new int[font.GlyphCount];
        Array.Fill(_drawn, Unknown);
    }

    /// <summary>The outline of a glyph in the table the texts are drawn with; none for one without lines, such as a space.</summary>
    public int GetOutline(int glyph)
    {
        int outline = _drawn[glyph];
        if (outline == Unknown)
        {
            _pen.Clear();
            Font.DrawGlyph(glyph, _pen);
            outline = _outlines.Add(_pen);
            _drawn[glyph] = outline;
        }

        return outline;
    }
}
