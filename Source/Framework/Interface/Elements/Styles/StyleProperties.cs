namespace Straylight.Framework.Elements.Styles;

/// <summary>The properties by their names in a style's file.</summary>
public static class StyleProperties
{
    private static readonly string[] s_names = MakeNames();

    /// <summary>The property of a name, or <see cref="StylePropertyType.None"/>.</summary>
    public static StylePropertyType Find(string name)
    {
        for (int i = 1; i < s_names.Length; i++)
        {
            if (s_names[i] == name)
            {
                return (StylePropertyType)i;
            }
        }

        return StylePropertyType.None;
    }

    public static string GetName(StylePropertyType property)
    {
        return s_names[(int)property];
    }

    /// <summary>Whether a property is true or false.</summary>
    public static bool IsSwitch(StylePropertyType property)
    {
        switch (property)
        {
            case StylePropertyType.Visible:
            case StylePropertyType.Hidden:
            case StylePropertyType.Clip:
            case StylePropertyType.Underline:
            case StylePropertyType.Strike:
            case StylePropertyType.Wrap:
            case StylePropertyType.Trim:
                return true;
            default:
                return false;
        }
    }

    /// <summary>Whether a property says only how an element is drawn, which moves nothing around it.</summary>
    public static bool IsLook(StylePropertyType property)
    {
        return (property >= StylePropertyType.X && property <= StylePropertyType.Transition) || property == StylePropertyType.Color;
    }

    private static string[] MakeNames()
    {
        string[] names = new string[(int)StylePropertyType.Count];
        names[(int)StylePropertyType.None] = string.Empty;
        names[(int)StylePropertyType.Layout] = "layout";
        names[(int)StylePropertyType.Width] = "width";
        names[(int)StylePropertyType.Height] = "height";
        names[(int)StylePropertyType.Size] = "size";
        names[(int)StylePropertyType.MinWidth] = "min-width";
        names[(int)StylePropertyType.MaxWidth] = "max-width";
        names[(int)StylePropertyType.MinHeight] = "min-height";
        names[(int)StylePropertyType.MaxHeight] = "max-height";
        names[(int)StylePropertyType.Margin] = "margin";
        names[(int)StylePropertyType.Padding] = "padding";
        names[(int)StylePropertyType.Gap] = "gap";
        names[(int)StylePropertyType.Align] = "align";
        names[(int)StylePropertyType.Items] = "items";
        names[(int)StylePropertyType.Justify] = "justify";
        names[(int)StylePropertyType.Columns] = "columns";
        names[(int)StylePropertyType.Rows] = "rows";
        names[(int)StylePropertyType.Column] = "column";
        names[(int)StylePropertyType.Row] = "row";
        names[(int)StylePropertyType.ColumnSpan] = "column-span";
        names[(int)StylePropertyType.RowSpan] = "row-span";
        names[(int)StylePropertyType.Visible] = "visible";
        names[(int)StylePropertyType.Hidden] = "hidden";
        names[(int)StylePropertyType.X] = "x";
        names[(int)StylePropertyType.Y] = "y";
        names[(int)StylePropertyType.Scale] = "scale";
        names[(int)StylePropertyType.Turn] = "turn";
        names[(int)StylePropertyType.Origin] = "origin";
        names[(int)StylePropertyType.Opacity] = "opacity";
        names[(int)StylePropertyType.Clip] = "clip";
        names[(int)StylePropertyType.Hits] = "hits";
        names[(int)StylePropertyType.Fill] = "fill";
        names[(int)StylePropertyType.Line] = "line";
        names[(int)StylePropertyType.LineEnds] = "line-ends";
        names[(int)StylePropertyType.LineJoins] = "line-joins";
        names[(int)StylePropertyType.Corners] = "corners";
        names[(int)StylePropertyType.Glow] = "glow";
        names[(int)StylePropertyType.Sweep] = "sweep";
        names[(int)StylePropertyType.Segments] = "segments";
        names[(int)StylePropertyType.Reveal] = "reveal";
        names[(int)StylePropertyType.Glitch] = "glitch";
        names[(int)StylePropertyType.Ripple] = "ripple";
        names[(int)StylePropertyType.Fit] = "fit";
        names[(int)StylePropertyType.Transition] = "transition";
        names[(int)StylePropertyType.Color] = "color";
        names[(int)StylePropertyType.Font] = "font";
        names[(int)StylePropertyType.FontSize] = "font-size";
        names[(int)StylePropertyType.FontWeight] = "font-weight";
        names[(int)StylePropertyType.LetterSpacing] = "letter-spacing";
        names[(int)StylePropertyType.LineHeight] = "line-height";
        names[(int)StylePropertyType.TextAlign] = "text-align";
        names[(int)StylePropertyType.Underline] = "underline";
        names[(int)StylePropertyType.Strike] = "strike";
        names[(int)StylePropertyType.Wrap] = "wrap";
        names[(int)StylePropertyType.Trim] = "trim";
        return names;
    }
}
