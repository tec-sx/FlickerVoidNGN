using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;

namespace Straylight.Framework.Painting.Outlines;

/// <summary>
/// The outlines the GPU draws from, letters and icons alike, one after another in one array of words that only grows. Each is cut in
/// rows and columns, and each of these holds the curves that cross it, furthest first, so a pixel looks only at the few in its own
/// row and column and stops at the first that lies behind it. The layout is Eric Lengyel's Slug, with the curves kept in the lists.
/// </summary>
public sealed class OutlineTable
{
    /// <summary>What an outline of nothing, such as a space, is known by.</summary>
    public const int None = -1;

    /// <summary>
    /// An outline's first words: its least and largest corner, the rows and columns a unit, and how many there are of each
    /// (columns, rows from bit 8, filled even-odd in bit 16), one left over.
    /// </summary>
    internal const int HeaderWords = 8;

    /// <summary>A list's word holds how many curves it has in this many bits, and above them where they lie.</summary>
    internal const int CountBits = 12;

    /// <summary>A curve's words: three points.</summary>
    internal const int CurveWords = 6;

    internal const uint EvenOddBit = 1u << 16;

    private const int MostLists = 32;
    private const int MostCurves = (1 << CountBits) - 1;
    private const int MostWords = 1 << (32 - CountBits);

    /// <summary>Curves this close to a row or column, against the outline's size, belong to it too, as the GPU rounds.</summary>
    private const float Slack = 1f / 1024;

    private uint[] _words = new uint[4096];
    private int _wordCount;
    private readonly Dictionary<int, int> _curves = new Dictionary<int, int>();
    private int[] _order = new int[64];
    private float[] _reach = new float[64];

    public int Count { get; private set; }

    /// <summary>All the outlines' words, for the GPU.</summary>
    public ReadOnlySpan<uint> Words
    {
        get
        {
            return new ReadOnlySpan<uint>(_words, 0, _wordCount);
        }
    }

    /// <summary>The corners of the box that holds an outline.</summary>
    public void GetBounds(int outline, out Vector2 least, out Vector2 most)
    {
        least = new Vector2(ReadNumber(outline), ReadNumber(outline + 1));
        most = new Vector2(ReadNumber(outline + 2), ReadNumber(outline + 3));
    }

    /// <summary>
    /// The first word of all an outline's curves in one list, which a glow is measured from: its corners, how many there are and the
    /// curves. It is made the first time.
    /// </summary>
    public int FindCurves(int outline)
    {
        if (outline < 0)
        {
            return None;
        }

        int start;
        if (_curves.TryGetValue(outline, out start))
        {
            return start;
        }

        start = _wordCount;
        Grow(HeaderWords);
        Array.Copy(_words, outline, _words, start, HeaderWords);
        _wordCount += HeaderWords;
        uint shape = _words[outline + 6];
        int lists = (int)(shape & 255) + (int)((shape >> 8) & 255);
        int count = 0;
        for (int list = 0; list < lists; list++)
        {
            uint word = _words[outline + HeaderWords + list];
            int curve = outline + (int)(word >> CountBits);
            int end = curve + ((int)(word & MostCurves) * CurveWords);
            while (curve < end)
            {
                if (!IsListed(start + HeaderWords, count, curve))
                {
                    Grow(CurveWords);
                    Array.Copy(_words, curve, _words, _wordCount, CurveWords);
                    _wordCount += CurveWords;
                    count++;
                }

                curve += CurveWords;
            }
        }

        _words[start + 6] = (uint)count;
        _curves.Add(outline, start);
        return start;
    }

    /// <summary>Keeps an outline and returns what it is known by, its first word; <see cref="None"/> for one that fills nothing.</summary>
    public int Add(Outline outline)
    {
        Vector2 least;
        Vector2 most;
        outline.GetBounds(out least, out most);
        Vector2 size = most - least;
        if (!(size.X > 0) || !(size.Y > 0) || !float.IsFinite(size.X) || !float.IsFinite(size.Y))
        {
            return None;
        }

        // Pens lift without drawing home; what is filled goes home all the same.
        ReadOnlySpan<Curve> curves = outline.Curves;
        ReadOnlySpan<Contour> contours = outline.Contours;
        int lists = Math.Clamp((curves.Length + 2) / 3, 1, MostLists);
        int start = _wordCount;
        Grow(HeaderWords + (lists * 2));
        _wordCount += HeaderWords + (lists * 2);
        WriteNumber(start, least.X);
        WriteNumber(start + 1, least.Y);
        WriteNumber(start + 2, most.X);
        WriteNumber(start + 3, most.Y);
        WriteNumber(start + 4, lists / size.X);
        WriteNumber(start + 5, lists / size.Y);
        uint shape = (uint)lists | ((uint)lists << 8);
        if (outline.IsEvenOdd)
        {
            shape |= EvenOddBit;
        }

        _words[start + 6] = shape;
        _words[start + 7] = 0;
        for (int row = 0; row < lists; row++)
        {
            float from = least.Y + (size.Y * row / lists) - (size.Y * Slack);
            float to = least.Y + (size.Y * (row + 1) / lists) + (size.Y * Slack);
            AddList(start, start + HeaderWords + row, curves, contours, from, to, true);
        }

        for (int column = 0; column < lists; column++)
        {
            float from = least.X + (size.X * column / lists) - (size.X * Slack);
            float to = least.X + (size.X * (column + 1) / lists) + (size.X * Slack);
            AddList(start, start + HeaderWords + lists + column, curves, contours, from, to, false);
        }

        Count++;
        return start;
    }

    // Whether a curve is among those of a list, as one that crosses many rows is in each of theirs.
    private bool IsListed(int list, int count, int curve)
    {
        ReadOnlySpan<uint> asked = new ReadOnlySpan<uint>(_words, curve, CurveWords);
        for (int i = 0; i < count; i++)
        {
            ReadOnlySpan<uint> listed = new ReadOnlySpan<uint>(_words, list + (i * CurveWords), CurveWords);
            if (listed.SequenceEqual(asked))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The line that brings an open contour home, of no length for a closed one.</summary>
    private static Curve GetWayHome(ReadOnlySpan<Curve> curves, in Contour contour)
    {
        return Curve.Line(curves[contour.First + contour.Count - 1].End, curves[contour.First].Start);
    }

    /// <summary>Writes the curves that cross a row (or column), by how far right (or down) they reach, the furthest first.</summary>
    private void AddList(int start, int listWord, ReadOnlySpan<Curve> curves, ReadOnlySpan<Contour> contours, float from, float to, bool isRow)
    {
        int count = 0;
        int all = curves.Length + contours.Length;
        for (int i = 0; i < all; i++)
        {
            Curve curve = GetCurve(curves, contours, i);
            float a = curve.Start.X;
            float b = curve.Control.X;
            float c = curve.End.X;
            float reach = MathF.Max(curve.Start.Y, MathF.Max(curve.Control.Y, curve.End.Y));
            if (isRow)
            {
                a = curve.Start.Y;
                b = curve.Control.Y;
                c = curve.End.Y;
                reach = MathF.Max(curve.Start.X, MathF.Max(curve.Control.X, curve.End.X));
            }

            // One that runs along the row never crosses the line through a pixel.
            if (a == b && b == c)
            {
                continue;
            }

            if (MathF.Min(a, MathF.Min(b, c)) > to || MathF.Max(a, MathF.Max(b, c)) < from)
            {
                continue;
            }

            if (count == _order.Length)
            {
                Array.Resize(ref _order, count * 2);
                Array.Resize(ref _reach, count * 2);
            }

            _order[count] = i;
            _reach[count] = -reach;
            count++;
        }

        int at = _wordCount - start;
        if (count > MostCurves || at + (count * CurveWords) > MostWords)
        {
            throw new InvalidDataException("An outline has more curves than can be drawn: " + curves.Length + ".");
        }

        Array.Sort(_reach, _order, 0, count);
        Grow(count * CurveWords);
        _words[listWord] = (uint)count | ((uint)at << CountBits);
        for (int i = 0; i < count; i++)
        {
            Curve curve = GetCurve(curves, contours, _order[i]);
            WriteNumber(_wordCount, curve.Start.X);
            WriteNumber(_wordCount + 1, curve.Start.Y);
            WriteNumber(_wordCount + 2, curve.Control.X);
            WriteNumber(_wordCount + 3, curve.Control.Y);
            WriteNumber(_wordCount + 4, curve.End.X);
            WriteNumber(_wordCount + 5, curve.End.Y);
            _wordCount += CurveWords;
        }
    }

    private static Curve GetCurve(ReadOnlySpan<Curve> curves, ReadOnlySpan<Contour> contours, int index)
    {
        if (index < curves.Length)
        {
            return curves[index];
        }

        return GetWayHome(curves, contours[index - curves.Length]);
    }

    private void Grow(int words)
    {
        int needed = _wordCount + words;
        if (needed > _words.Length)
        {
            Array.Resize(ref _words, Math.Max(needed, _words.Length * 2));
        }
    }

    private float ReadNumber(int word)
    {
        return BitConverter.UInt32BitsToSingle(_words[word]);
    }

    private void WriteNumber(int word, float number)
    {
        _words[word] = BitConverter.SingleToUInt32Bits(number);
    }
}
