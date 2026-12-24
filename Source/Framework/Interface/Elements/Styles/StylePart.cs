using System.Collections.Generic;

namespace Straylight.Framework.Elements.Styles;

/// <summary>One step of a rule's way to an element: its tag, the classes it wears and the states it is in.</summary>
public sealed class StylePart
{
    /// <summary>The tag it has to be, or null for any.</summary>
    public string? Element;

    public readonly List<string> Classes = new List<string>();
    public ElementStates States;

    public StylePart Copy()
    {
        StylePart copy = new StylePart();
        copy.Element = Element;
        copy.States = States;
        copy.Classes.AddRange(Classes);
        return copy;
    }
}
