using System.Xml.Linq;

namespace FlickerVoid.EditorLegacy.Persistence.Projects;

/// <summary>
/// The project's solution with the engine's projects its game builds, written beside it as <c>&lt;Name&gt;.Local.slnx</c> (kept out
/// of git) for Visual Studio, which only builds the projects of the open solution: with the engine's in it, building the game
/// builds the engine's changes too. The engine's projects are referenced where the engine is, never copied.
/// </summary>
public static class LocalSolution
{
    private const string EngineFolder = "/Engine/";

    /// <summary>Writes the local solution of <paramref name="solution"/> for the engine at <see cref="DotnetCli.Engine"/>; gives its path.</summary>
    public static string Write(string solution) => Write(solution, DotnetCli.Engine);

    /// <summary>
    /// Writes the local solution of <paramref name="solution"/> for the engine in <paramref name="engine"/>, unless it holds that
    /// already, and gives its path; an <c>.sln</c> solution is given back as it is.
    /// </summary>
    public static string Write(string solution, string engine)
    {
        if (!solution.EndsWith(".slnx", StringComparison.OrdinalIgnoreCase))
        {
            return solution;
        }

        string solutionPath = Path.GetFullPath(solution);
        string folder = Path.GetDirectoryName(solutionPath)!;
        string enginePath = Path.GetFullPath(engine);
        string engineFolder = Path.TrimEndingDirectorySeparator(enginePath) + Path.DirectorySeparatorChar;
        XDocument document = XDocument.Load(solution);
        List<string> listed = [];
        foreach (XElement project in document.Descendants("Project"))
        {
            string path = (string?)project.Attribute("Path") ?? "";
            string fullPath = Path.GetFullPath(path, folder);
            listed.Add(fullPath);
        }

        SortedSet<string> found = new(StringComparer.OrdinalIgnoreCase);
        foreach (string project in listed)
        {
            AddReferences(project, project, engineFolder, found);
        }

        found.ExceptWith(listed);
        XAttribute engineName = new("Name", EngineFolder);
        XElement engineProjects = new("Folder", engineName);
        foreach (string project in found)
        {
            if (!project.StartsWith(engineFolder, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string relative = Path.GetRelativePath(folder, project);
            string forward = relative.Replace('\\', '/');
            XAttribute path = new("Path", forward);
            engineProjects.Add(new XElement("Project", path));
        }

        if (engineProjects.HasElements)
        {
            document.Root!.AddFirst(engineProjects);
        }

        string name = Path.GetFileNameWithoutExtension(solution);
        string local = Path.Combine(folder, name + ".Local.slnx");
        XComment note = new($" Written by the FlickerVoid editor's Open in Visual Studio from {name}.slnx, with the engine's projects the game builds. Kept out of git. ");
        document.Root!.AddFirst(note);
        string text = document.ToString();
        if (File.Exists(local) && File.ReadAllText(local) == text)
        {
            return local;
        }

        File.WriteAllText(local, text);
        return local;
    }

    /// <summary>
    /// Adds the projects <paramref name="file"/> references, and theirs, to <paramref name="found"/>, following the files it imports;
    /// a reference is relative to <paramref name="project"/>'s folder, as MSBuild reads items, and an import to the file's.
    /// </summary>
    private static void AddReferences(string file, string project, string engine, SortedSet<string> found)
    {
        if (!File.Exists(file))
        {
            return;
        }

        XDocument document = XDocument.Load(file);
        string fileFolder = Path.GetDirectoryName(file)! + Path.DirectorySeparatorChar;
        string projectFolder = Path.GetDirectoryName(project)!;
        foreach (XElement element in document.Descendants())
        {
            string kind = element.Name.LocalName;
            if (kind == "ProjectReference")
            {
                string? reference = Expand((string?)element.Attribute("Include"), fileFolder, engine);
                if (reference is null)
                {
                    continue;
                }

                string referenced = Path.GetFullPath(reference, projectFolder);
                if (found.Add(referenced))
                {
                    AddReferences(referenced, referenced, engine, found);
                }
            }
            else if (kind == "Import")
            {
                string? import = Expand((string?)element.Attribute("Project"), fileFolder, engine);
                if (import is null)
                {
                    continue;
                }

                string imported = Path.GetFullPath(import, fileFolder);
                AddReferences(imported, project, engine, found);
            }
        }
    }

    /// <summary>The path with the properties a project names the engine and its own folder by filled in; null with any other property.</summary>
    private static string? Expand(string? path, string fileFolder, string engine)
    {
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        string expanded = path.Replace("$(FlickerVoidEngine)", engine, StringComparison.Ordinal);
        expanded = expanded.Replace("$(MSBuildThisFileDirectory)", fileFolder, StringComparison.Ordinal);
        if (expanded.Contains("$(", StringComparison.Ordinal))
        {
            return null;
        }

        return expanded.Replace('\\', Path.DirectorySeparatorChar);
    }
}
