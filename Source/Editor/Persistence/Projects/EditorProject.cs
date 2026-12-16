using System.Text.Json;

namespace Straylight.Editor.Persistence.Projects;

/// <summary>
/// A project opened from its <c>.slproject</c> file: the game is built first, which builds the content and writes the build
/// manifest beside it, so the editor loads the built content while its saves and the builder in watch mode follow the source.
/// </summary>
public sealed class EditorProject
{
    public const string Extension = ".slproject";

    private EditorProject(string file, ProjectFile project, string game, string program)
    {
        File = file;
        Game = game;
        Program = program;
        string output = Path.GetDirectoryName(program)!;
        ContentFolder = Path.Combine(output, "Content");
        string content = project.Content ?? "Content";
        SourceContent = Path.GetFullPath(content, Folder);
        StartupScene = project.StartScene;
        if (!string.IsNullOrEmpty(project.Name))
        {
            Name = project.Name;
        }
        else
        {
            Name = Path.GetFileNameWithoutExtension(file);
        }
    }

    /// <summary>The project file's full path.</summary>
    public string File { get; }

    public string Name { get; }

    public string Folder => Path.GetDirectoryName(File)!;

    /// <summary>The project's code: the Source folder beside the project file.</summary>
    public string CodeFolder => Path.Combine(Folder, "Source");

    /// <summary>The game's C# project, as a full path.</summary>
    public string Game { get; }

    /// <summary>The built game, which Play runs.</summary>
    public string Program { get; }

    /// <summary>The built content folder in the game's output folder.</summary>
    public string ContentFolder { get; }

    /// <summary>The content the game is built from, where the editor saves scenes; the built content follows it.</summary>
    public string SourceContent { get; }

    public string? StartupScene { get; }

    /// <summary>The solution beside the project file that Visual Studio opens: the one named after the project, else the first there; null without one.</summary>
    public string? Solution
    {
        get
        {
            foreach (string extension in (string[])[".slnx", ".sln"])
            {
                string named = Path.Combine(Folder, Name + extension);
                if (System.IO.File.Exists(named))
                {
                    return named;
                }
            }

            foreach (string extension in (string[])["*.slnx", "*.sln"])
            {
                string? first = Directory.EnumerateFiles(Folder, extension).Order(StringComparer.OrdinalIgnoreCase).FirstOrDefault();
                if (first is not null)
                {
                    return first;
                }
            }

            return null;
        }
    }

    /// <summary>
    /// Reads the project file and builds its game, reporting the build's progress; throws <see cref="InvalidDataException"/> for a
    /// bad file and <see cref="ProjectBuildException"/> for a failed build.
    /// </summary>
    public static EditorProject Open(string file, IProjectBuilder builder, IProgress<BuildProgress>? progress)
    {
        string fullPath = Path.GetFullPath(file);
        ProjectFile project = Read(fullPath);
        if (string.IsNullOrEmpty(project.Game))
        {
            throw new InvalidDataException($"{fullPath} names no game: add \"game\" with the game's C# project.");
        }

        string folder = Path.GetDirectoryName(fullPath)!;
        string game = Path.GetFullPath(project.Game, folder);
        string program = builder.Build(game, progress);
        return new EditorProject(fullPath, project, game, program);
    }

    /// <summary>The image the project file names for the editor's splash, as a full path; null when it names none.</summary>
    public static string? ReadSplash(string file)
    {
        string fullPath = Path.GetFullPath(file);
        ProjectFile project = Read(fullPath);
        if (string.IsNullOrEmpty(project.Splash))
        {
            return null;
        }

        string folder = Path.GetDirectoryName(fullPath)!;
        return Path.GetFullPath(project.Splash, folder);
    }

    private static ProjectFile Read(string fullPath)
    {
        try
        {
            string json = System.IO.File.ReadAllText(fullPath);
            ProjectFile? project = JsonSerializer.Deserialize(json, EditorJsonContext.Default.ProjectFile);
            return project ?? throw new InvalidDataException($"{fullPath} is empty.");
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"{fullPath} can't be read: {exception.Message}", exception);
        }
    }
}
