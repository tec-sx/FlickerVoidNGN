using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Assets;
using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Landscape;
using Straylight.Editor.Core.Menus;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Undo;
using Straylight.Editor.Core.Viewports;
using Straylight.Editor.Documents;
using Straylight.Editor.Persistence.Layout;
using Straylight.Editor.Persistence.Projects;
using Straylight.Editor.Projects;
using Straylight.Editor.Viewports;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor;

/// <summary>
/// The editor's main window: its title, the scene view, the asset browser, the inspector, the view settings and Play, which
/// plays the game in the viewport from the scene as edited.
/// </summary>
public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly GameCompiler? _compiler;
    private readonly IGameLauncher _launcher;
    private readonly string? _solution;
    private readonly UnsavedContent _content;
    private readonly string? _codeFolder;
    private UndoHistory? _watchedHistory;

    /// <summary>
    /// Shows the scene over <paramref name="content"/>, the project's content with its unsaved edits; the asset browser shows
    /// <paramref name="codeFolder"/>, the project's source folder; <paramref name="compiler"/> builds the project's code again
    /// and reloads it, and <paramref name="solution"/> is the project's solution, opened in Visual Studio;
    /// <paramref name="layout"/> remembers how the panels are arranged.
    /// </summary>
    public MainWindowViewModel(
        ViewportViewModel viewport,
        InspectorViewModel inspector,
        UnsavedContent content,
        string? codeFolder,
        GameCompiler? compiler,
        string? solution,
        EditorLayout? layout,
        IGameLauncher? launcher = null)
    {
        _launcher = launcher ?? new ProcessGameLauncher();
        _layout = layout;
        _compiler = compiler;
        _solution = solution;
        _content = content;
        _content.UnsavedChanged += HandleUnsavedChanged;
        _content.ChangedOnDisk += HandleChangedOnDisk;
        _content.Changed += HandleContentChanged;
        _content.Removed += HandleContentRemoved;
        _content.Restored += HandleContentRestored;
        Viewport = viewport;
        Inspector = inspector;
        SceneTree = new SceneTreeViewModel(viewport.Scene);
        EntityTree = new EntityTreeViewModel(viewport.Scene);
        ViewSettings = MakeDefaultMoodSettings();
        _codeFolder = codeFolder;
        Assets = new AssetBrowserViewModel(content, codeFolder);
        Assets.OpenScene = viewport.Scene.ScenePath;
        Assets.Opened += OpenAsset;
        Assets.Dropped += DismissTemporaryContent;
        RestoreLayout();
        Docks.Update(Docks.Content, IsContentOpen, ContentHeight);
        PropertyChanged += UpdateDocks;
        Assets.ReferencesRequested += ShowReferences;
        Assets.ModelPreviews = CreateModelPreview;
        Assets.Sounds = GetSoundPreview;
        Documents.PropertyChanged += HandleDocumentsChanged;
        Documents.HistoryChanged += WatchHistory;
        Documents.SaveChanged += SaveShownCommand.NotifyCanExecuteChanged;
        viewport.Scene.Opened += HandleSceneOpened;
        viewport.Scene.UnsavedChanged += HandleUnsavedChanged;
        viewport.PropertyChanged += HandleViewportChanged;
        viewport.Landscape.Ground.Content = content;
        viewport.Landscape.Plants.Content = content;
        viewport.LandscapeTools.MaterialRequested += OpenContentFile;
        viewport.MeshTools.PropertyChanged += HandleMeshToolsChanged;
        viewport.Drawn += TickCharacter;
        viewport.Selection.Changed += HandleSelectionChanged;
        KeepKeyBindings(viewport.Scene.Tools.Bindings);
        RestoreShading();
        WatchHistory();
    }

    /// <summary>Gives the viewport each mode's shading the layout file kept.</summary>
    private void RestoreShading()
    {
        if (_layout is null)
        {
            return;
        }

        Viewport.CompositionShading = _layout.CompositionShading;
        Viewport.GreyboxShading = _layout.GreyboxShading;
    }

    /// <summary>Keeps each mode's shading in the layout file as the user picks it.</summary>
    private void SaveShading()
    {
        if (_layout is null)
        {
            return;
        }

        if (_layout.CompositionShading != Viewport.CompositionShading)
        {
            _layout.CompositionShading = Viewport.CompositionShading;
        }

        if (_layout.GreyboxShading != Viewport.GreyboxShading)
        {
            _layout.GreyboxShading = Viewport.GreyboxShading;
        }
    }

    /// <summary>Sets the bindings the layout file changed, then keeps every change of them there.</summary>
    private void KeepKeyBindings(Straylight.Editor.Core.Input.KeyBindings bindings)
    {
        if (_layout is null)
        {
            return;
        }

        bindings.ReadChanges(_layout.KeyBindings);
        bindings.Changed += SaveKeyBindings;
    }

    private void SaveKeyBindings()
    {
        if (_layout is null)
        {
            return;
        }

        Dictionary<string, string> changes = Viewport.Scene.Tools.Bindings.WriteChanges();
        _layout.SetKeyBindings(changes);
    }

    /// <summary>
    /// Asks what to do with the listed unsaved files before an action would lose their edits: save them, discard them, or
    /// cancel the action with null. Without it, the edits are dropped.
    /// </summary>
    public Func<IReadOnlyList<string>, Task<UnsavedAssetsChoice?>>? AskUnsaved { get; set; }

    /// <summary>The viewport's lighting and post-processing, tweaked beside the inspector.</summary>
    [ObservableProperty]
    public partial ViewSettingsViewModel ViewSettings { get; private set; }

    public ViewportViewModel Viewport { get; }

    public InspectorViewModel Inspector { get; }

    /// <summary>The open scene's entities, to select one that is hard to click in the viewport.</summary>
    public SceneTreeViewModel SceneTree { get; }

    /// <summary>The Entity tab: the selected entity's whole tree.</summary>
    public EntityTreeViewModel EntityTree { get; }

    /// <summary>The content folder's files; opening a scene shows it.</summary>
    public AssetBrowserViewModel Assets { get; }

    /// <summary>The editors opened in place, as tabs over the viewport.</summary>
    public DocumentTabs Documents { get; } = new DocumentTabs();

    /// <summary>Where Play runs the game; the Play button's menu sets it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPlayInEditor), nameof(IsPlayStandalone), nameof(PlayTip))]
    public partial PlayModeType PlayMode { get; set; }

    public bool IsPlayInEditor
    {
        get { return PlayMode == PlayModeType.InEditor; }
    }

    public bool IsPlayStandalone
    {
        get { return PlayMode == PlayModeType.Standalone; }
    }

    public string PlayTip
    {
        get
        {
            if (PlayMode == PlayModeType.Standalone)
            {
                return "Play standalone (F5): the game in a window of its own, from the saved scene.";
            }

            return "Play in editor (F5): the game in the viewport, from the scene as it is now, without saving it.";
        }
    }

    /// <summary>Plays the game the chosen way, or stops the one in the viewport; the top bar's Play and F5.</summary>
    [RelayCommand]
    public void Play()
    {
        if (Viewport.IsPlaying)
        {
            Viewport.StopPlaying();
            return;
        }

        if (PlayMode == PlayModeType.Standalone)
        {
            PlayStandaloneNow();
            return;
        }

        Documents.ShowLevel();
        Viewport.Scene.View.PlayMood = FindMoodToPlay();
        Viewport.Play();
    }

    /// <summary>Plays in the viewport from now on, and plays.</summary>
    [RelayCommand]
    public void PlayInEditor()
    {
        PlayMode = PlayModeType.InEditor;
        Play();
    }

    /// <summary>Plays standalone from now on, and plays.</summary>
    [RelayCommand]
    public void PlayStandalone()
    {
        PlayMode = PlayModeType.Standalone;
        Play();
    }

    /// <summary>Starts the built game in its own window on the scene shown, as it was saved.</summary>
    private void PlayStandaloneNow()
    {
        string? scene = Viewport.Scene.ScenePath;
        string program = Viewport.Scene.Code.Program;
        List<string> arguments = new List<string>();
        arguments.Add("--window");
        arguments.Add("--sound");
        if (scene is not null)
        {
            arguments.Add("--scene");
            arguments.Add(scene);
        }

        string? mood = WritePlayMood();
        if (mood is not null)
        {
            arguments.Add("--mood");
            arguments.Add(mood);
        }

        try
        {
            _launcher.Launch(program, arguments);
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            Viewport.Status = "Can't start " + Path.GetFileName(program) + ": " + exception.Message;
            return;
        }

        string status = "Playing " + Path.GetFileNameWithoutExtension(program) + " standalone.";
        if (Viewport.Scene.IsUnsaved)
        {
            status = status + " It plays the saved scene: the unsaved edits are not in it.";
        }

        Viewport.Status = status;
    }

    /// <summary>Builds the project's game again and reloads its code into the scene, keeping the scene's unsaved edits.</summary>
    [RelayCommand(CanExecute = nameof(CanCompile))]
    public async Task Compile()
    {
        Viewport.StopPlaying();
        Viewport.Status = "Compiling the project's code...";
        Stopwatch watch = Stopwatch.StartNew();
        try
        {
            await _compiler!.Compile();
            double seconds = watch.Elapsed.TotalSeconds;
            Viewport.Status = "Compiled and reloaded the game in " + seconds.ToString("0.0", CultureInfo.InvariantCulture) + " s.";
        }
        catch (ProjectBuildException exception)
        {
            string error = GetFirstError(exception.Message);
            Viewport.Status = "Compile failed: " + error;
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or InvalidOperationException or BadImageFormatException or TypeLoadException or MissingMethodException)
        {
            Viewport.Status = "Compiled, but can't reload the game's code: " + exception.Message;
        }
    }

    /// <summary>Opens the project's solution in Visual Studio, as its local solution with the engine's projects the game builds (<see cref="LocalSolution"/>).</summary>
    [RelayCommand(CanExecute = nameof(CanOpenInVisualStudio))]
    public void OpenInVisualStudio()
    {
        try
        {
            string solution = LocalSolution.Write(_solution!);
            VisualStudio.Open(solution);
            Viewport.Status = "Opening " + Path.GetFileName(solution) + " in Visual Studio.";
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or IOException or InvalidOperationException or UnauthorizedAccessException or System.Xml.XmlException)
        {
            Viewport.Status = "Can't open " + _solution + ": " + exception.Message;
        }
    }

    public string Title
    {
        get
        {
            string? scene = Viewport.Scene.ScenePath;
            string title = "Straylight Editor";
            if (scene is not null)
            {
                title = scene + " - " + title;
            }

            if (HasUnsavedChanges)
            {
                title = "* " + title;
            }

            return title;
        }
    }

    /// <summary>Whether assets hold edits that are not saved.</summary>
    public bool HasUnsaved
    {
        get { return _content.HasUnsaved; }
    }

    /// <summary>Whether the scene or assets hold edits that are not saved.</summary>
    public bool HasUnsavedChanges
    {
        get { return _content.HasUnsaved || Viewport.Scene.IsUnsaved; }
    }

    private IReadOnlyList<string>? _unsavedPaths;

    /// <summary>The unsaved content files, a ground's many tiles as the one file it is to a person.</summary>
    private void AddUnsavedContent(List<string> paths)
    {
        IReadOnlyList<string> found = _content.UnsavedPaths;
        for (int i = 0; i < found.Count; i++)
        {
            string path = found[i];
            string? head = TerrainDocument.FindHead(path);
            if (head is not null)
            {
                path = head;
            }

            if (!paths.Contains(path))
            {
                paths.Add(path);
            }
        }
    }

    /// <summary>The files with unsaved edits, scene first, shared by the count, the markers and the close prompt.</summary>
    public IReadOnlyList<string> UnsavedPaths
    {
        get
        {
            if (_unsavedPaths is not null)
            {
                return _unsavedPaths;
            }

            List<string> paths = new List<string>();
            EditorScene scene = Viewport.Scene;
            if (scene.IsUnsaved)
            {
                paths.Add(scene.ScenePath ?? NoLevelName);
            }

            AddUnsavedContent(paths);
            _unsavedPaths = paths;
            return paths;
        }
    }

    /// <summary>Saves the open scene and every asset with unsaved edits.</summary>
    public bool SaveAll()
    {
        if (Viewport.Scene.IsUnsaved && !Viewport.SaveScene())
        {
            return false;
        }

        if (_content.HasUnsaved)
        {
            SaveAssets();
        }

        return !HasUnsavedChanges;
    }

    /// <summary>Saves every asset with unsaved edits.</summary>
    [RelayCommand(CanExecute = nameof(HasUnsaved))]
    public void SaveAssets()
    {
        int count = _content.UnsavedPaths.Count;
        try
        {
            _content.SaveAll();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            int remaining = _content.UnsavedPaths.Count;
            Viewport.Warn("Save stopped. Retry the " + remaining + " remaining asset(s). " + exception.Message);
            return;
        }

        Viewport.Status = "Saved " + count + " asset(s).";
    }

    /// <summary>Forgets every unsaved asset edit, going back to the files on disk.</summary>
    [RelayCommand(CanExecute = nameof(HasUnsaved))]
    public void DiscardAssets()
    {
        int count = _content.UnsavedPaths.Count;
        _content.DiscardAll();
        Viewport.Status = "Discarded the edits of " + count + " asset(s).";
    }

    /// <summary>The kinds of entity the viewport's Add menu (Shift+A) offers, each in its group; in Greybox, the tools' shapes.</summary>
    public IReadOnlyList<MenuChoice> AddChoices
    {
        get
        {
            if (Viewport.IsGreybox)
            {
                if (_greyboxChoices is null)
                {
                    _greyboxChoices = Viewport.GetGreyboxChoices();
                }

                return _greyboxChoices;
            }

            if (_addChoices is null)
            {
                List<MenuChoice> choices = new List<MenuChoice>();
                foreach (EntityPreset preset in EntityPreset.All)
                {
                    PresetChoice choice = new PresetChoice(this, preset);
                    choices.Add(new MenuChoice(preset.Name, choice.Add, preset.Group, preset.Icon));
                }

                _addChoices = choices;
            }

            return _addChoices;
        }
    }

    private IReadOnlyList<MenuChoice>? _addChoices;
    private IReadOnlyList<MenuChoice>? _greyboxChoices;

    /// <summary>Adds an entity of the preset at the camera's pivot to the open scene and selects it.</summary>
    public void AddEntity(EntityPreset preset)
    {
        EditorScene scene = Viewport.Scene;
        if (scene.ScenePath is null)
        {
            Viewport.Status = "Open a scene before adding entities: double-click one in the content browser.";
            return;
        }

        JsonObject entry = preset.Create(scene.Entities, Viewport.Camera.Pivot);
        Entity entity = scene.AddEntity(entry);
        scene.Selection.Select(entity);
        Viewport.Status = "Added " + entity.Name + ".";
    }

    private bool CanCompile()
    {
        return _compiler is not null;
    }

    private bool CanOpenInVisualStudio()
    {
        return _solution is not null;
    }

    /// <summary>The build output's first compiler error, else its first line, for the status bar.</summary>
    private static string GetFirstError(string output)
    {
        string[] lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (string line in lines)
        {
            if (line.Contains(": error ", StringComparison.Ordinal))
            {
                return line;
            }
        }

        if (lines.Length == 0)
        {
            return output;
        }

        return lines[0];
    }

    private void HandleUnsavedChanged()
    {
        _unsavedPaths = null;
        MarkSetupsSaved();
        OnPropertyChanged(nameof(HasUnsaved));
        OnPropertyChanged(nameof(HasUnsavedChanges));
        OnPropertyChanged(nameof(Title));
        RaiseTopBarChanged();
        NotifyMood();
        NotifyData();
        SaveAssetsCommand.NotifyCanExecuteChanged();
        SaveShownCommand.NotifyCanExecuteChanged();
        NotifyCreator();
        DiscardAssetsCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Keeps the unsaved edits of a file changed on disk and says so: saving overwrites the change, discarding takes it.</summary>
    private void HandleChangedOnDisk(string fullPath)
    {
        string path = Path.GetRelativePath(_content.RootDirectory, fullPath);
        Viewport.Status = path + " changed on disk; its unsaved edits are kept. Save to overwrite it or discard to take the change.";
    }

    private void HandleSceneOpened()
    {
        _unsavedPaths = null;
        Assets.OpenScene = Viewport.Scene.ScenePath;
        OnPropertyChanged(nameof(Title));
        RaiseTopBarChanged();
        ShowSceneMood();
    }

    private void HandleViewportChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewportViewModel.ShowCanvas))
        {
            ViewSettings.ShowPreviewStatus(Viewport.ShowCanvas);
        }

        if (e.PropertyName == nameof(ViewportViewModel.Mode))
        {
            NotifyCreator();
            WatchHistory();
            UpdateToolTab();
        }

        if (e.PropertyName == nameof(ViewportViewModel.LandscapeChips))
        {
            ShowLandscapeTool();
        }

        if (e.PropertyName == nameof(ViewportViewModel.IsArchitect))
        {
            ShowBuildingParts();
        }

        if (e.PropertyName == nameof(ViewportViewModel.ModeType))
        {
            OnPropertyChanged(nameof(AddChoices));
        }

        if (e.PropertyName == nameof(ViewportViewModel.Shading))
        {
            SaveShading();
        }
    }

    /// <summary>The outliner shows the building's parts while one is entered, and the scene again after.</summary>
    private void ShowBuildingParts()
    {
        if (Viewport.IsArchitect)
        {
            OutlinerTab = BuildingPartsTab;
        }
        else if (OutlinerTab == BuildingPartsTab)
        {
            OutlinerTab = SceneTab;
        }
    }

    /// <summary>One preset of the Add menu, adding its entity when chosen.</summary>
    private sealed class PresetChoice
    {
        private readonly MainWindowViewModel _owner;
        private readonly EntityPreset _preset;

        public PresetChoice(MainWindowViewModel owner, EntityPreset preset)
        {
            _owner = owner;
            _preset = preset;
        }

        public void Add()
        {
            _owner.AddEntity(_preset);
        }
    }
}
