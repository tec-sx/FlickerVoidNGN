using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

using Straylight.Editor.Assets;
using Straylight.Editor.Assets.Tags;
using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Projects;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Tags;
using Straylight.Editor.Persistence.Layout;
using Straylight.Editor.Persistence.Projects;
using Straylight.Editor.Projects;
using Straylight.Editor.Viewports;
using Straylight.Engine.Services.Logging;
using Straylight.Framework;

namespace Straylight.Editor;

/// <summary>Shows the project picker, or, given a built project, its scene and the view models in the main window.</summary>
public sealed partial class App : Application
{
    private EditorScene? _scene;
    private UnsavedContent? _content;
    private ContentBuildProcess? _builder;
    private ProjectPickerWindow? _pickerWindow;
    private IClassicDesktopStyleApplicationLifetime? _desktop;

    /// <summary>What to open, from the command line.</summary>
    public static EditorOptions StartOptions { get; set; } = new EditorOptions();

    /// <summary>The project built before the editor started, or null to show the picker.</summary>
    public static EditorProject? StartProject { get; set; }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        IClassicDesktopStyleApplicationLifetime? desktop = ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
        if (desktop is not null)
        {
            _desktop = desktop;
            desktop.Exit += HandleExit;
            if (StartProject is null)
            {
                desktop.MainWindow = CreatePicker();
            }
            else
            {
                desktop.MainWindow = CreateEditor(StartProject, StartOptions.Scene);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>The project picker, which replaces itself with the editor once a project is built.</summary>
    private Window CreatePicker()
    {
        string folder = ProjectPickerViewModel.GetDefaultProjectsFolder();
        string recentFile = RecentProjects.GetDefaultFile();
        RecentProjects recent = new RecentProjects(recentFile);
        ProjectPickerViewModel picker = new ProjectPickerViewModel(folder, recent, new DotnetProjectBuilder(), new TemplateProjectCreator());
        ProjectPickerWindow window = new ProjectPickerWindow();
        window.DataContext = picker;
        picker.Opened += HandlePicked;
        _pickerWindow = window;
        return window;
    }

    private void HandlePicked(EditorProject project)
    {
        Window editor = CreateEditor(project, null);
        if (_desktop is not null)
        {
            _desktop.MainWindow = editor;
        }

        editor.Show();
        if (_pickerWindow is not null)
        {
            _pickerWindow.Close();
            _pickerWindow = null;
        }
    }

    private Window CreateEditor(EditorProject project, string? scene)
    {
        ContentManager disk = new ContentManager(project.ContentFolder);
        UnsavedContent unsaved = new UnsavedContent(disk);
        _content = unsaved;
        _builder = ContentBuildProcess.Start(project.ContentFolder);
        GameCode code = GameCode.Load(project.Program);
        ILogOutput[] log = LogOutputs.ForProgram("Editor");
        _scene = new EditorScene(project, code, log);
        ViewportViewModel viewport = new ViewportViewModel(_scene, StartOptions.Validation);
        string? shown = scene;
        if (shown is null)
        {
            shown = project.StartupScene;
        }

        if (!string.IsNullOrEmpty(shown))
        {
            try
            {
                _scene.Open(shown);
            }
            catch (Exception exception) when (exception is InvalidDataException or IOException or System.Text.Json.JsonException)
            {
                viewport.Warn("Can't open " + shown + ": " + exception.Message);
            }
        }

        ContentFileFinder files = new ContentFileFinder(unsaved);
        LoadTags(project, unsaved, viewport);
        InspectorViewModel inspector = new InspectorViewModel(_scene, files.Find);
        string? codeFolder = null;
        if (Directory.Exists(project.CodeFolder))
        {
            codeFolder = project.CodeFolder;
        }

        GameCompiler compiler = new GameCompiler(_scene, project.Game, new DotnetProjectBuilder(), code);
        string layoutFile = EditorLayout.GetDefaultFile();
        EditorLayout layout = new EditorLayout(layoutFile);
        MainWindowViewModel main = new MainWindowViewModel(viewport, inspector, unsaved, codeFolder, compiler, project.Solution, layout);
        MainWindow window = new MainWindow();
        window.DataContext = main;
        return window;
    }

    /// <summary>
    /// Gives the tag pickers the project's tags; a rename or removal waits for unsaved work to be saved, as it rewrites files, and
    /// the open scene opens again when it was rewritten.
    /// </summary>
    private void LoadTags(EditorProject project, UnsavedContent unsaved, ViewportViewModel viewport)
    {
        string source = project.GetBeside(ProjectFile.TagsExtension);
        string file = ProjectFile.Folder + "/" + Path.GetFileName(source);
        ProjectTags tags = new ProjectTags(unsaved, file, FindTagsBusy);
        TagsRewritten rewritten = new TagsRewritten(_scene!, viewport);
        tags.Rewritten += rewritten.Handle;
        TagCatalog catalog = new TagCatalog();
        try
        {
            tags.Load(catalog);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            viewport.Status = "Can't read the project's tags: " + exception.Message;
        }

        TagCatalog.Current = catalog;
    }

    /// <summary>Why tags can't be renamed or removed now: unsaved work, which the rewrite would lose.</summary>
    private string? FindTagsBusy()
    {
        bool unsaved = (_content is not null && _content.HasUnsaved) || (_scene is not null && _scene.IsUnsaved);
        if (unsaved)
        {
            return "Save your work first (Ctrl Shift S): renaming or removing a tag rewrites the files that use it.";
        }

        return null;
    }

    private void HandleExit(object? sender, ControlledApplicationLifetimeExitEventArgs e)
    {
        if (_scene is not null)
        {
            _scene.Dispose();
        }

        if (_builder is not null)
        {
            _builder.Dispose();
        }
    }

    /// <summary>Opens the scene again when a tag rewrite changed its file, and says how many files changed.</summary>
    private sealed class TagsRewritten
    {
        private readonly EditorScene _scene;
        private readonly ViewportViewModel _viewport;

        public TagsRewritten(EditorScene scene, ViewportViewModel viewport)
        {
            _scene = scene;
            _viewport = viewport;
        }

        public void Handle(IReadOnlyList<string> paths)
        {
            string? open = _scene.ScenePath;
            if (open is not null)
            {
                for (int index = 0; index < paths.Count; index++)
                {
                    if (string.Equals(paths[index], open, StringComparison.OrdinalIgnoreCase))
                    {
                        _scene.Open(open);
                        break;
                    }
                }
            }

            _viewport.Status = "Tags rewritten in " + paths.Count + " file(s).";
        }
    }
}
