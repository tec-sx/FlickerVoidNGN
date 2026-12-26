using System;
using System.Collections.Generic;
using Straylight.Framework.Painting.Fonts;
using Straylight.Framework.Painting.Outlines;

namespace Straylight.Framework.Elements.Texts;

/// <summary>The fonts texts are written in, by their family and weight.</summary>
internal sealed class FontLibrary
{
    private readonly List<FontFace> _faces = new List<FontFace>();
    private readonly OutlineTable _outlines;

    public FontLibrary(OutlineTable outlines)
    {
        _outlines = outlines;
    }

    /// <summary>Counts the fonts added and taken away; texts are written again when it changes.</summary>
    public int Version { get; private set; }

    /// <summary>Adds a font under a name and a weight, in place of the one that had both.</summary>
    public void Add(string family, int weight, Font font)
    {
        FontFace face = new FontFace(family, weight, font, _outlines);
        Version++;
        for (int i = 0; i < _faces.Count; i++)
        {
            if (_faces[i].Weight == weight && IsNamed(_faces[i], family))
            {
                _faces[i] = face;
                return;
            }
        }

        _faces.Add(face);
    }

    /// <summary>The font of a family nearest to a weight; of the first family when there is none of that name, null when there is no font.</summary>
    public FontFace? Find(string? family, int weight)
    {
        FontFace? nearest = null;
        if (family != null)
        {
            nearest = FindNearest(family, weight);
        }

        if (nearest == null && _faces.Count > 0)
        {
            nearest = FindNearest(_faces[0].Family, weight);
        }

        return nearest;
    }

    /// <summary>Whether there is a font of a family.</summary>
    public bool Contains(string family)
    {
        return FindNearest(family, 400) != null;
    }

    /// <summary>The font that has a character, for one the text's own lacks; that one when none has it.</summary>
    public FontFace FindFor(int character, FontFace own)
    {
        for (int i = 0; i < _faces.Count; i++)
        {
            if (_faces[i].Font.FindGlyph(character) == 0)
            {
                continue;
            }

            FontFace? face = FindNearest(_faces[i].Family, own.Weight);
            if (face != null && face.Font.FindGlyph(character) != 0)
            {
                return face;
            }

            return _faces[i];
        }

        return own;
    }

    private FontFace? FindNearest(string family, int weight)
    {
        FontFace? nearest = null;
        for (int i = 0; i < _faces.Count; i++)
        {
            FontFace face = _faces[i];
            if (IsNamed(face, family) && (nearest == null || Math.Abs(face.Weight - weight) < Math.Abs(nearest.Weight - weight)))
            {
                nearest = face;
            }
        }

        return nearest;
    }

    private static bool IsNamed(FontFace face, string family)
    {
        return string.Equals(face.Family, family, StringComparison.OrdinalIgnoreCase);
    }
}
