namespace FlickerVoid.EngineLegacy.Runtime.Content;

/// <summary>What a content file names: the content files and the tags, and, for a data asset, the id other content names it by.</summary>
public sealed record NamedContent(string? Id, IReadOnlyList<ContentName> Files, IReadOnlyList<ContentName> Tags)
{
    public static NamedContent Empty { get; } = new(null, [], []);
}
