using System;
using System.IO;
using Straylight.Engine.Services.Resources;

namespace Straylight.Framework;

/// <summary>
/// A game's own class, the one thing its program and the editor need of it: which modules it is made of, and, as the last of them,
/// what ties the others together. The rest stands in the project file and the files beside it (<see cref="ProjectFile"/>).
/// </summary>
public abstract class GameSetup : GameModule, IDisposable
{
    private FolderSource? _files;

    /// <summary>The project file <see cref="Configure"/> read; null in a game that has none, such as a test's.</summary>
    public ProjectFile? Project { get; private set; }

    /// <summary>The project's name.</summary>
    public override string Name
    {
        get
        {
            if (Project is null)
            {
                return string.Empty;
            }

            return Project.Name;
        }
    }

    /// <summary>The options a run of the game's own knows beside every game's, a line each, for <c>--help</c>.</summary>
    public virtual string Help
    {
        get
        {
            return string.Empty;
        }
    }

    /// <summary>The extensions and the game's modules, in the order they load: a module that uses another comes after it.</summary>
    protected abstract GameModule[] CreateModules();

    /// <summary>
    /// Fills the options from the project's files in the content folder; a game lays its own over them, such as files it makes in
    /// memory, and the caller may change them after.
    /// </summary>
    public virtual void Configure(GameOptions options, string contentFolder)
    {
        _files = new FolderSource(contentFolder, options.Arguments.Has("--watch"));
        options.Engine.Resources.Sources = new IFileSource[] { _files };
        options.DataFolder = "Data";
        string? path = ProjectFile.Find(_files);
        if (path is not null)
        {
            ReadProject(options, _files, path);
        }

        GameModule[] modules = CreateModules();
        options.Modules = new GameModule[modules.Length + 1];
        modules.CopyTo(options.Modules, 0);
        options.Modules[modules.Length] = this;
    }

    public override void Load(Game game)
    {
    }

    /// <summary>Before the first frame of a run of the game's own program, its first scene loaded.</summary>
    public virtual void Begin(Game game)
    {
    }

    /// <summary>After the last frame of a run of the game's own program: tells how it went, and gives the program's exit code.</summary>
    public virtual int Finish(Game game)
    {
        return 0;
    }

    /// <summary>Lets go of what <see cref="Configure"/> opened, once the game is taken down.</summary>
    public virtual void Dispose()
    {
        if (_files is not null)
        {
            _files.Dispose();
            _files = null;
        }
    }

    private void ReadProject(GameOptions options, FolderSource files, string path)
    {
        using Stream file = files.OpenRead(path);
        ProjectFile project = ProjectFile.Read(file, path);
        Project = project;
        options.Name = project.Name;
        options.Version = project.Version;
        options.StartScene = project.StartScene;
        options.Engine.SettingsFile = FindBeside(files, path, ProjectFile.SettingsExtension);
        options.InputMap = FindBeside(files, path, ProjectFile.InputExtension);
        options.TagsFile = FindBeside(files, path, ProjectFile.TagsExtension);
    }

    private static string? FindBeside(FolderSource files, string path, string extension)
    {
        string beside = Path.ChangeExtension(path, extension);
        if (!files.Exists(beside))
        {
            return null;
        }

        return beside;
    }
}
