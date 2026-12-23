namespace Straylight.Editor.Core.Tags;

/// <summary>Finds a tag in the project's files, and rewrites those that hold it when it is renamed or removed; false, with why, when it can't now.</summary>
public interface ITagFiles
{
    IReadOnlyList<TagUse> FindUses(string name);

    bool Rename(string name, string to, out string? why);

    bool Remove(string name, out string? why);
}
