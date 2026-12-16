namespace Straylight.Editor.Assets.References;

/// <summary>A file or tag a file names, and where in it (<c>Innkeeper › dialogue</c>, <c>line 12</c>).</summary>
public readonly struct ContentName
{
    public ContentName(string value, string where)
    {
        Value = value;
        Where = where;
    }

    public string Value { get; }

    public string Where { get; }
}
