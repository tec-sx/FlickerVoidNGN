using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Straylight.Editor.Assets.References;
using Straylight.Editor.Core.Tags;

namespace Straylight.Editor.Assets.Tags;

/// <summary>
/// The project's tags: those declared in <see cref="FileName"/> at the content's root (tags added in the picker before anything
/// uses them), the ids of its definitions and those the content holds. A rename or removal rewrites every file of the project that
/// holds the tag, and one that is a definition's id is not removed while the definition is there; the engine's own content is left alone.
/// </summary>
public sealed class ProjectTags(UnsavedContent content, Func<string?> busy) : ITagFiles
{
    public const string FileName = "Tags.sltags";

    /// <summary>The engine's own content in a built folder, which no rename touches.</summary>
    private const string EngineFolder = "Engine";

    private TagCatalog? _catalog;

    /// <summary>Raised with the content paths a rename or removal rewrote, so whatever shows them opens them again.</summary>
    public event Action<IReadOnlyList<string>>? Rewritten;

    /// <summary>Fills the catalog, makes this its files and keeps the declared tags in step with it.</summary>
    public void Load(TagCatalog catalog)
    {
        _catalog = catalog;
        catalog.Load(ReadDeclared());
        catalog.Files = this;
        catalog.SetUses(CountUses());
        catalog.Changed += SaveDeclared;
        SaveDeclared();
    }

    /// <summary>How many times the project's files hold each tag.</summary>
    public IReadOnlyDictionary<string, int> CountUses()
    {
        ContentTags tags = CreateTags();
        Dictionary<string, int> uses = new(StringComparer.OrdinalIgnoreCase);
        foreach (string path in FindFiles())
        {
            byte[] json = content.Read(path);
            foreach (string tag in tags.Find(json))
            {
                uses[tag] = uses.GetValueOrDefault(tag) + 1;
            }
        }

        return uses;
    }

    /// <summary>Every place in the project's files that holds the tag or one below it: the file, then where in it.</summary>
    public IReadOnlyList<TagUse> FindUses(string name)
    {
        List<TagUse> uses = new List<TagUse>();
        ContentTags tags = CreateTags();
        foreach (string path in FindFiles())
        {
            byte[] json = content.Read(path);
            NamedContent named = ContentNames.Read(path, json);
            if (named.Id is not null && IsAtOrBelow(named.Id, name))
            {
                TagUse use = new TagUse(path, "its id", named.Id);
                uses.Add(use);
            }

            for (int i = 0; i < named.Tags.Count; i++)
            {
                ContentName word = named.Tags[i];
                if (IsAtOrBelow(word.Value, name) && (tags.IsKnown(word.Value) || IsUnderTagKey(word.Where)))
                {
                    TagUse use = new TagUse(path, word.Where, word.Value);
                    uses.Add(use);
                }
            }
        }

        return uses;
    }

    public bool Rename(string name, string to, out string? why)
    {
        ContentTags tags = CreateTags();
        return Rewrite(path => tags.Rename(content.Read(path), name, to), out why);
    }

    public bool Remove(string name, out string? why)
    {
        foreach (string path in FindFiles())
        {
            string? id = ReadId(path);
            if (id is not null && IsAtOrBelow(id, name))
            {
                why = id + " is what " + path + " is named by: delete that file first.";
                return false;
            }
        }

        ContentTags tags = CreateTags();
        return Rewrite(path => tags.Remove(content.Read(path), name), out why);
    }

    private bool Rewrite(Func<string, byte[]?> change, out string? why)
    {
        why = busy();
        if (why is not null)
        {
            return false;
        }

        List<(string Path, byte[] Json)> changed = [];
        foreach (string path in FindFiles())
        {
            if (change(path) is { } json)
            {
                changed.Add((path, json));
            }
        }

        foreach ((string path, byte[] json) in changed)
        {
            content.Write(path, json);
        }

        string[] paths = [.. changed.Select(file => file.Path)];
        Rewritten?.Invoke(paths);
        return true;
    }

    /// <summary>The project's content files that may hold tags, as content paths; the engine's folder and hidden folders are left out.</summary>
    private IEnumerable<string> FindFiles()
    {
        string root = content.RootDirectory;
        if (!Directory.Exists(root))
        {
            yield break;
        }

        foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            string path = Path.GetRelativePath(root, file).Replace('\\', '/');
            bool hidden = path.Split('/').Any(part => part.StartsWith('.'));
            bool engine = path.StartsWith(EngineFolder + "/", StringComparison.OrdinalIgnoreCase);
            string extension = Path.GetExtension(path);
            if (!hidden && !engine && path != FileName && ContentNames.IsOwnKind(extension))
            {
                yield return path;
            }
        }
    }

    /// <summary>What finds tags in a file, knowing the catalog's and the ids of the project's definitions.</summary>
    private ContentTags CreateTags()
    {
        HashSet<string> known = new HashSet<string>(StringComparer.Ordinal);
        if (_catalog is not null)
        {
            known.UnionWith(_catalog.Names);
        }

        foreach (string path in FindFiles())
        {
            string? id = ReadId(path);
            if (id is not null)
            {
                known.Add(id);
            }
        }

        return new ContentTags(known);
    }

    private string? ReadId(string path)
    {
        if (!path.EndsWith(ContentNames.DefinitionExtension, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        byte[] json = content.Read(path);
        NamedContent named = ContentNames.Read(path, json);
        return named.Id;
    }

    private static bool IsAtOrBelow(string tag, string name)
    {
        return tag == name || (tag.Length > name.Length && tag[name.Length] == '.' && tag.StartsWith(name, StringComparison.Ordinal));
    }

    private static bool IsUnderTagKey(string where)
    {
        string[] steps = where.Split(ContentNames.Separator);
        for (int i = 0; i < steps.Length; i++)
        {
            if (ContentTags.IsTagKey(steps[i]))
            {
                return true;
            }
        }

        return false;
    }

    private IReadOnlyList<string> ReadDeclared()
    {
        string fullPath = content.GetFullPath(FileName);
        if (!File.Exists(fullPath))
        {
            return [];
        }

        try
        {
            byte[] json = content.Read(FileName);
            JsonNode? file = JsonNode.Parse(json);
            if (file?["tags"] is JsonArray tags)
            {
                return [.. tags.Select(tag => tag?.GetValue<string>() ?? "").Where(tag => tag.Length > 0)];
            }
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or FormatException)
        {
            return [];
        }

        return [];
    }

    /// <summary>Writes the catalog's tags to the project's tags file when they differ from what it holds.</summary>
    private void SaveDeclared()
    {
        if (_catalog is null)
        {
            return;
        }

        JsonArray tags = [.. _catalog.Names.Select(name => JsonValue.Create(name))];
        JsonObject file = new() { ["tags"] = tags };
        string text = file.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + Environment.NewLine;
        byte[] json = Encoding.UTF8.GetBytes(text);
        string fullPath = content.GetFullPath(FileName);
        if (File.Exists(fullPath) && File.ReadAllBytes(fullPath).AsSpan().SequenceEqual(json))
        {
            return;
        }

        content.Write(FileName, json);
    }
}
