using Straylight.Framework;
using Straylight.Tools.Builder.Formats;

namespace Straylight.Editor.Persistence.Projects;

/// <summary>
/// A project opened from its <c>.slproject</c> file, which stands in the <c>Config</c> folder of the game's C# project: the game is
/// built first, which builds the content and writes the build manifest beside it, so the editor loads the built content while its
/// saves and the builder in watch mode follow the source.
/// </summary>
public sealed class EditorProject
{
    private const string Source = "Source";

    private readonly ContentBuildManifest _manifest;

    private EditorProject(string file, ProjectFile project, string game, string program, ContentBuildManifest manifest, string sourceContent)
    {
        _manifest = manifest;
        File = file;
        Name = project.Name;
        StartupScene = project.StartScene;
        Game = game;
        Program = program;
        ContentFolder = GetBuiltContent(program);
        SourceContent = sourceContent;
        Folder = GetProjectFolder(game);
    }

    /// <summary>The project file's full path.</summary>
    public string File { get; }

    public string Name { get; }

    /// <summary>The project's folder: the one whose <c>Source</c> holds the game's C# project, or that project's own.</summary>
    public string Folder { get; }

    public string CodeFolder
    {
        get { return Path.Combine(Folder, Source); }
    }

    /// <summary>The game's C# project, as a full path.</summary>
    public string Game { get; }

    /// <summary>The built game, which Play runs.</summary>
    public string Program { get; }

    /// <summary>The built content folder in the game's output folder.</summary>
    public string ContentFolder { get; }

    /// <summary>The game's own content folder, which the built content follows; a copied kit has one of its own.</summary>
    public string SourceContent { get; }

    public string? StartupScene { get; }

    /// <summary>The solution the game's build writes into the project's folder, with the engine's projects in it; null before a build wrote it.</summary>
    public string? Solution
    {
        get
        {
            string solution = Path.Combine(Folder, Name + ".slnx");
            if (System.IO.File.Exists(solution))
            {
                return solution;
            }

            return null;
        }
    }

    /// <summary>
    /// The full path a file of the content is built from, there or not: in the content of the copied kit whose folder it is in, else in
    /// the game's own.
    /// </summary>
    public string GetSourcePath(string path)
    {
        string built = Path.Combine(ContentFolder, path);
        string? source = _manifest.FindSource(built);
        if (source is null)
        {
            return Path.Combine(SourceContent, path);
        }

        return source;
    }

    /// <summary>The source of the file beside the project file that carries its name, such as its settings, whether it is there or not.</summary>
    public string GetBeside(string extension)
    {
        return Path.ChangeExtension(File, extension);
    }

    /// <summary>The project files in a project's folder: in its own <c>Config</c>, or in that of a C# project in its <c>Source</c>.</summary>
    public static List<string> FindIn(string folder)
    {
        List<string> games = new List<string>();
        games.Add(folder);
        string source = Path.Combine(folder, Source);
        if (Directory.Exists(source))
        {
            games.AddRange(Directory.EnumerateDirectories(source));
        }

        List<string> files = new List<string>();
        for (int i = 0; i < games.Count; i++)
        {
            string config = Path.Combine(games[i], ProjectFile.Folder);
            if (Directory.Exists(config))
            {
                files.AddRange(Directory.EnumerateFiles(config, "*" + ProjectFile.Extension));
            }
        }

        return files;
    }

    /// <summary>
    /// Reads the project file and builds its game, reporting the build's progress; throws <see cref="InvalidDataException"/> for a
    /// file that is no game's and <see cref="ProjectBuildException"/> for a failed build.
    /// </summary>
    public static EditorProject Open(string file, IProjectBuilder builder, IProgress<BuildProgress>? progress)
    {
        string fullPath = Path.GetFullPath(file);
        ProjectFile project = Read(fullPath);
        string game = FindGame(fullPath);
        string program = builder.Build(game, progress);
        string built = GetBuiltContent(program);
        ContentBuildManifest? manifest = ContentBuildManifest.Find(built);
        string? source = null;
        if (manifest is not null)
        {
            source = manifest.FindSource(built);
        }

        if (manifest is null || source is null)
        {
            throw new InvalidDataException(game + " builds no content of its own: it has to import Straylight.Tools.Builder.targets and hold a Content folder.");
        }

        return new EditorProject(fullPath, project, game, program, manifest, source);
    }

    /// <summary>The image the project file names for the editor's splash, as a full path; null when it names none.</summary>
    public static string? ReadSplash(string file)
    {
        string fullPath = Path.GetFullPath(file);
        ProjectFile project = Read(fullPath);
        if (project.Splash is null)
        {
            return null;
        }

        string folder = Path.GetDirectoryName(fullPath)!;
        return Path.GetFullPath(project.Splash, folder);
    }

    private static ProjectFile Read(string fullPath)
    {
        using FileStream file = System.IO.File.OpenRead(fullPath);
        return ProjectFile.Read(file, fullPath);
    }

    private static string FindGame(string fullPath)
    {
        string config = Path.GetDirectoryName(fullPath)!;
        string? folder = Path.GetDirectoryName(config);
        if (folder is null)
        {
            folder = config;
        }

        string[] games = Directory.GetFiles(folder, "*.csproj");
        if (games.Length != 1)
        {
            throw new InvalidDataException(fullPath + " is no game's: a project file stands in the Config folder of the game's C# project, and "
                + folder + " holds " + games.Length + " of those.");
        }

        return games[0];
    }

    private static string GetProjectFolder(string game)
    {
        string folder = Path.GetDirectoryName(game)!;
        string parent = Path.GetDirectoryName(folder)!;
        if (Path.GetFileName(parent) == Source)
        {
            return Path.GetDirectoryName(parent)!;
        }

        return folder;
    }

    private static string GetBuiltContent(string program)
    {
        string output = Path.GetDirectoryName(program)!;
        return Path.Combine(output, "Content");
    }
}
