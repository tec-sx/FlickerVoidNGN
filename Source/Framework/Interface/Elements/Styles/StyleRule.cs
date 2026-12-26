using System.Collections.Generic;

namespace Straylight.Framework.Elements.Styles;

/// <summary>What a style's file says of the elements at the end of a way through the tree, the outermost step first.</summary>
public sealed class StyleRule
{
    public readonly string Path;
    public readonly int Line;
    public readonly StylePart[] Way;
    public readonly List<StyleDeclaration> Declarations;

    public StyleRule(string path, int line, StylePart[] way, List<StyleDeclaration> declarations)
    {
        Path = path;
        Line = line;
        Way = way;
        Declarations = declarations;
    }
}
