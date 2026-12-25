using System;
using System.Numerics;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Tree;
using Straylight.Framework.Painting.Fonts;
using Straylight.Framework.Painting.Outlines;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.Elements.Texts;

/// <summary>The texts on the screen: their words, letters and lines, worked out again only when a text, its style or its room changes.</summary>
internal sealed class TextTable
{
    private const int Dots = 0x2026;

    // How high a line through the words lies, as a share of a capital's height: the middle of the small letters.
    private const float StruckAt = 0.4f;

    public TextRow[] Rows = new TextRow[32];

    private readonly FontLibrary _fonts;
    private int[] _free = new int[16];
    private int _freeCount;
    private int _count;

    public TextTable(FontLibrary fonts)
    {
        _fonts = fonts;
    }

    public int Count
    {
        get
        {
            return _count - _freeCount;
        }
    }

    /// <summary>Adds an empty text for an element and returns its row.</summary>
    public int Add(int node)
    {
        int row;
        if (_freeCount > 0)
        {
            _freeCount--;
            row = _free[_freeCount];
        }
        else
        {
            row = _count;
            _count++;
            if (row == Rows.Length)
            {
                Array.Resize(ref Rows, row * 2);
            }

            Rows[row].Letters = Array.Empty<char>();
            Rows[row].Glyphs = Array.Empty<GlyphPlace>();
            Rows[row].Lines = new TextLine[1];
        }

        ref TextRow text = ref Rows[row];
        text.Node = node;
        text.LetterCount = 0;
        text.Style = WordStyle.CreateRoot();
        text.IsShaped = false;
        return row;
    }

    /// <summary>Takes a text away; its room for letters is kept for the next.</summary>
    public void Remove(int row)
    {
        Rows[row].Node = -1;
        Rows[row].Face = null;
        if (_freeCount == _free.Length)
        {
            Array.Resize(ref _free, _freeCount * 2);
        }

        _free[_freeCount] = row;
        _freeCount++;
    }

    /// <summary>Gives a text its words; false when they are the ones it has.</summary>
    public bool SetLetters(int row, ReadOnlySpan<char> letters)
    {
        ref TextRow text = ref Rows[row];
        ReadOnlySpan<char> has = new ReadOnlySpan<char>(text.Letters, 0, text.LetterCount);
        if (has.SequenceEqual(letters))
        {
            return false;
        }

        if (letters.Length > text.Letters.Length)
        {
            int length = (int)BitOperations.RoundUpToPowerOf2((uint)letters.Length);
            text.Letters = new char[Math.Max(length, 16)];
        }

        letters.CopyTo(text.Letters);
        text.LetterCount = letters.Length;
        text.IsShaped = false;
        return true;
    }

    public ReadOnlySpan<char> GetLetters(int row)
    {
        return new ReadOnlySpan<char>(Rows[row].Letters, 0, Rows[row].LetterCount);
    }

    /// <summary>Gives a text the style it is written in; false when only its colour, if anything, is another.</summary>
    public bool SetStyle(int row, in WordStyle style)
    {
        ref TextRow text = ref Rows[row];
        ref WordStyle has = ref text.Style;
        bool isSame = has.Size == style.Size
            && has.Weight == style.Weight
            && has.Spacing == style.Spacing
            && has.LineHeight == style.LineHeight
            && has.IsWrapped == style.IsWrapped
            && has.IsTrimmed == style.IsTrimmed
            && ReferenceEquals(has.Family, style.Family);
        has = style;
        if (!isSame)
        {
            text.IsShaped = false;
        }

        return !isSame;
    }

    /// <summary>Whether a row has a text.</summary>
    public bool IsUsed(int row)
    {
        return row < _count && Rows[row].Node >= 0;
    }

    /// <summary>Has every text written again, as after a font was added.</summary>
    public void Forget()
    {
        for (int i = 0; i < _count; i++)
        {
            Rows[i].IsShaped = false;
        }
    }

    /// <summary>How much room a text takes when it is given a width, its lines broken to fit where it wraps.</summary>
    public Vector2 Measure(int row, float room)
    {
        ref TextRow text = ref Rows[row];
        if (!text.IsShaped)
        {
            Shape(ref text);
        }

        // Lines that fitted before fit in any room as wide as the whole.
        bool isLaid = text.Room == room || (text.Room >= text.NaturalWidth && room >= text.NaturalWidth);
        if (!isLaid)
        {
            Break(ref text, room);
        }

        return text.Size;
    }

    /// <summary>How far from the left of a box a letter of a text on one line stands, or for the one after the last where the text ends.</summary>
    public float FindPlace(int row, int letter, float width)
    {
        ref TextRow text = ref Rows[row];
        if (text.LineCount == 0)
        {
            return 0;
        }

        int glyph = 0;
        for (int i = 0; i < letter; i++)
        {
            if (!char.IsLowSurrogate(text.Letters[i]))
            {
                glyph++;
            }
        }

        return FindStart(text, text.Lines[0], width) + FindEdge(text, glyph);
    }

    /// <summary>The letter of a text on one line whose left edge is the nearest to a place in a box, or the one after the last.</summary>
    public int FindLetter(int row, float across, float width)
    {
        ref TextRow text = ref Rows[row];
        if (text.LineCount == 0)
        {
            return 0;
        }

        across -= FindStart(text, text.Lines[0], width);
        int glyph = 0;
        int letter = 0;
        while (glyph < text.GlyphCount && across > (FindEdge(text, glyph) + FindEdge(text, glyph + 1)) * 0.5f)
        {
            glyph++;
            letter++;
            if (letter < text.LetterCount && char.IsLowSurrogate(text.Letters[letter]))
            {
                letter++;
            }
        }

        return letter;
    }

    /// <summary>
    /// Paints a text into a box that begins at a position and is a width wide, on a list of a group. Each line stands on whole pixels, as
    /// thin letters are clearest there.
    /// </summary>
    public void Paint(int row, PaintList list, int group, Vector2 position, float width, PaintColor color)
    {
        Paint(row, list, null, group, position, width, color, default);
    }

    /// <summary>Paints the glow of a text's letters, all of it before the letters.</summary>
    public void PaintGlow(int row, PaintList list, OutlineTable outlines, int group, Vector2 position, float width, in PaintGlow glow)
    {
        Paint(row, list, outlines, group, position, width, glow.Color, glow);
    }

    // The letters, or their glow where the table their curves are found in is given.
    private void Paint(int row, PaintList list, OutlineTable? outlines, int group, Vector2 position, float width, PaintColor color, in PaintGlow glow)
    {
        ref TextRow text = ref Rows[row];
        FontFace? face = text.Face;
        if (face == null || !text.IsShaped)
        {
            return;
        }

        float size = text.Style.Size;
        float lineHeight = GetLineHeight(text);
        float ownHeight = (face.Font.Ascent + face.Font.Descent + face.Font.LineGap) * size;
        float baseline = position.Y + ((lineHeight - ownHeight) * 0.5f) + (face.Font.Ascent * size);
        Vector2 scale = new Vector2(size);
        for (int i = 0; i < text.LineCount; i++)
        {
            ref TextLine line = ref text.Lines[i];
            float x = position.X + FindStart(text, line, width);
            float start = 0;
            if (line.Count > 0)
            {
                start = text.Glyphs[line.Start].X;
            }

            float end = 0;
            for (int glyph = line.Start; glyph < line.Start + line.Count; glyph++)
            {
                ref GlyphPlace place = ref text.Glyphs[glyph];
                end = place.X + place.Advance - start;
                if (place.Outline >= 0)
                {
                    Vector2 at = new Vector2(x + place.X - start, baseline);
                    AddGlyph(list, outlines, group, place.Outline, at, scale, color, glow);
                }
            }

            if (line.IsCut)
            {
                int dots = face.Font.FindGlyph(Dots);
                int outline = face.GetOutline(dots);
                Vector2 at = new Vector2(x + end, baseline);
                AddGlyph(list, outlines, group, outline, at, scale, color, glow);
            }

            float thickness = MathF.Max(face.Font.UnderlineThickness * size, 1);
            if (text.Style.IsUnderlined)
            {
                float middle = baseline + (face.Font.UnderlineDepth * size);
                Vector2 from = new Vector2(x, middle - (thickness * 0.5f));
                AddRule(list, outlines, group, from, new Vector2(line.Width, thickness), color, glow);
            }

            if (text.Style.IsStruck)
            {
                float middle = baseline - (face.Font.CapitalHeight * StruckAt * size);
                Vector2 from = new Vector2(x, middle - (thickness * 0.5f));
                AddRule(list, outlines, group, from, new Vector2(line.Width, thickness), color, glow);
            }

            baseline += lineHeight;
        }
    }

    // How far from a box's left a line begins.
    private static float FindStart(in TextRow text, in TextLine line, float width)
    {
        if (text.Style.Align == StyleAlignType.Center)
        {
            return (width - line.Width) * 0.5f;
        }

        if (text.Style.Align == StyleAlignType.End)
        {
            return width - line.Width;
        }

        return 0;
    }

    // Where a letter begins, or for the one after the last where that ends.
    private static float FindEdge(in TextRow text, int glyph)
    {
        if (glyph < text.GlyphCount)
        {
            return text.Glyphs[glyph].X;
        }

        if (text.GlyphCount == 0)
        {
            return 0;
        }

        ref GlyphPlace last = ref text.Glyphs[text.GlyphCount - 1];
        return last.X + last.Advance;
    }

    private static void AddRule(PaintList list, OutlineTable? outlines, int group, Vector2 at, Vector2 size, PaintColor color, in PaintGlow glow)
    {
        PaintBox rule = new PaintBox(at, size, color);
        if (outlines == null)
        {
            list.AddBox(group, rule);
        }
        else
        {
            list.AddGlow(group, rule, glow);
        }
    }

    private static void AddGlyph(PaintList list, OutlineTable? outlines, int group, int outline, Vector2 at, Vector2 scale, PaintColor color, in PaintGlow glow)
    {
        if (outlines == null)
        {
            list.AddOutline(group, outline, at, scale, color, false, true);
            return;
        }

        int curves = outlines.FindCurves(outline);
        list.AddOutlineGlow(group, curves, at, scale, glow, false, true);
    }

    private static float GetLineHeight(in TextRow text)
    {
        Font font = text.Face!.Font;
        return (font.Ascent + font.Descent + font.LineGap) * text.Style.Size * text.Style.LineHeight;
    }

    // Puts the letters after each other, and finds where a line can end.
    private void Shape(ref TextRow text)
    {
        text.IsShaped = true;
        text.Room = float.NaN;
        text.GlyphCount = 0;
        text.NaturalWidth = 0;
        FontFace? face = _fonts.Find(text.Style.Family, text.Style.Weight);
        text.Face = face;
        if (face == null)
        {
            return;
        }

        if (text.Glyphs.Length < text.LetterCount)
        {
            text.Glyphs = new GlyphPlace[text.Letters.Length];
        }

        float size = text.Style.Size;
        float spacing = text.Style.Spacing * size / 1000;
        float x = 0;
        float lineStart = 0;
        int last = -1;
        FontFace? lastFace = null;
        int at = 0;
        while (at < text.LetterCount)
        {
            int character = text.Letters[at];
            at++;
            if (char.IsHighSurrogate((char)character) && at < text.LetterCount && char.IsLowSurrogate(text.Letters[at]))
            {
                character = char.ConvertToUtf32((char)character, text.Letters[at]);
                at++;
            }

            if (character == '\r')
            {
                continue;
            }

            ref GlyphPlace place = ref text.Glyphs[text.GlyphCount];
            text.GlyphCount++;
            place.X = x;
            place.Breaks = FindBreaks(character);
            if (character == '\n')
            {
                place.Outline = -1;
                place.Advance = 0;
                text.NaturalWidth = MathF.Max(text.NaturalWidth, x - lineStart);
                lineStart = x;
                last = -1;
                continue;
            }

            if (character == '\t')
            {
                character = ' ';
            }

            FontFace own = face;
            int glyph = own.Font.FindGlyph(character);
            if (glyph == 0)
            {
                own = _fonts.FindFor(character, face);
                glyph = own.Font.FindGlyph(character);
            }

            if (last >= 0 && ReferenceEquals(own, lastFace))
            {
                float kerning = own.Font.GetKerning(last, glyph) * size;
                x += kerning;
                place.X = x;
            }

            place.Outline = own.GetOutline(glyph);
            place.Advance = (own.Font.GetAdvance(glyph) * size) + spacing;
            x += place.Advance;
            last = glyph;
            lastFace = own;
        }

        text.NaturalWidth = MathF.Max(text.NaturalWidth, x - lineStart);
    }

    private static GlyphBreaks FindBreaks(int character)
    {
        switch (character)
        {
            case '\n':
                return GlyphBreaks.Ends | GlyphBreaks.IsSpace;
            case ' ':
            case '\t':
                return GlyphBreaks.CanEnd | GlyphBreaks.IsSpace;
            case '-':
            case 0x2010:
            case 0x2013:
            case 0x2014:
                return GlyphBreaks.CanEnd;
        }

        // Chinese and Japanese are written without spaces, and a line may end after any of their signs.
        if (character >= 0x2E80 && character < 0xD7A4)
        {
            return GlyphBreaks.CanEnd;
        }

        return GlyphBreaks.None;
    }

    private static void Break(ref TextRow text, float room)
    {
        text.Room = room;
        text.LineCount = 0;
        text.Size = Vector2.Zero;
        if (text.Face == null)
        {
            return;
        }

        float lineHeight = GetLineHeight(text);
        int start = 0;
        do
        {
            TextLine line = FindLine(text, start, room);
            if (text.LineCount == text.Lines.Length)
            {
                Array.Resize(ref text.Lines, text.LineCount * 2);
            }

            text.Lines[text.LineCount] = line;
            text.LineCount++;
            text.Size.X = MathF.Max(text.Size.X, line.Width);
            start = line.Start + line.Count;

            // What was cut off is not written on another line.
            while (line.IsCut && start < text.GlyphCount && (text.Glyphs[start - 1].Breaks & GlyphBreaks.Ends) == 0)
            {
                start++;
            }
        }
        while (start < text.GlyphCount);

        text.Size.Y = text.LineCount * lineHeight;
    }

    private static TextLine FindLine(in TextRow text, int start, float room)
    {
        TextLine line = default;
        line.Start = start;
        if (start >= text.GlyphCount)
        {
            return line;
        }

        // A letter that is over by a hair, as sums of parts are, still fits.
        float most = room + 0.01f;
        float from = text.Glyphs[start].X;
        int canEnd = -1;
        int at = start;
        while (at < text.GlyphCount)
        {
            ref GlyphPlace place = ref text.Glyphs[at];
            bool isSpace = (place.Breaks & GlyphBreaks.IsSpace) != 0;
            if (!isSpace && place.X + place.Advance - from > most && at > start)
            {
                if (text.Style.IsTrimmed)
                {
                    return Cut(text, start, at, most);
                }

                if (text.Style.IsWrapped)
                {
                    // At the last place a line can end, or in the middle of a word wider than the room.
                    if (canEnd >= 0)
                    {
                        at = canEnd + 1;
                    }

                    break;
                }
            }

            at++;
            if ((place.Breaks & GlyphBreaks.Ends) != 0)
            {
                break;
            }

            if ((place.Breaks & GlyphBreaks.CanEnd) != 0)
            {
                canEnd = at - 1;
            }
        }

        line.Count = at - start;
        bool isBroken = at < text.GlyphCount || (text.Glyphs[at - 1].Breaks & GlyphBreaks.Ends) != 0;
        line.Width = MeasureLine(text, start, at, isBroken);
        return line;
    }

    // The width of a line's letters; the spaces a line was broken at take none.
    private static float MeasureLine(in TextRow text, int start, int end, bool isBroken)
    {
        while (isBroken && end > start && (text.Glyphs[end - 1].Breaks & GlyphBreaks.IsSpace) != 0)
        {
            end--;
        }

        if (end == start)
        {
            return 0;
        }

        ref GlyphPlace last = ref text.Glyphs[end - 1];
        return last.X + last.Advance - text.Glyphs[start].X;
    }

    // As many letters as leave room for three dots.
    private static TextLine Cut(in TextRow text, int start, int end, float most)
    {
        FontFace face = text.Face!;
        int dots = face.Font.FindGlyph(Dots);
        float dotsWidth = (face.Font.GetAdvance(dots) * text.Style.Size) + (text.Style.Spacing * text.Style.Size / 1000);
        float from = text.Glyphs[start].X;
        while (end > start + 1)
        {
            ref GlyphPlace last = ref text.Glyphs[end - 1];
            bool isSpace = (last.Breaks & GlyphBreaks.IsSpace) != 0;
            if (!isSpace && last.X + last.Advance - from + dotsWidth <= most)
            {
                break;
            }

            end--;
        }

        TextLine line = default;
        line.Start = start;
        line.Count = end - start;
        line.IsCut = true;
        line.Width = MeasureLine(text, start, end, true) + dotsWidth;
        return line;
    }
}
