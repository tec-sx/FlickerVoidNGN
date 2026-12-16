using System.Collections.Generic;

namespace Straylight.Editor.Assets.References;

/// <summary>What a content file names: the content files and the tags, and, for a definition, the id other content names it by.</summary>
public sealed class NamedContent
{
    public static readonly NamedContent Empty = new NamedContent(null, new List<ContentName>(), new List<ContentName>());

    public NamedContent(string? id, IReadOnlyList<ContentName> files, IReadOnlyList<ContentName> tags)
    {
        Id = id;
        Files = files;
        Tags = tags;
    }

    public string? Id { get; }

    public IReadOnlyList<ContentName> Files { get; }

    public IReadOnlyList<ContentName> Tags { get; }
}
