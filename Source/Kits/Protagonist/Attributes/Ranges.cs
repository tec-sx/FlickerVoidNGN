using System;
using System.Globalization;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Attributes;

/// <summary>Cuts a definition's number to its range, telling the one outside it.</summary>
internal static class Ranges
{
    public static void Cut(DefinitionLibrary library, Definition definition, string field, ref float value, float least, float most)
    {
        float cut = Math.Clamp(value, least, most);
        if (cut == value)
        {
            return;
        }

        Tell(library, definition, field, value, cut);
        value = cut;
    }

    public static void Cut(DefinitionLibrary library, Definition definition, string field, ref int value, int least, int most)
    {
        int cut = Math.Clamp(value, least, most);
        if (cut == value)
        {
            return;
        }

        Tell(library, definition, field, value, cut);
        value = cut;
    }

    private static void Tell(DefinitionLibrary library, Definition definition, string field, float value, float cut)
    {
        string given = value.ToString(CultureInfo.InvariantCulture);
        string used = cut.ToString(CultureInfo.InvariantCulture);
        library.Tell(definition, "its " + field + ", " + given + ", is out of range, so " + used + " is used.");
    }
}
