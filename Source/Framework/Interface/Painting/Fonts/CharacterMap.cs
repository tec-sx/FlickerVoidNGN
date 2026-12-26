using System;

namespace Straylight.Framework.Painting.Fonts;

/// <summary>Which glyph of a font draws a character, in pages of 256 characters, made only where the font has any.</summary>
internal sealed class CharacterMap
{
    private const int LastCharacter = 0x10FFFF;

    private readonly ushort[]?[] _pages = new ushort[]?[(LastCharacter + 1) >> 8];

    /// <summary>Reads the font's widest map of Unicode's characters.</summary>
    public CharacterMap(FontData table)
    {
        int best = 0;
        int bestRank = 0;
        int count = table.UShort(2);
        for (int i = 0; i < count; i++)
        {
            int record = 4 + (i * 8);
            int platform = table.UShort(record);
            int encoding = table.UShort(record + 2);
            int offset = (int)table.UInt(record + 4);
            int format = table.UShort(offset);
            bool isUnicode = platform == 0 || (platform == 3 && (encoding == 1 || encoding == 10));
            int rank = 0;
            if (isUnicode && format == 12)
            {
                rank = 2;
            }
            else if (isUnicode && format == 4)
            {
                rank = 1;
            }

            if (rank > bestRank)
            {
                best = offset;
                bestRank = rank;
            }
        }

        if (bestRank == 2)
        {
            ReadGroups(table.From(best));
        }
        else if (bestRank == 1)
        {
            ReadSegments(table.From(best));
        }
    }

    /// <summary>The character's glyph, or 0, the font's sign for a missing one.</summary>
    public int Find(int character)
    {
        if ((uint)character > LastCharacter)
        {
            return 0;
        }

        ushort[]? page = _pages[character >> 8];
        if (page is null)
        {
            return 0;
        }

        return page[character & 255];
    }

    private void Set(int character, int glyph)
    {
        if (glyph == 0 || (uint)character > LastCharacter)
        {
            return;
        }

        ushort[]? page = _pages[character >> 8];
        if (page is null)
        {
            page = new ushort[256];
            _pages[character >> 8] = page;
        }

        page[character & 255] = (ushort)glyph;
    }

    private void ReadGroups(FontData map)
    {
        int count = (int)map.UInt(12);
        for (int i = 0; i < count; i++)
        {
            int group = 16 + (i * 12);
            int first = (int)map.UInt(group);
            int last = Math.Min((int)map.UInt(group + 4), LastCharacter);
            int glyph = (int)map.UInt(group + 8);
            for (int character = first; character <= last; character++)
            {
                Set(character, glyph + character - first);
            }
        }
    }

    private void ReadSegments(FontData map)
    {
        int doubled = map.UShort(6);
        int ends = 14;
        int starts = ends + doubled + 2;
        int deltas = starts + doubled;
        int ranges = deltas + doubled;
        for (int segment = 0; segment < doubled; segment += 2)
        {
            int last = map.UShort(ends + segment);
            int first = map.UShort(starts + segment);
            int delta = map.UShort(deltas + segment);
            int range = map.UShort(ranges + segment);
            for (int character = first; character <= last && character < 0xFFFF; character++)
            {
                int glyph = character;
                if (range != 0)
                {
                    glyph = map.UShort(ranges + segment + range + ((character - first) * 2));
                    if (glyph == 0)
                    {
                        continue;
                    }
                }

                Set(character, (glyph + delta) & 0xFFFF);
            }
        }
    }
}
