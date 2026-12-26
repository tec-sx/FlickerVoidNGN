namespace Straylight.Framework.Elements.Styles;

/// <summary>A property and its value as a style's file writes them.</summary>
public sealed class StyleDeclaration
{
    public readonly string Path;
    public readonly string Name;
    public readonly string Value;
    public readonly int Line;
    public readonly int Column;

    public StyleDeclaration(string path, string name, string value, int line, int column)
    {
        Path = path;
        Name = name;
        Value = value;
        Line = line;
        Column = column;
    }
}
