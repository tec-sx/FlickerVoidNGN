using System.Xml.Linq;

namespace FlickerVoid.Architecture.Tests.Layers;

/// <summary>The projects the solutions list and the projects each one references, by their paths from the repository's root.</summary>
public sealed class ProjectGraph
{
    private static readonly IReadOnlyList<string> None = [];

    private readonly List<string> _projects = [];
    private readonly Dictionary<string, List<string>> _references = [];

    public IReadOnlyList<string> Projects => _projects;

    /// <summary>
    /// Reads the projects of the solutions and the references written in each project file. References that imported
    /// files add, and references that need an MSBuild property to resolve, are not read; the latter are refused.
    /// </summary>
    public static ProjectGraph Read(string root, IEnumerable<string> solutions)
    {
        string fullRoot = Path.GetFullPath(root);
        ProjectGraph graph = new();
        foreach (string solution in solutions)
        {
            string solutionPath = Path.Combine(fullRoot, solution);
            string solutionFolder = Path.GetDirectoryName(solutionPath)!;
            XDocument document = XDocument.Load(solutionPath);
            foreach (XElement element in document.Descendants("Project"))
            {
                string? path = (string?)element.Attribute("Path");
                if (path == null)
                {
                    continue;
                }

                string project = ToRootPath(fullRoot, solutionFolder, path);
                List<string> references = ReadReferences(fullRoot, project);
                graph.Add(project, references);
            }
        }

        return graph;
    }

    /// <summary>Adds a project with its references, once; a project added again keeps its first references.</summary>
    public void Add(string project, IEnumerable<string> references)
    {
        if (_references.ContainsKey(project))
        {
            return;
        }

        _projects.Add(project);
        _references[project] = [.. references];
    }

    public void AddReference(string project, string reference)
    {
        if (!_references.TryGetValue(project, out List<string>? references))
        {
            references = [];
            _projects.Add(project);
            _references[project] = references;
        }

        references.Add(reference);
    }

    public IReadOnlyList<string> GetReferences(string project)
    {
        if (_references.TryGetValue(project, out List<string>? references))
        {
            return references;
        }

        return None;
    }

    private static List<string> ReadReferences(string root, string project)
    {
        string projectPath = Path.Combine(root, project);
        string projectFolder = Path.GetDirectoryName(projectPath)!;
        XDocument document = XDocument.Load(projectPath);
        List<string> references = [];
        foreach (XElement element in document.Descendants())
        {
            if (element.Name.LocalName != "ProjectReference")
            {
                continue;
            }

            string include = (string?)element.Attribute("Include") ?? string.Empty;
            if (include.Contains("$(", StringComparison.Ordinal))
            {
                throw new InvalidDataException($"{project} references {include}, which needs MSBuild to resolve; write the path relative to the project.");
            }

            string reference = ToRootPath(root, projectFolder, include);
            references.Add(reference);
        }

        return references;
    }

    private static string ToRootPath(string root, string folder, string path)
    {
        string portable = path.Replace('\\', '/');
        string combined = Path.Combine(folder, portable);
        string full = Path.GetFullPath(combined);
        string relative = Path.GetRelativePath(root, full);
        return relative.Replace('\\', '/');
    }
}
