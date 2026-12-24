using System;
using System.Collections.Generic;

namespace Straylight.Framework.Painting.Fonts;

/// <summary>
/// How much closer or further two glyphs stand than their widths say, in the font's units: the pair adjustments of its kerning
/// feature (GPOS), or its older table (kern). Read from the file at each question, which only laying a text out asks.
/// </summary>
internal sealed class KerningTable
{
    private const uint KernFeature = 0x6B65726E;
    private const int PairAdjustment = 2;
    private const int Extension = 9;
    private const int AdvanceBit = 4;

    private readonly FontData _kern;
    private readonly int _kernPairs;

    /// <summary>The pair tables of each lookup, one lookup after another; a lookup ends with an empty one.</summary>
    private readonly List<FontData> _tables = new List<FontData>();

    public KerningTable(FontData positions, FontData kern)
    {
        if (!positions.IsEmpty)
        {
            ReadLookups(positions);
        }

        if (_tables.Count == 0 && !kern.IsEmpty && kern.UShort(0) == 0 && kern.UShort(2) > 0)
        {
            // The first subtable alone, when it holds sorted pairs across the line.
            int coverage = kern.UShort(8);
            if (coverage >> 8 == 0 && (coverage & 7) == 1)
            {
                _kernPairs = kern.UShort(10);
                _kern = kern.From(18);
            }
        }
    }

    public int Find(int left, int right)
    {
        if (_kernPairs > 0)
        {
            return FindPair(left, right);
        }

        int sum = 0;
        bool found = false;
        for (int i = 0; i < _tables.Count; i++)
        {
            FontData table = _tables[i];
            if (table.IsEmpty)
            {
                found = false;
                continue;
            }

            int adjustment;
            if (!found && TryFind(table, left, right, out adjustment))
            {
                sum += adjustment;
                found = true;
            }
        }

        return sum;
    }

    /// <summary>A glyph's place in a coverage table, or -1.</summary>
    private static int FindCovered(FontData coverage, int glyph)
    {
        int format = coverage.UShort(0);
        int low = 0;
        int high = coverage.UShort(2) - 1;
        while (low <= high)
        {
            int middle = (low + high) / 2;
            if (format == 1)
            {
                int covered = coverage.UShort(4 + (middle * 2));
                if (covered == glyph)
                {
                    return middle;
                }

                if (covered < glyph)
                {
                    low = middle + 1;
                }
                else
                {
                    high = middle - 1;
                }

                continue;
            }

            int range = 4 + (middle * 6);
            int first = coverage.UShort(range);
            int last = coverage.UShort(range + 2);
            if (glyph < first)
            {
                high = middle - 1;
            }
            else if (glyph > last)
            {
                low = middle + 1;
            }
            else
            {
                return coverage.UShort(range + 4) + glyph - first;
            }
        }

        return -1;
    }

    private static int FindClass(FontData classes, int glyph)
    {
        if (classes.UShort(0) == 1)
        {
            int index = glyph - classes.UShort(2);
            if (index >= 0 && index < classes.UShort(4))
            {
                return classes.UShort(6 + (index * 2));
            }

            return 0;
        }

        int low = 0;
        int high = classes.UShort(2) - 1;
        while (low <= high)
        {
            int middle = (low + high) / 2;
            int range = 4 + (middle * 6);
            if (glyph < classes.UShort(range))
            {
                high = middle - 1;
            }
            else if (glyph > classes.UShort(range + 2))
            {
                low = middle + 1;
            }
            else
            {
                return classes.UShort(range + 4);
            }
        }

        return 0;
    }

    private static bool TryFind(FontData table, int left, int right, out int adjustment)
    {
        adjustment = 0;
        int covered = FindCovered(table.From(table.UShort(2)), left);
        if (covered < 0)
        {
            return false;
        }

        int firstFormat = table.UShort(4);
        int secondFormat = table.UShort(6);
        int valueSize = (int)(uint.PopCount((uint)firstFormat) + uint.PopCount((uint)secondFormat)) * 2;
        int advanceAt = (int)uint.PopCount((uint)firstFormat & (AdvanceBit - 1)) * 2;
        bool hasAdvance = (firstFormat & AdvanceBit) != 0;
        if (table.UShort(0) == 1)
        {
            FontData pairs = table.From(table.UShort(10 + (covered * 2)));
            int size = 2 + valueSize;
            int low = 0;
            int high = pairs.UShort(0) - 1;
            while (low <= high)
            {
                int middle = (low + high) / 2;
                int pair = 2 + (middle * size);
                int second = pairs.UShort(pair);
                if (second < right)
                {
                    low = middle + 1;
                }
                else if (second > right)
                {
                    high = middle - 1;
                }
                else
                {
                    if (hasAdvance)
                    {
                        adjustment = pairs.Short(pair + 2 + advanceAt);
                    }

                    return true;
                }
            }

            return false;
        }

        int leftClass = FindClass(table.From(table.UShort(8)), left);
        int rightClass = FindClass(table.From(table.UShort(10)), right);
        int rightClasses = table.UShort(14);
        if (hasAdvance)
        {
            adjustment = table.Short(16 + (((leftClass * rightClasses) + rightClass) * valueSize) + advanceAt);
        }

        return true;
    }

    private int FindPair(int left, int right)
    {
        uint wanted = ((uint)left << 16) | (uint)right;
        int low = 0;
        int high = _kernPairs - 1;
        while (low <= high)
        {
            int middle = (low + high) / 2;
            uint pair = _kern.UInt(middle * 6);
            if (pair == wanted)
            {
                return _kern.Short((middle * 6) + 4);
            }

            if (pair < wanted)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return 0;
    }

    private void ReadLookups(FontData positions)
    {
        FontData features = positions.From(positions.UShort(6));
        FontData lookups = positions.From(positions.UShort(8));
        List<int> taken = new List<int>();
        int featureCount = features.UShort(0);
        for (int i = 0; i < featureCount; i++)
        {
            int record = 2 + (i * 6);
            if (features.UInt(record) != KernFeature)
            {
                continue;
            }

            FontData feature = features.From(features.UShort(record + 4));
            int count = feature.UShort(2);
            for (int index = 0; index < count; index++)
            {
                int lookup = feature.UShort(4 + (index * 2));
                if (!taken.Contains(lookup))
                {
                    taken.Add(lookup);
                }
            }
        }

        taken.Sort();
        for (int i = 0; i < taken.Count; i++)
        {
            ReadLookup(lookups.From(lookups.UShort(2 + (taken[i] * 2))));
        }
    }

    private void ReadLookup(FontData lookup)
    {
        int type = lookup.UShort(0);
        int count = lookup.UShort(4);
        for (int i = 0; i < count; i++)
        {
            FontData table = lookup.From(lookup.UShort(6 + (i * 2)));
            int kind = type;
            if (type == Extension)
            {
                kind = table.UShort(2);
                table = table.From((int)table.UInt(4));
            }

            if (kind == PairAdjustment)
            {
                _tables.Add(table);
            }
        }

        _tables.Add(default);
    }
}
