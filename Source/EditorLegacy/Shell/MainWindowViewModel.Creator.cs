using System.ComponentModel;

using Arch.Core;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Avalonia.Media;

using FlickerVoid.EditorLegacy.Assets.Blender;
using FlickerVoid.EditorLegacy.Assets.Buildings;
using FlickerVoid.EditorLegacy.Assets.Props;
using FlickerVoid.EditorLegacy.Assets.Creators;
using FlickerVoid.EditorLegacy.Assets.Foliage;
using FlickerVoid.EditorLegacy.Assets.Vehicles;
using FlickerVoid.EditorLegacy.Buildings;
using FlickerVoid.EditorLegacy.Core.Buildings;
using FlickerVoid.EditorLegacy.Core.Creators;
using FlickerVoid.EditorLegacy.Core.Meshes.Doors;
using FlickerVoid.EditorLegacy.Core.Scenes;
using FlickerVoid.EditorLegacy.Core.Undo;
using FlickerVoid.EngineLegacy.Buildings;
using FlickerVoid.EngineLegacy.Props;
using FlickerVoid.EngineLegacy.Foliage;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Solids;
using FlickerVoid.EngineLegacy.Vehicles;

namespace FlickerVoid.EditorLegacy;

public sealed partial class MainWindowViewModel
{
    /// <summary>The creator's panel while a vehicle, a building or foliage is made, else null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CreatorKind))]
    [NotifyPropertyChangedFor(nameof(CreatorIcon))]
    public partial CreatorPanelViewModel? CreatorPanel { get; private set; }

    /// <summary>What is being made, as the context panel's tab names it: Vehicle, Building, Foliage.</summary>
    public string CreatorKind => CreatorPanel?.Kind ?? "";

    public Geometry CreatorIcon
    {
        get
        {
            if (Character is not null)
            {
                return LucideIcons.Character;
            }

            if (CreatorPanel is BuildingPanelViewModel)
            {
                return LucideIcons.Building;
            }

            if (CreatorPanel is FoliagePanelViewModel)
            {
                return LucideIcons.Tree;
            }

            if (CreatorPanel is PropPanelViewModel)
            {
                return LucideIcons.Prop;
            }

            if (Viewport.Creator?.Placement == CreatorPlacement.Piece)
            {
                return LucideIcons.Cube;
            }

            return LucideIcons.Vehicle;
        }
    }

    partial void OnCreatorPanelChanged(CreatorPanelViewModel? oldValue, CreatorPanelViewModel? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.PropertyChanged -= HandleCreatorPanelChanged;
        }

        if (newValue is not null)
        {
            newValue.PropertyChanged += HandleCreatorPanelChanged;
        }

        OnPropertyChanged(nameof(CreatorParts));
        OnPropertyChanged(nameof(CreatorNodes));
        OnPropertyChanged(nameof(ShowsBuildingParts));
        OnPropertyChanged(nameof(CreatorNode));
    }

    private void HandleCreatorPanelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CreatorPanelViewModel.Parts))
        {
            OnPropertyChanged(nameof(CreatorParts));
            OnPropertyChanged(nameof(IsCreatorUnsaved));
        }

        if (e.PropertyName == nameof(BuildingPanelViewModel.Nodes))
        {
            OnPropertyChanged(nameof(CreatorNodes));
            OnPropertyChanged(nameof(CreatorNode));
        }
    }

    /// <summary>A building's parts as a tree, for the outliner's Parts tab; empty for other creations.</summary>
    public IReadOnlyList<BuildingNode> CreatorNodes => (CreatorPanel as BuildingPanelViewModel)?.Nodes ?? [];

    /// <summary>Whether the Parts tab shows a building's tree rather than a list of part ids.</summary>
    public bool ShowsBuildingParts => CreatorPanel is BuildingPanelViewModel;

    /// <summary>The line of the building's tree that stands for what is picked in its plan, or null; choosing one picks it.</summary>
    public BuildingNode? CreatorNode
    {
        get
        {
            if (Viewport.Building?.Editor.Picked is not { } pick)
            {
                return null;
            }

            return CreatorNodes.FirstOrDefault(node => node.Pick == pick);
        }
        set
        {
            if (Viewport.Building is not { } plan || value is null)
            {
                return;
            }

            if (value.Pick is { } pick)
            {
                plan.Editor.Pick(pick);
            }

            if (value.PartId is { } part)
            {
                Viewport.Creator?.SelectPart(part);
            }
        }
    }

    /// <summary>The scene the creation is made from, as the breadcrumb starts: Main.</summary>
    public string CreatorScene => Path.GetFileNameWithoutExtension(Viewport.Scene.ScenePath ?? "Scene");

    /// <summary>The creation's file name, as the breadcrumb ends: Inn.fvbuilding.</summary>
    public string CreatorFileName => Path.GetFileName(Viewport.CreatorFile ?? "");

    /// <summary>Whether the creation's file has unsaved edits, as the breadcrumb's dot shows.</summary>
    public bool IsCreatorUnsaved => (Viewport.CreatorFile is { } file && _content.IsUnsaved(file)) || IsCharacterUnsaved();

    private void HandleBuildingPicked() => OnPropertyChanged(nameof(CreatorNode));

    /// <summary>The ids of the creation's parts, for the outliner's Parts tab; empty in the scene.</summary>
    public IReadOnlyList<string> CreatorParts => CreatorPanel?.Parts ?? [];

    /// <summary>The part selected in the Parts tab and the viewport alike, or null.</summary>
    public string? CreatorPart
    {
        get => Viewport.Creator?.SelectedPart;
        set => Viewport.Creator?.SelectPart(value);
    }

    /// <summary>The file of the creation being made, marked with an asterisk when it has unsaved edits; empty in the scene.</summary>
    public string CreatorHeading
    {
        get
        {
            if (Viewport.CreatorFile is not { } file)
            {
                return "";
            }

            if (_content.IsUnsaved(file))
            {
                return $"{file} *";
            }

            return file;
        }
    }

    /// <summary>
    /// Carries on making the placed creation in a copy of its file: the copy takes the unsaved edits, the first file goes back to how
    /// it was saved, and the placed entity names the copy.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanDuplicateAndEdit))]
    public void DuplicateAndEdit()
    {
        if (Viewport.Creator is not { Placement: CreatorPlacement.InPlace } creator || Viewport.CreatorFile is not { } file)
        {
            return;
        }

        if (Assets.Reveal(file) is null)
        {
            Viewport.Status = $"{file} is not in the content folder.";
            return;
        }

        Assets.Duplicate();
        if (Assets.SelectedAsset is not { } duplicated || duplicated.Path == file)
        {
            Viewport.Status = $"Can't duplicate {file}. {Assets.Status}";
            return;
        }

        string copy = duplicated.Path;
        Entity placed = creator.Root;
        Viewport.LeaveCreator();
        if (_content.IsUnsaved(file))
        {
            byte[] edited = _content.Read(file);
            _content.Edit(copy, edited);
            _content.Discard(file);
        }

        if (IsBuilding(copy))
        {
            Building building = new() { File = copy };
            Viewport.Scene.SetComponent(placed, building);
        }
        else if (IsProp(copy))
        {
            Prop prop = new() { File = copy };
            Viewport.Scene.SetComponent(placed, prop);
        }
        else if (IsFoliage(copy))
        {
            Plant plant = new() { File = copy };
            Viewport.Scene.SetComponent(placed, plant);
        }
        else
        {
            Vehicle vehicle = new() { File = copy };
            Viewport.Scene.SetComponent(placed, vehicle);
        }

        EditCreation(placed, copy);
    }

    private bool CanDuplicateAndEdit() => Viewport.Creator?.Placement == CreatorPlacement.InPlace;

    /// <summary>
    /// Shapes a greybox of the level in place, as a double-click on it asks: the rest of the level greys, its mesh is entered at
    /// once, and undo, redo and save stay the level's.
    /// </summary>
    private void ShapePiece(Entity piece)
    {
        EditorScene scene = Viewport.Scene;
        string name = "Greybox";
        if (scene.Game.World.TryGet(piece, out EntityName named))
        {
            name = named.Value;
        }

        Viewport.LeaveCreator();
        CreatorMode creator = CreatorMode.Piece(scene, Viewport.Camera, piece);
        Viewport.EnterCreator(creator, name);
        creator.EnterMesh();
        Viewport.Status = $"Shaping {name}: 1, 2 and 3 pick points, edges or faces, X extrudes, I insets, B bevels, L cuts a loop. Escape goes back to the level.";
    }

    private static bool IsFoliage(string file) => file.EndsWith(FoliageFile.Extension, StringComparison.OrdinalIgnoreCase);

    private static bool IsProp(string file) => file.EndsWith(PropFile.Extension, StringComparison.OrdinalIgnoreCase);

    private static bool IsBuilding(string file) => file.EndsWith(BuildingFile.Extension, StringComparison.OrdinalIgnoreCase);

    /// <summary>Makes the placed creation in place, as a double-click on it asks; a file that can't be read is reported.</summary>
    private void EditCreation(Entity placed, string file)
    {
        if (OpenCreatorPanel(file) is not { } panel)
        {
            return;
        }

        Viewport.LeaveCreator();
        EditorScene scene = Viewport.Scene;
        UndoHistory history = _content.GetHistory(file);
        CreatorMode creator = CreatorMode.InPlace(scene, Viewport.Camera, placed, history, () => SaveCreation(file), FindCreatorMesh, ApplyCreatorMesh, IsCreatorMirrored, SetCreatorMirror);
        EnterCreator(creator, file, panel);
    }

    /// <summary>Makes the vehicle, building or foliage opened in the content browser alone, set apart from the level.</summary>
    private void OpenCreation(string path)
    {
        if (OpenCreatorPanel(path) is not { } panel)
        {
            return;
        }

        Viewport.LeaveCreator();
        EditorScene scene = Viewport.Scene;
        UndoHistory history = _content.GetHistory(path);
        CreatorMode creator;
        if (IsBuilding(path))
        {
            Building building = new() { File = path };
            creator = CreatorMode.Alone(scene, Viewport.Camera, building, history, () => SaveCreation(path), FindCreatorMesh, ApplyCreatorMesh, IsCreatorMirrored, SetCreatorMirror);
        }
        else if (IsProp(path))
        {
            Prop prop = new() { File = path };
            creator = CreatorMode.Alone(scene, Viewport.Camera, prop, history, () => SaveCreation(path), FindCreatorMesh, ApplyCreatorMesh, IsCreatorMirrored, SetCreatorMirror);
        }
        else if (IsFoliage(path))
        {
            Plant plant = new() { File = path };
            creator = CreatorMode.Alone(scene, Viewport.Camera, plant, history, () => SaveCreation(path), FindCreatorMesh, ApplyCreatorMesh, IsCreatorMirrored, SetCreatorMirror);
        }
        else
        {
            Vehicle vehicle = new() { File = path };
            creator = CreatorMode.Alone(scene, Viewport.Camera, vehicle, history, () => SaveCreation(path), FindCreatorMesh, ApplyCreatorMesh, IsCreatorMirrored, SetCreatorMirror);
        }

        EnterCreator(creator, path, panel);
    }

    private void EnterCreator(CreatorMode creator, string file, CreatorPanelViewModel panel)
    {
        creator.Doors = new CreationDoors(() => CreatorPanel?.Creation);
        CreatorPanel = panel;
        Viewport.EnterCreator(creator, file);
        creator.PartSelected += () => OnPropertyChanged(nameof(CreatorPart));
        creator.MeshModeChanged += ShowGreyboxesInTheMesh;
        ShowContext(CreatorTab);
        if (panel is BuildingPanelViewModel building)
        {
            UndoHistory history = _content.GetHistory(file);
            BuildingPlanViewModel plan = new(Viewport.Scene, Viewport.Camera, creator, building, history);
            plan.Editor.Changed += HandleBuildingPicked;
            Viewport.Building = plan;
            ShowContext(ToolTab);
        }

        OutlinerTab = PartsTab;
        Viewport.Status = $"Making {file}. Escape, or a double-click beside it, goes back to the level.";
    }

    private CreatorPanelViewModel? OpenCreatorPanel(string path)
    {
        try
        {
            if (IsBuilding(path))
            {
                BuildingDocument building = new(_content, path);
                return new BuildingPanelViewModel(building);
            }

            if (IsProp(path))
            {
                PropDocument prop = new(_content, path);
                return new PropPanelViewModel(prop);
            }

            if (IsFoliage(path))
            {
                FoliageDocument foliage = new(_content, path);
                return new FoliagePanelViewModel(foliage);
            }

            VehicleDocument document = new(_content, path);
            return new VehiclePanelViewModel(document, CreateLookTools());
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            Viewport.Status = $"Can't open {path}: {exception.Message}";
            return null;
        }
    }

    /// <summary>The look tools over the scene's vehicle looks; none when the game has no vehicles.</summary>
    private VehicleLookTools? CreateLookTools()
    {
        if (Viewport.Scene.Game.Services.GetService<VehicleLooks>() is not { } looks)
        {
            return null;
        }

        BlenderLauncher launcher = new();
        BlenderRoundTrip blender = new(_content, launcher, BlenderLocator.Find);
        return new VehicleLookTools(_content, blender, looks);
    }

    /// <summary>Reads the creation's look again when the content build baked it anew.</summary>
    private void ShowCreationLook(string fullPath)
    {
        if (CreatorPanel is not VehiclePanelViewModel panel || Viewport.CreatorFile is not { } file)
        {
            return;
        }

        string look = VehicleLook.GetBuiltPath(file);
        if (IsPath(look, fullPath))
        {
            panel.RefreshLook();
        }
    }

    /// <summary>The mesh tools work on the greybox, so entering a part's mesh shows the greyboxes under the look.</summary>
    private void ShowGreyboxesInTheMesh()
    {
        if (Viewport.Creator?.MeshSelection is not null && CreatorPanel is VehiclePanelViewModel { ShowsLook: true } panel)
        {
            panel.ShowsLook = false;
        }
    }

    private SolidMesh? FindCreatorMesh(string id) => CreatorPanel?.FindMesh(id);

    private bool IsCreatorMirrored(string id) => CreatorPanel?.FindMirror(id) == true;

    private void SetCreatorMirror(string id, bool mirror) => CreatorPanel?.SetMirror(id, mirror);

    private void ApplyCreatorMesh(string id, SolidMesh mesh) => CreatorPanel?.SetMesh(id, mesh);

    private bool SaveCreation(string path)
    {
        _content.Save(path);
        return true;
    }

    /// <summary>Shows the creation's file again when an undo, a discard or a change on disk put other contents in it.</summary>
    private void ShowCreation(string fullPath)
    {
        ShowCharacter(fullPath);
        if (CreatorPanel is null || Viewport.CreatorFile is not { } file || !IsPath(file, fullPath))
        {
            return;
        }

        if (OpenCreatorPanel(file) is { } panel)
        {
            CreatorPanel = panel;
            if (panel is BuildingPanelViewModel building && Viewport.Building is { } plan)
            {
                plan.Panel = building;
            }
        }
    }

    /// <summary>Hides the creator's panel when the viewport leaves the creator, and follows the history its undo works on.</summary>
    private void HandleViewportChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(Viewport.Mode))
        {
            return;
        }

        if (Viewport.Creator is null)
        {
            if (CreatorPanel is VehiclePanelViewModel left)
            {
                left.ShowsLook = true;
            }

            if (Viewport.Building is { } plan)
            {
                plan.Editor.Changed -= HandleBuildingPicked;
                Viewport.Building = null;
                plan.Dispose();
            }

            CreatorPanel = null;
            LeaveCharacter();
            HideContext(CreatorTab);
            HideContext(ToolTab);
            if (OutlinerTab == PartsTab)
            {
                OutlinerTab = SceneTab;
            }
        }

        OnPropertyChanged(nameof(CreatorHeading));
        OnPropertyChanged(nameof(CreatorScene));
        OnPropertyChanged(nameof(CreatorFileName));
        OnPropertyChanged(nameof(IsCreatorUnsaved));
        OnPropertyChanged(nameof(CreatorIcon));
        OnPropertyChanged(nameof(CreatorPart));
        DuplicateAndEditCommand.NotifyCanExecuteChanged();
        WatchHistory();
    }
}
