using System;
using System.IO;
using System.Numerics;
using Straylight.Framework.Painting.Outlines;

namespace Straylight.Framework.Painting.Fonts;

/// <summary>
/// A TrueType font (.ttf): which glyph draws a character, how wide each is, how close two of them stand, and their outlines. Every
/// size is in ems, for letters of size one, with y running down from the line the letters stand on.
/// </summary>
public sealed class Font
{
    /// <summary>A letter made of letters made of letters: a file that goes round in circles stops here.</summary>
    private const int DeepestGlyph = 8;

    private const uint TrueTypeVersion = 0x00010000;
    private const uint TrueTypeTag = 0x74727565;

    /// <summary>How far letters reach over the line they stand on, and under it, both more than zero.</summary>
    public readonly float Ascent;
    public readonly float Descent;

    /// <summary>The room a font asks for between one line's lowest and the next one's highest.</summary>
    public readonly float LineGap;

    public readonly float CapitalHeight;

    /// <summary>Where the middle of an underline lies under the line the letters stand on, and how thick it is.</summary>
    public readonly float UnderlineDepth;
    public readonly float UnderlineThickness;

    public readonly int GlyphCount;

    private readonly byte[] _file;
    private readonly FontData _glyphs;
    private readonly FontData _places;
    private readonly bool _longPlaces;
    private readonly float _unit;
    private readonly float[] _advances;
    private readonly CharacterMap _characters;
    private readonly KerningTable _kerning;

    /// <summary>Reads a font file; one that is not TrueType, or is broken, throws an <see cref="InvalidDataException"/>.</summary>
    public Font(byte[] file)
    {
        _file = file;
        FontData start = new FontData(file, 0, file.Length);
        uint version = start.UInt(0);
        if (version != TrueTypeVersion && version != TrueTypeTag)
        {
            throw new InvalidDataException("Not a TrueType font (.ttf); OpenType fonts with PostScript outlines (.otf) and web fonts are not read.");
        }

        FontData head = GetTable("head", true);
        FontData horizontal = GetTable("hhea", true);
        FontData metrics = GetTable("OS/2", false);
        FontData post = GetTable("post", false);
        _glyphs = GetTable("glyf", true);
        _places = GetTable("loca", true);
        _longPlaces = head.Short(50) != 0;
        _unit = 1f / Math.Max((int)head.UShort(18), 1);
        GlyphCount = GetTable("maxp", true).UShort(4);
        Ascent = horizontal.Short(4) * _unit;
        Descent = -horizontal.Short(6) * _unit;
        LineGap = horizontal.Short(8) * _unit;
        CapitalHeight = Ascent;
        if (metrics.Length >= 78 && (metrics.UShort(62) & 128) != 0)
        {
            // The font asks for its typographic sizes to be used.
            Ascent = metrics.Short(68) * _unit;
            Descent = -metrics.Short(70) * _unit;
            LineGap = metrics.Short(72) * _unit;
        }

        if (metrics.Length >= 90 && metrics.UShort(0) >= 2)
        {
            CapitalHeight = metrics.Short(88) * _unit;
        }

        if (post.Length >= 12)
        {
            UnderlineDepth = -post.Short(8) * _unit;
            UnderlineThickness = post.Short(10) * _unit;
        }

        _advances = ReadAdvances(horizontal.UShort(34));
        _characters = new CharacterMap(GetTable("cmap", true));
        _kerning = new KerningTable(GetTable("GPOS", false), GetTable("kern", false));
    }

    /// <summary>The glyph that draws a character; 0, the font's sign for a missing one, when it has none.</summary>
    public int FindGlyph(int character)
    {
        return _characters.Find(character);
    }

    public float GetAdvance(int glyph)
    {
        if ((uint)glyph >= (uint)_advances.Length)
        {
            return 0;
        }

        return _advances[glyph];
    }

    /// <summary>How much further apart two glyphs stand than the left one's width says; less than zero for closer.</summary>
    public float GetKerning(int left, int right)
    {
        return _kerning.Find(left, right) * _unit;
    }

    /// <summary>Draws a glyph's outline with its pen at the origin; a glyph of nothing, such as a space, draws nothing.</summary>
    public void DrawGlyph(int glyph, Outline outline)
    {
        // Font files run up, the screen down.
        Matrix3x2 place = Matrix3x2.CreateScale(_unit, -_unit);
        DrawGlyph(glyph, place, outline, DeepestGlyph);
    }

    private FontData GetTable(string name, bool isNeeded)
    {
        FontData start = new FontData(_file, 0, _file.Length);
        uint tag = ((uint)name[0] << 24) | ((uint)name[1] << 16) | ((uint)name[2] << 8) | name[3];
        int count = start.UShort(4);
        for (int i = 0; i < count; i++)
        {
            int record = 12 + (i * 16);
            if (start.UInt(record) == tag)
            {
                return new FontData(_file, (int)start.UInt(record + 8), (int)start.UInt(record + 12));
            }
        }

        if (isNeeded)
        {
            throw new InvalidDataException("The font has no " + name + " table.");
        }

        return default;
    }

    private float[] ReadAdvances(int count)
    {
        FontData widths = GetTable("hmtx", true);
        float[] advances = new float[GlyphCount];
        float last = 0;
        for (int glyph = 0; glyph < GlyphCount; glyph++)
        {
            if (glyph < count)
            {
                last = widths.UShort(glyph * 4) * _unit;
            }

            advances[glyph] = last;
        }

        return advances;
    }

    private FontData GetGlyph(int glyph)
    {
        if ((uint)glyph >= (uint)GlyphCount)
        {
            return default;
        }

        int from;
        int to;
        if (_longPlaces)
        {
            from = (int)_places.UInt(glyph * 4);
            to = (int)_places.UInt((glyph * 4) + 4);
        }
        else
        {
            from = _places.UShort(glyph * 2) * 2;
            to = _places.UShort((glyph * 2) + 2) * 2;
        }

        if (to <= from)
        {
            return default;
        }

        return _glyphs.From(from);
    }

    private void DrawGlyph(int glyph, in Matrix3x2 place, Outline outline, int depth)
    {
        FontData data = GetGlyph(glyph);
        if (data.IsEmpty || depth == 0)
        {
            return;
        }

        int contours = data.Short(0);
        if (contours < 0)
        {
            DrawParts(data, place, outline, depth);
            return;
        }

        DrawContours(data, contours, place, outline);
    }

    /// <summary>A glyph made of others, such as a letter and its accent, each moved and scaled.</summary>
    private void DrawParts(FontData data, in Matrix3x2 place, Outline outline, int depth)
    {
        const int Words = 1;
        const int Offsets = 2;
        const int Scale = 8;
        const int More = 32;
        const int TwoScales = 64;
        const int Whole = 128;
        int at = 10;
        int flags;
        do
        {
            flags = data.UShort(at);
            int glyph = data.UShort(at + 2);
            at += 4;
            float x = 0;
            float y = 0;
            if ((flags & Words) != 0)
            {
                if ((flags & Offsets) != 0)
                {
                    x = data.Short(at);
                    y = data.Short(at + 2);
                }

                at += 4;
            }
            else
            {
                if ((flags & Offsets) != 0)
                {
                    x = (sbyte)data.Byte(at);
                    y = (sbyte)data.Byte(at + 1);
                }

                at += 2;
            }

            Matrix3x2 part = new Matrix3x2(1, 0, 0, 1, x, y);
            if ((flags & Scale) != 0)
            {
                part.M11 = data.Short(at) / 16384f;
                part.M22 = part.M11;
                at += 2;
            }
            else if ((flags & TwoScales) != 0)
            {
                part.M11 = data.Short(at) / 16384f;
                part.M22 = data.Short(at + 2) / 16384f;
                at += 4;
            }
            else if ((flags & Whole) != 0)
            {
                part.M11 = data.Short(at) / 16384f;
                part.M12 = data.Short(at + 2) / 16384f;
                part.M21 = data.Short(at + 4) / 16384f;
                part.M22 = data.Short(at + 6) / 16384f;
                at += 8;
            }

            Matrix3x2 whole = part * place;
            DrawGlyph(glyph, whole, outline, depth - 1);
        }
        while ((flags & More) != 0);
    }

    /// <summary>
    /// A glyph's own contours: points on the line and controls beside it, a point on the line left out between every two controls. The
    /// flags come first, then every x, then every y, so three readers walk the file side by side.
    /// </summary>
    private static void DrawContours(FontData data, int contours, in Matrix3x2 place, Outline outline)
    {
        const int OnLine = 1;
        const int ShortX = 2;
        const int ShortY = 4;
        const int Repeats = 8;
        const int SameX = 16;
        const int SameY = 32;
        if (contours == 0)
        {
            return;
        }

        int points = data.UShort(10 + ((contours - 1) * 2)) + 1;
        int instructions = data.UShort(10 + (contours * 2));
        int flagsStart = 10 + (contours * 2) + 2 + instructions;
        int flagAt = flagsStart;
        int xSize = 0;
        int left = points;
        while (left > 0)
        {
            int flag = data.Byte(flagAt);
            flagAt++;
            int times = 1;
            if ((flag & Repeats) != 0)
            {
                times += data.Byte(flagAt);
                flagAt++;
            }

            int size = 2;
            if ((flag & ShortX) != 0)
            {
                size = 1;
            }
            else if ((flag & SameX) != 0)
            {
                size = 0;
            }

            xSize += size * Math.Min(times, left);
            left -= times;
        }

        int xAt = flagAt;
        int yAt = flagAt + xSize;
        flagAt = flagsStart;
        int repeated = 0;
        int current = 0;
        int x = 0;
        int y = 0;
        int point = 0;
        for (int contour = 0; contour < contours; contour++)
        {
            int last = data.UShort(10 + (contour * 2));
            Vector2 firstControl = Vector2.Zero;
            Vector2 control = Vector2.Zero;
            bool startsBeside = false;
            bool hasControl = false;
            bool hasStarted = false;
            for (; point <= last; point++)
            {
                if (repeated > 0)
                {
                    repeated--;
                }
                else
                {
                    current = data.Byte(flagAt);
                    flagAt++;
                    if ((current & Repeats) != 0)
                    {
                        repeated = data.Byte(flagAt);
                        flagAt++;
                    }
                }

                x += ReadStep(data, ref xAt, (current & ShortX) != 0, (current & SameX) != 0);
                y += ReadStep(data, ref yAt, (current & ShortY) != 0, (current & SameY) != 0);
                Vector2 at = Vector2.Transform(new Vector2(x, y), place);
                bool isOnLine = (current & OnLine) != 0;
                if (!hasStarted)
                {
                    if (isOnLine)
                    {
                        outline.MoveTo(at);
                        hasStarted = true;
                    }
                    else if (!startsBeside)
                    {
                        firstControl = at;
                        startsBeside = true;
                    }
                    else
                    {
                        outline.MoveTo((firstControl + at) * 0.5f);
                        hasStarted = true;
                        control = at;
                        hasControl = true;
                    }

                    continue;
                }

                if (isOnLine)
                {
                    DrawTo(outline, hasControl, control, at);
                    hasControl = false;
                    continue;
                }

                if (hasControl)
                {
                    outline.CurveTo(control, (control + at) * 0.5f);
                }

                control = at;
                hasControl = true;
            }

            if (!hasStarted)
            {
                continue;
            }

            Vector2 start = outline.ContourStart;
            if (startsBeside)
            {
                if (hasControl)
                {
                    outline.CurveTo(control, (control + firstControl) * 0.5f);
                }

                control = firstControl;
                hasControl = true;
            }

            if (hasControl)
            {
                outline.CurveTo(control, start);
            }

            outline.Close();
        }
    }

    private static void DrawTo(Outline outline, bool hasControl, Vector2 control, Vector2 point)
    {
        if (hasControl)
        {
            outline.CurveTo(control, point);
        }
        else
        {
            outline.LineTo(point);
        }
    }

    /// <summary>A step from the last point: one byte whose sign is the flag, two bytes, or none where it stays.</summary>
    private static int ReadStep(FontData data, ref int at, bool isShort, bool isSame)
    {
        if (isShort)
        {
            int step = data.Byte(at);
            at++;
            if (isSame)
            {
                return step;
            }

            return -step;
        }

        if (isSame)
        {
            return 0;
        }

        int far = data.Short(at);
        at += 2;
        return far;
    }
}
