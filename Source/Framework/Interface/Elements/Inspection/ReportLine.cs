namespace Straylight.Framework.Elements.Inspection;

/// <summary>Something a file says of an element: a style's property, or an attribute and what its model says it is now.</summary>
public readonly struct ReportLine
{
    public readonly string Name;
    public readonly string Value;
    public readonly string Path;
    public readonly int Line;

    /// <summary>Whether something with a later word says otherwise.</summary>
    public readonly bool IsOverruled;

    internal ReportLine(string name, string value, string path, int line, bool isOverruled)
    {
        Name = name;
        Value = value;
        Path = path;
        Line = line;
        IsOverruled = isOverruled;
    }
}
