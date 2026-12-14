using System.Xml.Linq;

using FlickerVoid.EditorLegacy.Persistence.Projects;

namespace FlickerVoid.EditorLegacy.Persistence.Tests.Projects;

/// <summary>A game and an engine side by side in a temporary folder, as C# projects that only hold their references.</summary>
internal sealed class LocalSolutionTestsBuilder : IDisposable
{
    private readonly string _root;

    public LocalSolutionTestsBuilder()
    {
        string folderName = Path.GetRandomFileName();
        _root = Path.Combine(Path.GetTempPath(), folderName);
        GameFolder = Path.Combine(_root, "Hollow");
        EngineFolder = Path.Combine(_root, "Engine");
        Directory.CreateDirectory(GameFolder);
        Directory.CreateDirectory(EngineFolder);
        Solution = Path.Combine(GameFolder, "Hollow.slnx");
    }

    public string GameFolder { get; }

    public string EngineFolder { get; }

    /// <summary>The game's own solution.</summary>
    public string Solution { get; }

    /// <summary>Writes the game's solution with these projects, relative to the game's folder, under one Source folder.</summary>
    public LocalSolutionTestsBuilder WithSolution(params string[] projects)
    {
        IEnumerable<string> lines = projects.Select(project => $"""    <Project Path="{project}" />""");
        string listed = string.Join(Environment.NewLine, lines);
        string text = $"""
            <Solution>
              <Folder Name="/Source/">
            {listed}
              </Folder>
            </Solution>
            """;
        File.WriteAllText(Solution, text);
        return this;
    }

    /// <summary>Writes a project in the game's folder holding these items (project references and imports).</summary>
    public LocalSolutionTestsBuilder WithGameProject(string path, params string[] items)
    {
        WriteProject(GameFolder, path, items);
        return this;
    }

    /// <summary>Writes a project, or a targets file, in the engine's folder holding these items.</summary>
    public LocalSolutionTestsBuilder WithEngineProject(string path, params string[] items)
    {
        WriteProject(EngineFolder, path, items);
        return this;
    }

    public string Write() => LocalSolution.Write(Solution, EngineFolder);

    /// <summary>The project paths the local solution lists in its Engine folder, as written.</summary>
    public IReadOnlyList<string> EngineProjects(string local) => ListProjects(local, "/Engine/");

    /// <summary>The project paths the local solution lists in a folder, as written.</summary>
    public IReadOnlyList<string> ListProjects(string local, string folder)
    {
        XDocument document = XDocument.Load(local);
        IEnumerable<XElement> folders = document.Root!.Elements("Folder");
        XElement? found = folders.FirstOrDefault(element => (string?)element.Attribute("Name") == folder);
        if (found is null)
        {
            return [];
        }

        return found.Elements("Project").Select(element => (string)element.Attribute("Path")!).ToList();
    }

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    private static void WriteProject(string folder, string path, string[] items)
    {
        string fullPath = Path.Combine(folder, path);
        string directory = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(directory);
        XElement project = new("Project");
        XElement group = new("ItemGroup");
        project.Add(group);
        foreach (string item in items)
        {
            XElement element = XElement.Parse(item);
            if (element.Name == "Import")
            {
                project.Add(element);
            }
            else
            {
                group.Add(element);
            }
        }

        project.Save(fullPath);
    }
}
