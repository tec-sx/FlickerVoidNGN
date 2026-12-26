using System.Collections.Generic;
using System.Globalization;
using Straylight.Framework.Elements.Markup;

namespace Straylight.Framework.Elements.Styles;

/// <summary>Finds what a style's file says in vain: a rule for some elements before one that says the same thing otherwise for all of them.</summary>
internal static class StyleOrder
{
    /// <summary>Throws at the first declaration of a file's rules that can never show, as a later rule always has the last word over it.</summary>
    public static void Check(List<StyleRule> rules, List<StyleValue[]> values, int from)
    {
        for (int early = from; early < rules.Count; early++)
        {
            for (int late = early + 1; late < rules.Count; late++)
            {
                if (IsWider(rules[late].Way, rules[early].Way))
                {
                    CheckValues(rules[early], values[early], rules[late], values[late]);
                }
            }
        }
    }

    /// <summary>Whether nothing is left of what an earlier value says once a later one is said.</summary>
    public static bool Covers(in StyleValue late, in StyleValue early)
    {
        if (late.Property != early.Property)
        {
            return late.Property == StylePropertyType.Size && (early.Property == StylePropertyType.Width || early.Property == StylePropertyType.Height);
        }

        switch (late.Property)
        {
            case StylePropertyType.Line:
            case StylePropertyType.Glow:
                return (late.HasColor || !early.HasColor) && (late.HasNumbers || !early.HasNumbers);
            case StylePropertyType.Sweep:
                return late.Word != StyleEffectReader.Part;
            case StylePropertyType.Reveal:
            case StylePropertyType.Glitch:
                return late.HasNumbers || !early.HasNumbers;
            case StylePropertyType.Align:
            case StylePropertyType.Items:
                return (late.Word != 0 || early.Word == 0) && (late.SecondWord != 0 || early.SecondWord == 0);
            default:
                return true;
        }
    }

    private static void CheckValues(StyleRule early, StyleValue[] earlyValues, StyleRule late, StyleValue[] lateValues)
    {
        for (int i = 0; i < earlyValues.Length; i++)
        {
            for (int j = 0; j < lateValues.Length; j++)
            {
                if (Covers(lateValues[j], earlyValues[i]))
                {
                    StyleDeclaration declaration = early.Declarations[i];
                    string line = late.Declarations[j].Line.ToString(CultureInfo.InvariantCulture);
                    throw new MarkupException(declaration.Path, declaration.Line, declaration.Column, "this '" + declaration.Name + "' never shows: line " + line + " says it again for the same elements and more, and the last rule wins. Put this rule after that one.");
                }
            }
        }
    }

    // Whether a way leads to every element another leads to, and to more.
    private static bool IsWider(StylePart[] wide, StylePart[] narrow)
    {
        int last = narrow.Length - 1;
        if (wide.Length > narrow.Length || !Holds(narrow[last], wide[wide.Length - 1]))
        {
            return false;
        }

        // Each step around has its own among the other's, in the same order.
        int step = wide.Length - 2;
        for (int i = last - 1; i >= 0 && step >= 0; i--)
        {
            if (Holds(narrow[i], wide[step]))
            {
                step--;
            }
        }

        return step < 0 && !IsSame(wide, narrow);
    }

    // Whether what fits a step always fits another too.
    private static bool Holds(StylePart narrow, StylePart wide)
    {
        if ((wide.Element != null && wide.Element != narrow.Element) || (narrow.States & wide.States) != wide.States)
        {
            return false;
        }

        for (int i = 0; i < wide.Classes.Count; i++)
        {
            if (!narrow.Classes.Contains(wide.Classes[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsSame(StylePart[] left, StylePart[] right)
    {
        if (left.Length != right.Length)
        {
            return false;
        }

        for (int i = 0; i < left.Length; i++)
        {
            if (!Holds(left[i], right[i]) || !Holds(right[i], left[i]))
            {
                return false;
            }
        }

        return true;
    }
}
