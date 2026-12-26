using System.Collections.Generic;

namespace Straylight.Framework.Elements.Styles;

/// <summary>A style's file as read: the files it uses, its variables and its rules in the order written.</summary>
public sealed class StyleSheet
{
    public readonly string Path;

    /// <summary>The files read before this one, <c>use "Colors.slstyle";</c>.</summary>
    public readonly List<StyleDeclaration> Uses = new List<StyleDeclaration>();

    public readonly List<StyleFont> Fonts = new List<StyleFont>();

    /// <summary>The files of icons it brings, <c>icons "Icons.slicons";</c>.</summary>
    public readonly List<StyleDeclaration> Icons = new List<StyleDeclaration>();

    public readonly List<StyleDeclaration> Variables = new List<StyleDeclaration>();
    public readonly List<StyleRule> Rules = new List<StyleRule>();

    public StyleSheet(string path)
    {
        Path = path;
    }
}
