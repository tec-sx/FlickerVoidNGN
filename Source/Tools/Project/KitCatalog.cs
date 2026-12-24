namespace Straylight.Tools.Project;

/// <summary>The kits of an engine folder, each <c>Source/Kits/&lt;Group&gt;/&lt;Name&gt;/Straylight.Kits.&lt;Name&gt;.csproj</c>, found by name.</summary>
public sealed class KitCatalog
{
    public const string Prefix = "Straylight.Kits.";

    private const string ProjectType = ".csproj";

    public readonly string Engine;

    private readonly SortedDictionary<string, string> _folders = new SortedDictionary<string, string>(StringComparer.Ordinal);

    public KitCatalog(string engine)
    {
        Engine = Path.GetFullPath(engine);
        string kits = Path.Combine(Engine, "Source", "Kits");
        foreach (string project in Directory.EnumerateFiles(kits, Prefix + "*" + ProjectType, SearchOption.AllDirectories))
        {
            string file = Path.GetFileName(project);
            string name = file.Substring(Prefix.Length, file.Length - Prefix.Length - ProjectType.Length);
            _folders[name] = Path.GetDirectoryName(project)!;
        }
    }

    public IReadOnlyCollection<string> Names
    {
        get
        {
            return _folders.Keys;
        }
    }

    public string? FindFolder(string kit)
    {
        string? folder;
        _folders.TryGetValue(kit, out folder);
        return folder;
    }
}
