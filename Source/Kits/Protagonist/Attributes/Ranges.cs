using System.Globalization;
using System.Numerics;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Attributes;

/// <summary>Cuts a definition's number to its range, telling the one outside it.</summary>
public static class Ranges
{
    public static void Cut<T>(DefinitionLibrary library, Definition definition, string field, ref T value, T least, T most) where T : struct, INumber<T>
    {
        T cut = T.Clamp(value, least, most);
        if (cut == value)
        {
            return;
        }

        string given = value.ToString(null, CultureInfo.InvariantCulture);
        string used = cut.ToString(null, CultureInfo.InvariantCulture);
        library.Tell(definition, "its " + field + ", " + given + ", is out of range, so " + used + " is used.");
        value = cut;
    }
}
