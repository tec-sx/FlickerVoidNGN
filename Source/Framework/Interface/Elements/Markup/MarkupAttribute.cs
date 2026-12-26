namespace Straylight.Framework.Elements.Markup;

/// <summary>A name and its value as an element's tag has them.</summary>
public sealed class MarkupAttribute
{
    public readonly string Path;
    public readonly string Name;
    public readonly string Value;
    public readonly int Line;
    public readonly int Column;

    public MarkupAttribute(string path, string name, string value, int line, int column)
    {
        Path = path;
        Name = name;
        Value = value;
        Line = line;
        Column = column;
    }
}
