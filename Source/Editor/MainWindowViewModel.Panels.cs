using System.ComponentModel;
using System.Windows.Input;

using Avalonia.Controls;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Assets;
using Straylight.Editor.Core.Menus;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Viewports;
using Straylight.Editor.Persistence.Layout;

using Straylight.Editor.Viewports;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor;

public sealed partial class MainWindowViewModel
{
    /// <summary>The context panel's index when it shows nothing.</summary>
    public const int NoTab = -1;

    /// <summary>The context panel's Inspector tab, shown while an entity is selected.</summary>
    public const int InspectorTab = 0;

    /// <summary>The context panel's Character tab, shown while the Character Tool makes a character.</summary>
    public const int CharacterTab = 2;

    /// <summary>The context panel's Preset tab, shown while the clip dock's Compression tab has a preset chosen.</summary>
    public const int PresetTab = 3;

    /// <summary>The context panel's Clip tab, shown while the Character Tool's explorer has a clip chosen.</summary>
    public const int ClipTab = 4;

    /// <summary>The context panel's Blend space tab, shown while the Character Tool's explorer has a blend space chosen.</summary>
    public const int BlendSpaceTab = 5;

    /// <summary>The context panel's Tool tab, shown while a solid is entered in place: the numbers of the tool in hand.</summary>
    public const int ToolTab = 7;

    /// <summary>The context panel's tab of the creation being made on its stage.</summary>
    public const int CreationTab = 8;

    /// <summary>The outliner's Scene tab.</summary>
    public const int SceneTab = 0;

    /// <summary>The outliner's Entity tab, the selection's whole tree.</summary>
    public const int EntityTab = 1;

    /// <summary>The outliner's View tab: what the viewport draws.</summary>
    public const int ViewTab = 2;

    /// <summary>The outliner's creator tab: the creation's parts, or the character's explorer in the Character Tool.</summary>
    public const int PartsTab = 3;

    /// <summary>The outliner's tab of the building entered: its rooms, walls and openings.</summary>
    public const int BuildingPartsTab = 4;

    private const int UpperRow = 0;
    private const int LowerRow = 2;

    /// <summary>The context panel's tabs that have something to show, the one shown last at the end.</summary>
    private readonly List<int> _contextTabs = [];

    private readonly EditorLayout? _layout;

    internal void BeginPanelResize()
    {
        _layout?.BeginResize();
    }

    internal void EndPanelResize()
    {
        try
        {
            _layout?.EndResize();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Viewport.Warn("Could not save panel sizes: " + error.Message);
        }
    }

    /// <summary>The context panel's tab in front, or <see cref="NoTab"/>.</summary>
    [ObservableProperty]
    public partial int SideTab { get; set; } = NoTab;

    /// <summary>The outliner's tab in front.</summary>
    [ObservableProperty]
    public partial int OutlinerTab { get; set; }

    public bool ShowsInspector => _contextTabs.Contains(InspectorTab);

    public bool ShowsCharacter => _contextTabs.Contains(CharacterTab);

    public bool ShowsPreset => _contextTabs.Contains(PresetTab);

    public bool ShowsClip => _contextTabs.Contains(ClipTab);

    public bool ShowsBlendSpace => _contextTabs.Contains(BlendSpaceTab);

    public bool ShowsTool => _contextTabs.Contains(ToolTab);

    /// <summary>Whether the context panel shows anything; when not, it says how to fill it.</summary>
    public bool HasContext => _contextTabs.Count > 0;

    /// <summary>The side column's row the context panel takes: the upper one unless the panels are swapped.</summary>
    public int ContextRow => PanelsSwapped ? LowerRow : UpperRow;

    /// <summary>The side column's row the outliner takes.</summary>
    public int OutlinerRow => PanelsSwapped ? UpperRow : LowerRow;

    private bool PanelsSwapped => _layout?.PanelsSwapped ?? _swapped;

    private bool _swapped;

    /// <summary>Puts the outliner over the context panel, or back under it, and remembers it for the next run.</summary>
    [RelayCommand]
    public void SwapPanels()
    {
        bool swapped = !PanelsSwapped;
        _swapped = swapped;
        if (_layout is not null)
        {
            _layout.PanelsSwapped = swapped;
        }

        OnPropertyChanged(nameof(ContextRow));
        OnPropertyChanged(nameof(OutlinerRow));
    }

    public DockLayout Docks { get; } = new DockLayout();

    [ObservableProperty]
    public partial bool IsContentPinned { get; set; }

    /// <summary>Only a pinned drawer is restored next run.</summary>
    [ObservableProperty]
    public partial bool IsContentOpen { get; set; }

    /// <summary>The content drawer's height, dragged by its top edge and remembered for the next run.</summary>
    [ObservableProperty]
    public partial double ContentHeight { get; set; } = EditorLayout.DefaultContentHeight;

    /// <summary>The Day dock's height, dragged by its top edge and remembered for the next run.</summary>
    [ObservableProperty]
    public partial double DayDockHeight { get; set; } = EditorLayout.DefaultDayDockHeight;

    /// <summary>The side column's width, dragged by its left edge and remembered for the next run.</summary>
    [ObservableProperty]
    public partial GridLength SideWidth { get; set; } = new(EditorLayout.DefaultSideWidth);

    /// <summary>Takes the drawer's state and the panels' sizes the last run left.</summary>
    private void RestoreLayout()
    {
        if (_layout is null)
        {
            return;
        }

        IsContentPinned = _layout.ContentOpen;
        IsContentOpen = _layout.ContentOpen;
        ContentHeight = _layout.ContentHeight;
        DayDockHeight = _layout.DayDockHeight;
        SideWidth = new GridLength(_layout.SideWidth);
    }

    private void UpdateDocks(object? sender, PropertyChangedEventArgs args)
    {
        switch (args.PropertyName)
        {
            case nameof(IsContentOpen):
            case nameof(IsContentPinned):
            case nameof(ContentHeight):
                bool restore = IsContentOpen && IsContentPinned;
                if (_layout is not null && _layout.ContentOpen != restore)
                {
                    _layout.ContentOpen = restore;
                }

                Docks.Update(Docks.Content, IsContentOpen, ContentHeight, !IsContentPinned);
                break;
            case nameof(IsDayDockOpen):
            case nameof(DayDockHeight):
                Docks.Update(Docks.Day, IsDayDockOpen, DayDockHeight);
                break;
            case nameof(IsMusicDockShown):
                UpdateMusicDock();
                break;
            case nameof(HasClipDock):
            case nameof(HasBlendSpace):
            case nameof(ClipDockHeight):
                Docks.Update(Docks.Clip, HasClipDock, ClipDockHeight);
                Docks.Update(Docks.Phases, HasBlendSpace, ClipDockHeight);
                break;
        }
    }

    private void UpdateMusicDock()
    {
        double height = Music?.DockHeight ?? EditorLayout.DefaultMusicDockHeight;
        Docks.Update(Docks.Music, IsMusicDockShown, height);
    }

    partial void OnContentHeightChanged(double value)
    {
        if (_layout is not null && _layout.ContentHeight != value)
        {
            _layout.ContentHeight = value;
        }
    }

    partial void OnDayDockHeightChanged(double value)
    {
        if (_layout is not null && _layout.DayDockHeight != value)
        {
            _layout.DayDockHeight = value;
        }
    }

    partial void OnSideWidthChanged(GridLength value)
    {
        if (_layout is not null && value.IsAbsolute && _layout.SideWidth != value.Value)
        {
            _layout.SideWidth = value.Value;
        }
    }

    /// <summary>
    /// What the command palette (Ctrl+K) offers: the commands, each with its key, and, found only by searching, every content file
    /// (opened as a double-click would) and every entity of the level (selected).
    /// </summary>
    public IReadOnlyList<MenuChoice> PaletteChoices
    {
        get
        {
            List<MenuChoice> choices =
            [
                new("Compile", () => _ = Compile(), "Commands", "Code", "Ctrl+Alt+F11"),
                new("Edit the day's light", ToggleDayDock, "Commands", "Sun", Detail: "opens the Day dock"),
                new("References", ShowSelectedReferences, "Commands", "References", "Alt+Shift+R"),
                new("Open or close the content drawer", ToggleContent, "View", "Folder", "Ctrl+Space"),
                new("Swap the outliner and the context panel", SwapPanels, "View", "Swap"),
            ];
            if (Viewport.IsPlaying)
            {
                MenuChoice stop = new MenuChoice("Stop", Play, "Commands", "Stop", "Shift+Escape");
                choices.Insert(0, stop);
            }
            else
            {
                string saved = HasUnsavedChanges ? "Saved scene, excluding unsaved scene edits" : "Saved scene";
                string target = IsPlayStandalone ? "Standalone: " + saved : "In editor: current scene";
                MenuChoice play = new MenuChoice("Play", Play, "Commands", "Play", "F5", target);
                MenuChoice inEditor = new MenuChoice("Play: In editor", PlayInEditor, "Commands", "GameView", Detail: "Current scene");
                MenuChoice standalone = new MenuChoice("Play: Standalone", PlayStandalone, "Commands", "OpenExternal", Detail: saved);
                choices.Insert(0, play);
                choices.Insert(1, inEditor);
                choices.Insert(2, standalone);
            }

            if (CanSaveShown())
            {
                choices.Add(new MenuChoice("Save", SaveShown, "Commands", "Save", "Ctrl+S"));
            }

            if (HasUnsaved)
            {
                choices.Add(new MenuChoice("Save assets", SaveAssets, "Commands", "SaveAssets", "Ctrl+Shift+S"));
            }

            if (HasUnsavedChanges)
            {
                choices.Add(new MenuChoice("Save All", SaveEverything, "Commands", "SaveAssets"));
            }

            AddHistoryChoices(choices);
            Viewport.AddLandscapeChoices(choices);
            Viewport.AddPaintChoices(choices);
            Viewport.AddSensesChoices(choices);
            IReadOnlyList<MenuChoice> setup = FindSetupChoices();
            choices.InsertRange(0, setup);
            AddSettingChoices(choices);

            EditorScene scene = Viewport.Scene;
            foreach (Entity entity in scene.Entities)
            {
                Entity found = entity;
                string icon = SceneIcons.For(entity);
                string? place = scene.GetFolder(entity);
                if (place is not null)
                {
                    place = place.Replace("/", " / ");
                }

                choices.Add(new MenuChoice(entity.Name, () => scene.Selection.Select(found), "Entities", icon, Detail: place, SearchOnly: true));
            }

            return choices;
        }
    }

    internal IReadOnlyList<MenuChoice> SearchFiles(string text)
    {
        List<MenuChoice> choices = new List<MenuChoice>();
        string search = "Content".Equals(text, StringComparison.OrdinalIgnoreCase) ? "" : text;
        IReadOnlyList<AssetEntry> files = Assets.FindFiles(search);
        foreach (AssetEntry asset in files)
        {
            string path = asset.Path;
            int slash = path.LastIndexOf('/');
            string? folder = slash < 0 ? null : path.Substring(0, slash);
            string file = Path.GetFileName(path);
            MenuChoice choice = new MenuChoice(file, Open, "Content", asset.Type.Icon, Detail: folder, SearchOnly: true);
            choices.Add(choice);

            void Open()
            {
                OpenContentFile(path);
            }
        }

        return choices;
    }

    /// <summary>
    /// Ctrl+S saves the active viewport mode, the tab's own document, or the assets for a tab saved with them.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanSaveShown))]
    public void SaveShown()
    {
        if (!CanSaveShown())
        {
            return;
        }

        ICommand? save = Documents.Selected?.Save;
        if (save is not null)
        {
            save.Execute(null);
        }
        else if (Documents.IsLevelShown)
        {
            Viewport.Save();
        }
        else
        {
            SaveAssets();
        }
    }

    private bool CanSaveShown()
    {
        ICommand? save = Documents.Selected?.Save;
        if (save is not null)
        {
            return save.CanExecute(null);
        }

        return Documents.IsLevelShown || HasUnsaved;
    }

    /// <summary>Opens or closes the content drawer (Ctrl+Space).</summary>
    [RelayCommand]
    public void ToggleContent()
    {
        if (IsContentOpen && !Docks.Content.IsShown)
        {
            Docks.Selected = Docks.Content;
        }
        else if (!IsContentOpen || !Assets.IsBusyInDrawer)
        {
            IsContentOpen = !IsContentOpen;
        }
    }

    public bool EscapeContent()
    {
        if (!IsContentOpen || IsContentPinned || Assets.IsBusyInDrawer)
        {
            return false;
        }

        if (!string.IsNullOrEmpty(Assets.SearchText))
        {
            Assets.SearchText = string.Empty;
        }
        else
        {
            IsContentOpen = false;
        }

        return true;
    }

    public void DismissTemporaryContent()
    {
        if (IsContentOpen && !IsContentPinned && !Assets.IsBusyInDrawer)
        {
            IsContentOpen = false;
        }
    }

    partial void OnSideTabChanged(int value) => WatchHistory();

    partial void OnOutlinerTabChanged(int value) => WatchHistory();

    /// <summary>Gives the context panel the tab and brings it in front.</summary>
    private void ShowContext(int tab)
    {
        _contextTabs.Remove(tab);
        _contextTabs.Add(tab);
        NotifyContext();
        SideTab = tab;
    }

    /// <summary>Takes the tab out of the context panel, bringing back the one shown before it.</summary>
    private void HideContext(int tab)
    {
        if (!_contextTabs.Remove(tab))
        {
            return;
        }

        NotifyContext();
        if (SideTab != tab)
        {
            return;
        }

        if (_contextTabs.Count > 0)
        {
            SideTab = _contextTabs[^1];
        }
        else
        {
            SideTab = NoTab;
        }
    }

    private void NotifyContext()
    {
        OnPropertyChanged(nameof(ShowsInspector));
        OnPropertyChanged(nameof(ShowsData));
        OnPropertyChanged(nameof(ShowsCharacter));
        OnPropertyChanged(nameof(ShowsPreset));
        OnPropertyChanged(nameof(ShowsClip));
        OnPropertyChanged(nameof(ShowsBlendSpace));
        OnPropertyChanged(nameof(ShowsSetup));
        OnPropertyChanged(nameof(ShowsTool));
        OnPropertyChanged(nameof(ShowsCreation));
        OnPropertyChanged(nameof(HasContext));
    }

    /// <summary>The Tool tab comes in front while a solid is entered in place, and goes when it is left.</summary>
    private void HandleMeshToolsChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MeshToolsViewModel.HasToolOptions))
        {
            return;
        }

        UpdateToolTab();
    }

    /// <summary>The Tool tab is in front while a solid or a building is entered or a building is drawn, and goes when they end.</summary>
    private void UpdateToolTab()
    {
        bool wanted = Viewport.MeshTools.HasToolOptions || Viewport.ArchitectTools.HasToolOptions || (Viewport.ToolMode is not null && !Viewport.IsCreating);
        if (wanted == ShowsTool)
        {
            return;
        }

        if (wanted)
        {
            ShowContext(ToolTab);
        }
        else
        {
            HideContext(ToolTab);
            Inspector.Reread();
        }
    }

    /// <summary>Shows the inspector while an entity is selected, in front when the selection changes to one.</summary>
    private void HandleSelectionChanged()
    {
        if (Viewport.Selection.Selected is not null)
        {
            ShowContext(InspectorTab);
        }
        else
        {
            HideContext(InspectorTab);
        }

        ShowModeTool();
    }

    /// <summary>A mode's tool in hand keeps its panel in front of the inspector of what it draws.</summary>
    private void ShowModeTool()
    {
        ToolMode? mode = Viewport.ToolMode;
        if (ShowsTool && mode is not null && mode.Tool is not null)
        {
            ShowContext(ToolTab);
        }
    }
}
