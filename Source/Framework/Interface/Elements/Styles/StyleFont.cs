namespace Straylight.Framework.Elements.Styles;

/// <summary>A font a style's file brings, <c>font Rajdhani 600 "Fonts/Rajdhani-SemiBold.ttf";</c>.</summary>
public sealed class StyleFont
{
    public readonly StyleDeclaration Declaration;
    public readonly string Family;
    public readonly int Weight;
    public readonly string File;

    public StyleFont(StyleDeclaration declaration, string family, int weight, string file)
    {
        Declaration = declaration;
        Family = family;
        Weight = weight;
        File = file;
    }
}
