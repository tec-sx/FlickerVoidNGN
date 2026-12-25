using System.Xml.Linq;

namespace Straylight.Tools.Project;

/// <summary>One level of an engine folder, its kits or its extensions, found by name: <c>Source/Kits/&lt;Group&gt;/&lt;Name&gt;/Straylight.Kits.&lt;Name&gt;.csproj</c>.</summary>
public sealed class ProjectCatalog
{
    public const string Kits = "Kits";
    public const string Extensions = "Extensions";

    private const string ProjectType = ".csproj";

    public readonly string Engine;

    /// <summary>What the level's projects are named by: <c>Straylight.Kits.</c></summary>
    public readonly string Prefix;

    private readonly SortedDictionary<string, string> _folders = new SortedDictionary<string, string>(StringComparer.Ordinal);

    public ProjectCatalog(string engine, string level)
    {
        Engine = Path.GetFullPath(engine);
        Prefix = "Straylight." + level + ".";
        string folder = Path.Combine(Engine, "Source", level);
        foreach (string project in Directory.EnumerateFiles(folder, Prefix + "*" + ProjectType, SearchOption.AllDirectories))
        {
            string name = Path.GetFileNameWithoutExtension(project).Substring(Prefix.Length);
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

    public string? FindFolder(string name)
    {
        string? folder;
        _folders.TryGetValue(name, out folder);
        return folder;
    }

    /// <summary>The names in the catalog <paramref name="other"/> of the projects that the project of this name references.</summary>
    public List<string> FindUses(string name, ProjectCatalog other)
    {
        string project = Path.Combine(_folders[name], Prefix + name + ProjectType);
        XDocument document = XDocument.Load(project);
        List<string> uses = new List<string>();
        foreach (XElement reference in document.Descendants("ProjectReference"))
        {
            string path = (string)reference.Attribute("Include")!;
            string used = Path.GetFileNameWithoutExtension(path.Replace('\\', '/'));
            if (used.StartsWith(other.Prefix, StringComparison.Ordinal))
            {
                uses.Add(used.Substring(other.Prefix.Length));
            }
        }

        return uses;
    }
}
