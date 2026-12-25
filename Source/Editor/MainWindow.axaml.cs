using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Avalonia.VisualTree;

using Straylight.Editor.Assets;
using Straylight.Editor.Assets.BlendSpaces;
using Straylight.Editor.Assets.Clips;
using Straylight.Editor.Assets.Data;
using Straylight.Editor.Assets.References;
using Straylight.Editor.Assets.Textures;
using Straylight.Editor.Core.Setups;
using Straylight.Editor.Setups;
using Straylight.Editor.Assets.Characters;
using Straylight.Editor.Assets.Models;
using Straylight.Editor.Controls;
using Straylight.Editor.Core.Flows;
using Straylight.Editor.Core.Menus;
using Straylight.Editor.Core.Music;
using Straylight.Editor.Core.Settings;
using Straylight.Editor.Core.Tags;
using Straylight.Editor.Core.Undo;
using Straylight.Editor.Data;
using Straylight.Editor.Documents;
using Straylight.Editor.Environments;
using Straylight.Editor.Flows;
using Straylight.Editor.Inspector;
using Straylight.Editor.Materials;
using Straylight.Editor.Music;
using Straylight.Editor.Persistence.Projects;
using Straylight.Editor.Projects;
using Straylight.Editor.References;
using Straylight.Editor.Scenes;
using Straylight.Editor.Settings;
using Straylight.Editor.Tags;
using Straylight.Editor.Textures;
using Straylight.Editor.Viewports;

namespace Straylight.Editor;

/// <summary>The editor's main window: the top bar, the scene view, the content drawer, the inspector over the outliner and the bottom strip.</summary>
public sealed partial class MainWindow : Window
{
    private bool _closingDecided;
    private Control? _resizeGrip;

    /// <summary>The project the editor reopens on once this window has closed, chosen with Open Project.</summary>
    private string? _reopenProject;
    private TimeSpan? _lastMusicFrame;
    private bool _musicFrameRequested;

    /// <summary>Ctrl+K opens the command palette in the middle of the window.</summary>
    private void HandlePaletteKeyDown(object? sender, KeyEventArgs e)
    {
        bool stop = e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.Shift;
        if (stop && DataContext is MainWindowViewModel playing && playing.Viewport.IsPlaying)
        {
            playing.Viewport.StopPlaying();
            e.Handled = true;
            return;
        }

        if (e.Key == Key.K && e.KeyModifiers == KeyModifiers.Control)
        {
            ShowPalette();
            e.Handled = true;
            return;
        }

        if (e.KeyModifiers == KeyModifiers.None && DataContext is MainWindowViewModel editing)
        {
            DragNumberBox? number = e.Source as DragNumberBox;
            if (number is not null && number.IsScrubbing)
            {
                return;
            }

            if (e.Key == Key.Escape && !editing.Viewport.IsCaptured)
            {
                Visual? source = e.Source as Visual;
                if (source is not null && (TopLevel.GetTopLevel(source) != this ||
                    source.FindAncestorOfType<OverlayPopupHost>() is not null ||
                    source.FindAncestorOfType<MenuBase>() is not null))
                {
                    return;
                }

                if (editing.Assets.IsBusyInDrawer)
                {
                    return;
                }

                if (editing.EscapeContent())
                {
                    e.Handled = true;
                    return;
                }
            }

            if (e.Source is ViewportControl || e.Source is TextBox)
            {
                return;
            }

            HandleMeshKeys(editing.Viewport, e);
            HandleBuildingKeys(editing.Viewport, e);
        }
    }

    /// <summary>While a building is drawn, Escape takes a step back and Enter closes or keeps it from the tool panels.</summary>
    private static void HandleBuildingKeys(ViewportViewModel viewport, KeyEventArgs e)
    {
        if (e.Handled || viewport.BuildingDraw is null)
        {
            return;
        }

        if (e.Key == Key.Escape)
        {
            viewport.ArchitectTools.CancelDraw();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            viewport.ArchitectTools.ApplyDraw();
            e.Handled = true;
        }
    }

    /// <summary>Keep Escape and Enter working after the rail or the Tool tab takes focus from the viewport.</summary>
    private static void HandleMeshKeys(ViewportViewModel viewport, KeyEventArgs e)
    {
        MeshToolsViewModel tools = viewport.MeshTools;
        if (e.Key == Key.Escape)
        {
            e.Handled = viewport.CancelMeshTool();
            return;
        }

        if (e.Key == Key.Enter && tools.IsDragging)
        {
            tools.ConfirmDrag();
            e.Handled = true;
        }
    }

    /// <summary>The top bar's search box opens the command palette, as Ctrl+K does.</summary>
    private void HandleCommandClick(object? sender, RoutedEventArgs e) => ShowPalette();

    /// <summary>Opens the command palette under the top bar: the view model's choices and the tabs only the window opens.</summary>
    private void ShowPalette()
    {
        if (DataContext is not MainWindowViewModel viewModel)
        {
            return;
        }

        List<MenuChoice> choices = [.. viewModel.PaletteChoices];
        int first = choices.FindIndex(choice => choice.Group == "View");
        choices.Insert(first, new MenuChoice("Materials", () => HandleMaterialsClick(null, new RoutedEventArgs()), "Commands", "Materials"));
        choices.Insert(first, new MenuChoice("Tags", ShowTags, "Commands", "Tag"));
        choices.Insert(first, new MenuChoice("Project settings", () => HandleProjectSettingsClick(null, new RoutedEventArgs()), "Commands", "Settings"));
        choices.Insert(first, new MenuChoice("Editor settings", () => HandleEditorSettingsClick(null, new RoutedEventArgs()), "Commands", "Keyboard"));
        SearchMenu.ShowPalette(this, choices, viewModel);
    }

    private readonly ImportPopupPlacement _importPlacement;
    private readonly ImportPopupPlacement _newCharacterPlacement;

    public MainWindow()
    {
        AvaloniaXamlLoader.Load(this);
        this.GetControl<SceneTreeView>("SceneTree").DeleteRequested += HandleOutlineDelete;
        this.GetControl<EntityTreeView>("EntityTree").DeleteRequested += HandleOutlineDelete;
        AddHandler(GotFocusEvent, HandleEditorFocus, RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(DragNumberBox.DragStartedEvent, HandleEditorFocus);
        UndoShortcuts.Attach(this, FindHistory);
        AddHandler(KeyDownEvent, HandlePaletteKeyDown, RoutingStrategies.Tunnel);
        AddHandler(PointerPressedEvent, BeginPanelResize, RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(PointerReleasedEvent, FinishPanelResize, RoutingStrategies.Bubble, handledEventsToo: true);
        ViewportControl viewport = this.GetControl<ViewportControl>("Viewport");
        viewport.AddHandler(PointerReleasedEvent, HandleSceneClick, RoutingStrategies.Bubble, handledEventsToo: true);
#if DEBUG
        RedrawDiagnostics.Attach(this);
#endif
        Canvas importLayer = this.GetControl<Canvas>("ImportLayer");
        ModelImportView import = this.GetControl<ModelImportView>("ModelImport");
        Border notch = this.GetControl<Border>("ImportNotch");
        AssetBrowserView drawer = this.GetControl<AssetBrowserView>("ContentDrawer");
        _importPlacement = new ImportPopupPlacement(importLayer, import, notch, drawer, () => (import.DataContext as ModelImportViewModel)?.Selected?.Path);
        Canvas newCharacterLayer = this.GetControl<Canvas>("NewCharacterLayer");
        NewCharacterView newCharacter = this.GetControl<NewCharacterView>("NewCharacter");
        _newCharacterPlacement = new ImportPopupPlacement(newCharacterLayer, newCharacter, null, drawer, static () => null);
        Border blendSpacePane = this.GetControl<Border>("BlendSpacePane");
        blendSpacePane.SizeChanged += HandleGraphPaneResized;
        Border setupPane = this.GetControl<Border>("CharacterSetupPane");
        setupPane.SizeChanged += HandleGraphPaneResized;
    }

    private void BeginPanelResize(object? sender, PointerPressedEventArgs e)
    {
        Control? grip = e.Pointer.Captured as Control;
        MainWindowViewModel? main = DataContext as MainWindowViewModel;
        if (main is null || grip is not (HeightGrip or GridSplitter) || _resizeGrip is not null)
        {
            return;
        }

        _resizeGrip = grip;
        grip.PointerCaptureLost += FinishPanelResize;
        main.BeginPanelResize();
    }

    private void FinishPanelResize(object? sender, EventArgs e)
    {
        if (_resizeGrip is not null)
        {
            _resizeGrip.PointerCaptureLost -= FinishPanelResize;
            _resizeGrip = null;
            MainWindowViewModel? main = DataContext as MainWindowViewModel;
            main?.EndPanelResize();
        }
    }

    private void HandleSceneClick(object? sender, PointerReleasedEventArgs e)
    {
        MainWindowViewModel? main = DataContext as MainWindowViewModel;
        if (main is not null && e.InitialPressMouseButton == MouseButton.Left)
        {
            main.DismissTemporaryContent();
        }
    }

    private void HandleWorkspaceSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        MainWindowViewModel? main = DataContext as MainWindowViewModel;
        if (main is not null)
        {
            main.Docks.AvailableHeight = e.NewSize.Height;
        }
    }

    /// <summary>Tells the viewport how wide the graph shown beside the character is, so the character stands beside it.</summary>
    private void HandleGraphPaneResized(object? sender, SizeChangedEventArgs e)
    {
        if (DataContext is MainWindowViewModel main && sender is Control { IsEffectivelyVisible: true })
        {
            main.Viewport.GraphWidth = e.NewSize.Width;
        }
    }

    private void HandleCharacterSplitToggled(SplitChevrons chevrons)
    {
        if (DataContext is MainWindowViewModel main)
        {
            main.Viewport.IsBesideGraph = chevrons.Full != 2;
        }
    }

    /// <summary>The history the top bar's undo and redo work on.</summary>
    private UndoHistory? FindHistory()
    {
        if (DataContext is not MainWindowViewModel main)
        {
            return null;
        }

        return main.GetHistory();
    }

    /// <summary>Tells the view model whether the keyboard is in the context panel or the outliner, so the top bar's undo and redo follow it.</summary>
    private void HandleEditorFocus(object? sender, RoutedEventArgs args)
    {
        MainWindowViewModel? main = DataContext as MainWindowViewModel;
        Visual? focused = args.Source as Visual;
        if (main is null || focused is null)
        {
            return;
        }

        main.Focus = FindFocus(main, focused);
    }

    private EditorFocus FindFocus(MainWindowViewModel main, Visual focused)
    {
        TabControl side = this.GetControl<TabControl>("SidePanel");
        TabControl outliner = this.GetControl<TabControl>("Outliner");
        if (side.IsVisualAncestorOf(focused))
        {
            return EditorFocus.SidePanel;
        }

        if (outliner.IsVisualAncestorOf(focused))
        {
            return EditorFocus.Outliner;
        }

        if (focused.FindAncestorOfType<EnvironmentEditorView>(true) is not null)
        {
            return EditorFocus.Day;
        }

        if (main.IsMusicDockShown && main.Music is not null && focused.FindAncestorOfType<MusicDockView>(true) is not null)
        {
            return EditorFocus.Music;
        }

        if (main.HasClipDock && focused.FindAncestorOfType<ClipDockView>(true) is not null)
        {
            return EditorFocus.Clip;
        }

        if (main.HasBlendSpace && (focused.FindAncestorOfType<BlendSpacePhasesView>(true) is not null
            || focused.FindAncestorOfType<BlendSpaceGraph>(true) is not null))
        {
            return EditorFocus.BlendSpace;
        }

        if (main.Documents.IsLevelShown && main.HasCharacterSetup && focused.FindAncestorOfType<SetupEditorView>(true) is not null)
        {
            return EditorFocus.CharacterSetup;
        }

        return EditorFocus.Document;
    }

    private void HandleOutlineDelete()
    {
        if (DataContext is MainWindowViewModel main)
        {
            main.Viewport.DeleteSelected();
        }
    }

    /// <summary>Asks whether to save or discard the unsaved scene and assets before closing, and keeps the window open on cancel.</summary>
    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (_closingDecided || DataContext is not MainWindowViewModel main || !main.HasUnsavedChanges)
        {
            return;
        }

        e.Cancel = true;
        UnsavedAssetsChoice? choice = await AskUnsaved(main.UnsavedPaths);
        switch (choice)
        {
            case UnsavedAssetsChoice.Save:
                if (!main.SaveAll())
                {
                    _reopenProject = null;
                    return;
                }

                break;
            case UnsavedAssetsChoice.Discard:
                main.DiscardAssets();
                break;
            default:
                _reopenProject = null;
                return;
        }

        _closingDecided = true;
        Close();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is MainWindowViewModel main)
        {
            AddHandler(AssetPickerView.OpenRequestedEvent, HandleOpenAsset);
            AttachSettingSearch(main);
            main.Assets.StartIndex();
            main.StartPlantTiles();
            main.AskUnsaved = AskUnsaved;
            main.Viewport.PropertyChanged += HandleViewportChanged;
            main.MaterialRequested += ShowMaterial;
            main.FlowRequested += ShowFlow;
            main.PlantRequested += ShowPlant;
            main.SetupRequested += ShowSetup;
            main.MusicRequested += ShowMusic;
            main.ReferencesRequested += ShowReferences;
            main.TextureRequested += ShowTexture;
            main.TableRequested += ShowTable;
            main.PropertyChanged += HandleMainChanged;
            Grid workspace = this.GetControl<Grid>("Workspace");
            main.Docks.AvailableHeight = workspace.Bounds.Height;
            EnvironmentEditorView dayDock = this.GetControl<EnvironmentEditorView>("DayDock");
            dayDock.CloseRequested += main.CloseDayDock;
        }
    }

    /// <summary>Starts the editor again on the project chosen with Open Project, as Unreal does, since a run loads one game's code.</summary>
    protected override void OnClosed(EventArgs e)
    {
        FinishPanelResize(this, e);
        base.OnClosed(e);
        if (DataContext is MainWindowViewModel main)
        {
            main.Assets.StopIndex();
            main.StopPlantTiles();
            EditorDocument[] open = [.. main.Documents.Documents];
            foreach (EditorDocument document in open)
            {
                main.Documents.Close(document);
            }

            main.CloseSound();
        }

        if (_reopenProject is null)
        {
            return;
        }

        string editor = Environment.ProcessPath!;
        if (Path.GetFileNameWithoutExtension(editor) == "dotnet")
        {
            editor = typeof(MainWindow).Assembly.Location;
        }

        ProcessGameLauncher launcher = new();
        launcher.Launch(editor, [_reopenProject]);
    }

    /// <summary>Shows the project picker; the project it opens replaces this one after the unsaved prompt.</summary>
    private async void HandleOpenProjectClick(object? sender, RoutedEventArgs e)
    {
        string folder = ProjectPickerViewModel.GetDefaultProjectsFolder();
        string recentFile = RecentProjects.GetDefaultFile();
        RecentProjects recent = new(recentFile);
        ProjectPickerViewModel picker = new(folder, recent, new DotnetProjectBuilder(), new TemplateProjectCreator());
        ProjectPickerWindow window = new() { DataContext = picker };
        string? chosen = null;
        picker.Opened += project =>
        {
            chosen = project.File;
            window.Close();
        };
        await window.ShowDialog(this);
        if (chosen is null)
        {
            return;
        }

        _reopenProject = chosen;
        Close();
    }

    private Task<UnsavedAssetsChoice?> AskUnsaved(IReadOnlyList<string> paths)
    {
        UnsavedAssetsDialog dialog = new(paths);
        return dialog.ShowDialog<UnsavedAssetsChoice?>(this);
    }

    /// <summary>Shows the settings page on its Project tab (the gear), opening it once.</summary>
    private void HandleProjectSettingsClick(object? sender, RoutedEventArgs e)
    {
        ShowSettings(SettingsScope.Project);
    }

    /// <summary>Shows the settings page on its Editor tab.</summary>
    private void HandleEditorSettingsClick(object? sender, RoutedEventArgs e)
    {
        ShowSettings(SettingsScope.Editor);
    }

    private void ShowSettings(SettingsScope scope)
    {
        if (DataContext is not MainWindowViewModel main)
        {
            return;
        }

        EditorDocument? open = main.Documents.Find(SettingsKey);
        if (open is null)
        {
            SettingsViewModel created = new SettingsViewModel(main.Viewport.Scene, scope);
            SettingsView view = new SettingsView();
            view.DataContext = created;
            open = new EditorDocument(SettingsKey, "Settings", view, created.Dispose, icon: "Settings");
        }
        else if (open.Content is SettingsView shownView && shownView.DataContext is SettingsViewModel shown)
        {
            shown.Choose(scope);
        }

        main.Documents.Show(open);
    }

    /// <summary>The settings page's tab.</summary>
    private const string SettingsKey = "Settings";

    /// <summary>The material editor's tab: one editor lists every material.</summary>
    private const string MaterialsKey = "Materials";

    private const string TagsKey = "Tags";

    private void HandleTagsClick(object? sender, RoutedEventArgs e)
    {
        ShowTags();
    }

    /// <summary>Shows the project's tags in their document tab, opening it once.</summary>
    private void ShowTags()
    {
        if (DataContext is not MainWindowViewModel main)
        {
            return;
        }

        EditorDocument? open = main.Documents.Find(TagsKey);
        if (open is null)
        {
            TagPickerViewModel tags = new TagPickerViewModel(TagCatalog.Current, PickNothing, KeepNothing) { IsManager = true, OpenFile = main.OpenContentFile };
            TagPickerView view = new TagPickerView();
            view.DataContext = tags;
            open = new EditorDocument(TagsKey, "Tags", view, KeepOpen, null, "Tag");
        }

        main.Documents.Show(open);
    }

    /// <summary>Shows every definition of the kind in a document tab, read again each time it is asked for.</summary>
    private void ShowTable(string kind)
    {
        if (DataContext is not MainWindowViewModel main)
        {
            return;
        }

        string key = "Table: " + kind;
        EditorDocument? open = main.Documents.Find(key);
        if (open is not null)
        {
            main.Documents.Close(open);
        }

        DefinitionTableViewModel table = main.CreateTable(kind);
        DefinitionTableView view = new DefinitionTableView();
        view.DataContext = table;
        EditorDocument created = new EditorDocument(key, table.Title + " table", view, KeepOpen, null, "Table");
        main.Documents.Show(created);
    }

    private static IReadOnlyList<string> PickNothing()
    {
        return Array.Empty<string>();
    }

    private static void KeepNothing(IReadOnlyList<string> picked)
    {
    }

    private static void KeepOpen()
    {
    }

    private void HandleMaterialsClick(object? sender, RoutedEventArgs e)
    {
        ShowMaterial(null);
    }

    /// <summary>Shows the material editor in its document tab, opening it once, and selects the material when one is given.</summary>
    private void ShowMaterial(string? path)
    {
        if (DataContext is not MainWindowViewModel main)
        {
            return;
        }

        EditorDocument? open = main.Documents.Find(MaterialsKey);
        if (open is null)
        {
            MaterialEditorViewModel created = main.CreateMaterialEditor();
            MaterialEditorView view = new() { DataContext = created };
            EditorDocument tab = new EditorDocument(MaterialsKey, "Materials", view, created.Dispose, created.SaveCommand, "Materials");
            tab.SelectedFile = created.SelectedMaterial;
            tab.History = created.History;
            created.PropertyChanged += FollowSelection;
            open = tab;

            void FollowSelection(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
            {
                if (args.PropertyName == nameof(MaterialEditorViewModel.SelectedMaterial))
                {
                    tab.SelectedFile = created.SelectedMaterial;
                    tab.History = created.History;
                }
            }
        }

        main.Documents.Show(open);
        if (path is not null && open.Content is MaterialEditorView { DataContext: MaterialEditorViewModel editor })
        {
            editor.SelectedMaterial = path;
        }
    }

    /// <summary>Shows the graph in its file's document tab, opening one unless the file has one already.</summary>
    private void ShowFlow(string path, FlowGraphViewModel graph)
    {
        if (DataContext is not MainWindowViewModel main)
        {
            return;
        }

        if (main.Documents.Find(path) is { Content: FlowEditorView open } document)
        {
            open.DataContext = graph;
            if (document.Side is Control shownSide)
            {
                shownSide.DataContext = graph;
            }

            return;
        }

        FlowEditorView view = new() { DataContext = graph, History = main.GetFlowHistory(path) };
        FlowSideView side = new() { DataContext = graph };
        EditorDocument created = new(path, graph.Title, view, () => main.CloseFlow(path), icon: "Flow") { Side = side, IsFile = true, History = view.History };
        main.Documents.Show(created);
    }

    /// <summary>Shows the setup in its file's document tab, opening one unless the file has one already.</summary>
    private void ShowSetup(string path, SetupEditorViewModel editor)
    {
        if (DataContext is not MainWindowViewModel main)
        {
            return;
        }

        if (main.Documents.Find(path) is { Content: SetupEditorView open } document)
        {
            open.DataContext = editor;
            if (document.Side is Control shownSide)
            {
                shownSide.DataContext = editor;
            }

            return;
        }

        SetupEditorView view = new() { DataContext = editor, History = main.GetSetupHistory(path) };
        view.ReplayFolder = static () => MainWindowViewModel.ReplayFolder;
        view.Status = text => main.Viewport.Status = text;
        SetupSideView side = new() { DataContext = editor };
        EditorDocument created = new(path, editor.Title, view, () => main.CloseSetup(path), icon: "Network") { Side = side, IsFile = true, History = view.History };
        main.Documents.Show(created);
    }

    /// <summary>The references' tab: one tab shows one file's references at a time.</summary>
    private const string ReferencesKey = "References";

    /// <summary>Shows the file's references in their tab, opening it once; an open tab puts the file in the middle.</summary>
    private void ShowReferences(string path, Func<ReferenceGraphViewModel> create)
    {
        if (DataContext is not MainWindowViewModel main)
        {
            return;
        }

        if (main.Documents.Find(ReferencesKey) is { Content: ReferenceGraphView { DataContext: ReferenceGraphViewModel shown } } open)
        {
            shown.Center(path);
            main.Documents.Show(open);
            return;
        }

        ReferenceGraphViewModel graph = create();
        ReferenceGraphView view = new() { DataContext = graph };
        ReferenceSideView side = new() { DataContext = graph };
        EditorDocument created = new(ReferencesKey, "References: " + graph.Title, view, graph.Close, icon: "References") { Side = side };
        graph.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(ReferenceGraphViewModel.Title))
            {
                created.Title = "References: " + graph.Title;
            }
        };
        main.Documents.Show(created);
    }

    /// <summary>Shows the texture's settings in its file's document tab.</summary>
    private void ShowTexture(TextureEditorViewModel editor)
    {
        if (DataContext is not MainWindowViewModel main)
        {
            return;
        }

        if (main.Documents.Find(editor.Path) is { } open)
        {
            editor.Dispose();
            main.Documents.Show(open);
            return;
        }

        TextureEditorView view = new() { DataContext = editor };
        EditorDocument created = new(editor.Path, editor.Heading, view, editor.Dispose, editor.SaveCommand, "Texture") { IsFile = true, History = editor.History };
        main.Documents.Show(created);
    }

    /// <summary>Shows the music cue in its file's document tab, opening one unless the file has one already.</summary>
    private void ShowMusic(string path, MusicEditorViewModel editor)
    {
        if (DataContext is not MainWindowViewModel main)
        {
            return;
        }

        if (main.Documents.Find(path) is { Content: MusicEditorView open } document)
        {
            if (open.DataContext is MusicEditorViewModel previous)
            {
                previous.Dispose();
            }

            open.DataContext = editor;
            if (document.Side is Control shownSide)
            {
                shownSide.DataContext = editor;
            }

            return;
        }

        MusicEditorView view = new() { DataContext = editor };
        MusicSideView side = new() { DataContext = editor };
        EditorDocument created = new(path, editor.Title, view, () => CloseMusic(main, view, path), icon: editor.Icon) { Side = side, IsFile = true, History = main.GetMusicHistory(path) };
        main.Documents.Show(created);
    }

    private static void CloseMusic(MainWindowViewModel main, MusicEditorView view, string path)
    {
        if (view.DataContext is MusicEditorViewModel editor)
        {
            editor.Dispose();
        }

        main.CloseMusic(path);
    }

    /// <summary>
    /// Asks for the next frame while a music editor is open, shown or not: the preview's clock runs with the frames drawn, so the
    /// music plays on while the level is shown, and a timer would wait behind everything else the window does.
    /// </summary>
    private void RequestMusicFrame()
    {
        if (_musicFrameRequested || DataContext is not MainWindowViewModel { HasMusic: true })
        {
            _lastMusicFrame = null;
            return;
        }

        _musicFrameRequested = true;
        RequestAnimationFrame(HandleMusicFrame);
    }

    private void HandleMusicFrame(TimeSpan time)
    {
        _musicFrameRequested = false;
        if (_lastMusicFrame is { } last && DataContext is MainWindowViewModel main)
        {
            TimeSpan elapsed = time - last;
            main.TickMusic(elapsed);
        }

        _lastMusicFrame = time;
        RequestMusicFrame();
    }

    /// <summary>The setup shown beside the character is undone through its file's history.</summary>
    private void HandleMainChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainWindowViewModel.HasUnsavedChanges) && DataContext is MainWindowViewModel { HasUnsavedChanges: false })
        {
            Button button = this.GetControl<Button>("UnsavedFiles");
            button.Flyout?.Hide();
        }

        if (e.PropertyName == nameof(MainWindowViewModel.IsContentOpen))
        {
            Dispatcher.UIThread.Post(FocusDrawer, DispatcherPriority.Loaded);
        }

        if (e.PropertyName == nameof(MainWindowViewModel.Music))
        {
            RequestMusicFrame();
        }

        if (e.PropertyName != nameof(MainWindowViewModel.CharacterSetup) || sender is not MainWindowViewModel main || main.CharacterSetup is not { } setup)
        {
            return;
        }

        SetupEditorView view = this.GetControl<SetupEditorView>("CharacterSetupView");
        view.History = main.GetSetupHistory(setup.Path);
        view.ReplayFolder = static () => MainWindowViewModel.ReplayFolder;
        view.Status = text => main.Viewport.Status = text;
    }

    private void FocusDrawer()
    {
        MainWindowViewModel? main = DataContext as MainWindowViewModel;
        if (main is null || main.Viewport.IsCaptured)
        {
            return;
        }

        if (main.Docks.Content.IsShown)
        {
            AssetBrowserView drawer = this.GetControl<AssetBrowserView>("ContentDrawer");
            SearchBox search = drawer.GetControl<SearchBox>("FileSearch");
            search.Focus();
            search.SelectAll();
        }
        else if (!main.IsContentOpen && main.Documents.IsLevelShown && FocusManager?.GetFocusedElement() is null)
        {
            ViewportControl viewport = this.GetControl<ViewportControl>("Viewport");
            viewport.Focus();
        }
    }

    /// <summary>A played game takes the keys: the viewport gets the focus as play starts.</summary>
    private void HandleViewportChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ViewportViewModel.IsPlaying) || DataContext is not MainWindowViewModel main || !main.Viewport.IsPlaying)
        {
            return;
        }

        ViewportControl viewport = this.GetControl<ViewportControl>("Viewport");
        viewport.Focus();
    }

    private void HandleOpenAsset(object? sender, OpenAssetEventArgs e)
    {
        if (DataContext is MainWindowViewModel main)
        {
            main.OpenContentFile(e.Path);
        }

        e.Handled = true;
    }
}
