using System;
using System.Text;

namespace Straylight.Framework.Elements.Styles;

/// <summary>What a style calls the states an element can be in, after a colon.</summary>
internal static class StateNames
{
    // In the order of their bits.
    private static readonly string[] s_names = new string[] { "hover", "focus", "focus-within", "pressed", "checked", "disabled", "new", "writing" };

    /// <summary>The state a word names, or none.</summary>
    public static ElementStates Find(string name)
    {
        int bit = Array.IndexOf(s_names, name);
        if (bit < 0)
        {
            return ElementStates.None;
        }

        return (ElementStates)(1u << bit);
    }

    /// <summary>Writes states the way a style asks for them, <c>:hover:pressed</c>.</summary>
    public static void Write(ElementStates states, StringBuilder text)
    {
        for (int i = 0; i < s_names.Length; i++)
        {
            if ((states & (ElementStates)(1u << i)) != 0)
            {
                text.Append(':');
                text.Append(s_names[i]);
            }
        }
    }
}
