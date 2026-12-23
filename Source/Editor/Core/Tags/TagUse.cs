namespace Straylight.Editor.Core.Tags;

/// <summary>A place in the project's files that holds a tag: the file, where in it (<c>Bell › trigger › kind</c>) and the tag there.</summary>
public sealed class TagUse
{
    public TagUse(string path, string where, string tag)
    {
        Path = path;
        Where = where;
        Tag = tag;
    }

    public string Path { get; }

    public string Where { get; }

    public string Tag { get; }
}
