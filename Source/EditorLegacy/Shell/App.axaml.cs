using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;

using FlickerVoid.EditorLegacy.Assets;
using FlickerVoid.EditorLegacy.Assets.Tags;
using FlickerVoid.EditorLegacy.Core.Inspector;
using FlickerVoid.EditorLegacy.Core.Projects;
using FlickerVoid.EditorLegacy.Core.Scenes;
using FlickerVoid.EditorLegacy.Core.Tags;
using FlickerVoid.EditorLegacy.Core.Viewports;
using FlickerVoid.EditorLegacy.Inspector;
using FlickerVoid.EditorLegacy.Persistence.Layout;
using FlickerVoid.EditorLegacy.Persistence.Projects;
using FlickerVoid.EditorLegacy.Projects;
using FlickerVoid.EditorLegacy.Scenes;
using FlickerVoid.EditorLegacy.Viewports;

using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging;

namespace FlickerVoid.EditorLegacy;

/// <summary>Shows the project picker, or, given a project or content folder, the edited scene and its view models in the main window.</summary>
public sealed partial class App : Application
{
    private ILoggerFactory? _loggerFactory;
    private EditorScene? _scene;
    private DispatcherTimer? _poll;

    /// <summary>What to open, from the command line.</summary>
    public EditorOptions Options { get; init; } = new();

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _loggerFactory = LoggerFactory.Create(static logging => logging.AddSimpleConsole());
            desktop.Exit += HandleExit;
            if (Options.Content is null)
            {
                desktop.MainWindow = CreatePicker(desktop);
            }
            else
            {
                desktop.MainWindow = CreateEditor(Options.Content, Options.Scene, Options.Game, Options.GameProject, Options.Solution, Options.Code, Options.Project);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>The project picker, which replaces itself with the editor once a project is built.</summary>
    private Window CreatePicker(IClassicDesktopStyleApplicationLifetime desktop)
    {
        string folder = ProjectPickerViewModel.GetDefaultProjectsFolder();
        string recentFile = RecentProjects.GetDefaultFile();
        RecentProjects recent = new(recentFile);
        ProjectPickerViewModel picker = new(folder, recent, new DotnetProjectBuilder(), new TemplateProjectCreator());
        ProjectPickerWindow window = new() { DataContext = picker };
        picker.Opened += project =>
        {
            Window editor = CreateEditor(project.ContentFolder, project.StartupScene, project.Program, project.Game, project.Solution, project.CodeFolder, project.File);
            desktop.MainWindow = editor;
            editor.Show();
            window.Close();
        };
        return window;
    }

    private Window CreateEditor(string content, string? scene, string? game, string? gameProject, string? solution, string? code, string? projectFile)
    {
        UnsavedContent unsaved = new(new ContentManager(content));
        IReadOnlyList<IGameModule> modules = [];
        GameCode? gameCode = null;
        string? codeProblem = null;
        if (game is not null)
        {
            try
            {
                gameCode = GameCode.Load(game);
                modules = gameCode.Modules;
            }
            catch (Exception exception) when (exception is IOException or BadImageFormatException or TypeLoadException or MissingMethodException)
            {
                codeProblem = $"Can't load the game's code from {game}: {exception.Message}";
            }
        }

        _scene = new EditorScene(_loggerFactory!, unsaved, modules);
        ViewportViewModel viewport = new(_scene, Options.Validation);
        if (codeProblem is not null)
        {
            viewport.Warn(codeProblem);
        }

        if (scene is not null)
        {
            try
            {
                _scene.Open(scene);
            }
            catch (Exception exception) when (exception is InvalidDataException or IOException)
            {
                viewport.Warn($"Can't open {scene}: {exception.Message}");
            }
        }

        ContentFileFinder files = new(_scene.Content);
        LoadTags(unsaved, viewport);
        InspectorViewModel inspector = new(_scene, files.Find);
        ScenePlayer? player = null;
        if (game is not null)
        {
            string title = "";
            string? splash = null;
            if (projectFile is not null)
            {
                title = Path.GetFileNameWithoutExtension(projectFile);
                splash = EditorProject.ReadSplash(projectFile);
            }

            player = new ScenePlayer(_scene, game, new ProcessGameLauncher()) { Title = title, SplashImage = splash };
        }

        string? codeFolder = null;
        if (Directory.Exists(code))
        {
            codeFolder = code;
        }

        GameCompiler? compiler = null;
        if (gameProject is not null)
        {
            compiler = new GameCompiler(_scene, gameProject, new DotnetProjectBuilder(), gameCode);
        }

        string layoutFile = EditorLayout.GetDefaultFile();
        EditorLayout layout = new(layoutFile);
        MainWindowViewModel main = new(viewport, inspector, unsaved, player, codeFolder, compiler, solution, layout);
        _poll = new DispatcherTimer(TimeSpan.FromMilliseconds(100), DispatcherPriority.Background, HandlePoll);
        _poll.Start();
        return new MainWindow { DataContext = main };
    }

    /// <summary>
    /// Gives the tag pickers the project's tags; a rename or removal waits for unsaved work to be saved, as it rewrites files, and
    /// the open scene opens again when it was rewritten.
    /// </summary>
    private void LoadTags(UnsavedContent unsaved, ViewportViewModel viewport)
    {
        EditorScene scene = _scene!;
        ProjectTags tags = new(unsaved, () => scene.Game, () =>
        {
            if (unsaved.HasUnsaved || scene.IsUnsaved)
            {
                return "Save your work first (Ctrl Shift S): renaming or removing a tag rewrites the files that use it.";
            }

            return null;
        });
        tags.Rewritten += paths =>
        {
            if (scene.ScenePath is { } open && paths.Contains(open, StringComparer.OrdinalIgnoreCase))
            {
                scene.Open(open);
            }

            viewport.Status = $"Tags rewritten in {paths.Count} file(s).";
        };
        TagCatalog catalog = new();
        try
        {
            tags.Load(catalog);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            viewport.Status = $"Can't read the project's tags: {exception.Message}";
        }

        TagCatalog.Current = catalog;
    }

    private void HandlePoll(object? sender, EventArgs e)
    {
        _scene?.Poll();
    }

    private void HandleExit(object? sender, ControlledApplicationLifetimeExitEventArgs e)
    {
        _poll?.Stop();
        _scene?.Dispose();
        _loggerFactory?.Dispose();
    }
}
