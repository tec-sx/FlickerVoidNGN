using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;

using Straylight.Editor.Assets;
using Straylight.Editor.Assets.References;
using Straylight.Editor.Assets.Textures;
using Straylight.Editor.Core.Setups;
using Straylight.Editor.Setups;
using Straylight.Editor.Assets.Characters;
using Straylight.Editor.Assets.Models;
using Straylight.Editor.Controls;
using Straylight.Editor.Core.Environments;
using Straylight.Editor.Core.Flows;
using Straylight.Editor.Core.Menus;
using Straylight.Editor.Core.Music;
using Straylight.Editor.Core.Settings;
using Straylight.Editor.Core.Undo;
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
using Straylight.Editor.Textures;
using Straylight.Editor.Viewports;

namespace Straylight.Editor;

/// <summary>The editor's main window: the top bar, the scene view, the content drawer, the inspector over the outliner and the bottom strip.</summary>
public sealed partial class MainWindow : Window
{
    private bool _closingDecided;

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
            HandleMeshKeys(editing.Viewport.MeshTools, e);
            HandleBuildingKeys(editing.Viewport, e);
        }
    }

    /// <summary>While a building is drawn, Escape takes a step back and Enter closes or keeps it, wherever the keyboard is.</summary>
    private static void HandleBuildingKeys(ViewportViewModel viewport, KeyEventArgs e)
    {
        if (e.Handled || viewport.BuildingDraw is null || e.Source is TextBox)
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

    /// <summary>
    /// Escape cancels a mesh tool waiting for Apply (or puts down one chosen on the rail) and Enter applies it, wherever the keyboard
    /// is, as a click on the rail or the Tool tab takes it from the viewport; Enter in a text box still sets its number first.
    /// </summary>
    private static void HandleMeshKeys(MeshToolsViewModel tools, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (tools.IsDragging)
            {
                tools.CancelDrag();
                e.Handled = true;
            }
            else if (tools.Disarm())
            {
                e.Handled = true;
            }

            return;
        }

        if (e.Key == Key.Enter && tools.IsDragging && e.Source is not TextBox)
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
        choices.Insert(first, new MenuChoice("Project settings", () => HandleProjectSettingsClick(null, new RoutedEventArgs()), "Commands", "Settings"));
        choices.Insert(first, new MenuChoice("Editor settings", () => HandleEditorSettingsClick(null, new RoutedEventArgs()), "Commands", "Keyboard"));
        SearchMenu.ShowPalette(this, choices);
    }

    private readonly ImportPopupPlacement _importPlacement;
    private readonly ImportPopupPlacement _newCharacterPlacement;

    public MainWindow()
    {
        AvaloniaXamlLoader.Load(this);
        this.GetControl<SceneTreeView>("SceneTree").DeleteRequested += HandleOutlineDelete;
        this.GetControl<EntityTreeView>("EntityTree").DeleteRequested += HandleOutlineDelete;
        UndoShortcuts.Attach(this, FindHistory);
        AddHandler(KeyDownEvent, HandlePaletteKeyDown, RoutingStrategies.Tunnel);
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

        TrackSidePanelFocus();
        return main.GetHistory();
    }

    /// <summary>Tells the view model whether the keyboard is in the context panel or the outliner, so the top bar's undo and redo follow it.</summary>
    private void TrackSidePanelFocus()
    {
        if (DataContext is not MainWindowViewModel main)
        {
            return;
        }

        TabControl side = this.GetControl<TabControl>("SidePanel");
        Visual? focused = null;
        if (FocusManager is not null)
        {
            focused = FocusManager.GetFocusedElement() as Visual;
        }

        TabControl outliner = this.GetControl<TabControl>("Outliner");
        main.SidePanelFocused = focused is not null && side.IsVisualAncestorOf(focused);
        main.OutlinerFocused = focused is not null && outliner.IsVisualAncestorOf(focused);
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
                main.SaveAll();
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
            main.AskUnsaved = AskUnsaved;
            main.Viewport.PropertyChanged += HandleViewportChanged;
            main.EnvironmentRequested += ShowEnvironment;
            main.MaterialRequested += ShowMaterial;
            main.FlowRequested += ShowFlow;
            main.SetupRequested += ShowSetup;
            main.MusicRequested += ShowMusic;
            main.ReferencesRequested += ShowReferences;
            main.TextureRequested += ShowTexture;
            main.PropertyChanged += HandleMainChanged;
            EnvironmentEditorView dayDock = this.GetControl<EnvironmentEditorView>("DayDock");
            dayDock.CloseRequested += main.CloseDayDock;
        }
    }

    /// <summary>Shows the environment in the Day dock under the viewport, undone through its file's history.</summary>
    private void ShowEnvironment(string path, EnvironmentEditorViewModel editor)
    {
        MainWindowViewModel? main = DataContext as MainWindowViewModel;
        if (main is null)
        {
            return;
        }

        EnvironmentEditorView dock = this.GetControl<EnvironmentEditorView>("DayDock");
        dock.History = main.GetEnvironmentHistory(path);
    }

    /// <summary>Starts the editor again on the project chosen with Open Project, as Unreal does, since a run loads one game's code.</summary>
    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        if (DataContext is MainWindowViewModel main)
        {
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
            open = new EditorDocument(MaterialsKey, "Materials", view, created.Dispose, created.SaveCommand, "Materials");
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

            main.Documents.Show(document);
            return;
        }

        FlowEditorView view = new() { DataContext = graph, History = main.GetFlowHistory(path) };
        FlowSideView side = new() { DataContext = graph };
        EditorDocument created = new(path, graph.Title, view, () => main.CloseFlow(path), icon: "Flow") { Side = side };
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

            main.Documents.Show(document);
            return;
        }

        SetupEditorView view = new() { DataContext = editor, History = main.GetSetupHistory(path) };
        view.ReplayFolder = static () => MainWindowViewModel.ReplayFolder;
        view.Status = text => main.Viewport.Status = text;
        SetupSideView side = new() { DataContext = editor };
        EditorDocument created = new(path, editor.Title, view, () => main.CloseSetup(path), icon: "Network") { Side = side };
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
        UndoShortcuts.Attach(view, () => editor.History);
        EditorDocument created = new(editor.Path, editor.Heading, view, editor.Dispose, editor.SaveCommand, "Texture");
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

            main.Documents.Show(document);
            return;
        }

        MusicEditorView view = new() { DataContext = editor, History = main.GetMusicHistory(path) };
        MusicSideView side = new() { DataContext = editor };
        EditorDocument created = new(path, editor.Title, view, () => CloseMusic(main, view, path), icon: editor.Icon) { Side = side };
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
