
using Entity = Straylight.Editor.Game.SceneEntity;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Menus;
using Straylight.Editor.Core.Scenes;

namespace Straylight.Editor.Core.Inspector;

/// <summary>
/// The selected entity's components, with fields generated from the metadata each component registered for scene files,
/// so a new component needs no inspector code.
/// </summary>
public sealed partial class InspectorViewModel : ObservableObject
{
    private const string NothingSelected = "Nothing selected";

    /// <summary>How many components start open; the rest fold into one line each until they are opened.</summary>
    private const int OpenComponents = 3;

    private const string NoIcon = "Empty";

    private readonly EditorScene _scene;
    private readonly FindContentFiles _files;

    /// <summary>The components the user folded or opened, by name, kept from one selection to the next.</summary>
    private readonly Dictionary<string, bool> _expanded = [];
    private bool _scaleLinked;

    /// <param name="scene">The scene whose selection is inspected.</param>
    /// <param name="files">Finds the content files a field may name, to suggest them.</param>
    public InspectorViewModel(EditorScene scene, FindContentFiles files)
    {
        _scene = scene;
        _files = files;
        _scene.Selection.Changed += Rebuild;
        _scene.History.Applied += Rebuild;
        Rebuild();
    }

    /// <summary>The name of the selected entity's icon, the outline's.</summary>
    [ObservableProperty]
    public partial string Icon { get; set; } = NoIcon;

    [ObservableProperty]
    public partial string Kind { get; private set; } = "Entity";

    /// <summary>Where the selected entity is: its folder, then the entities it is nested under (Street / Inn); empty at the top.</summary>
    [ObservableProperty]
    public partial string Place { get; set; } = "";

    /// <summary>Whether an entity is selected, so the header and the rail show.</summary>
    public bool HasSelection => Components.Count > 0;

    /// <summary>Whether every category shows: the rail's All is the one chosen.</summary>
    public bool ShowsAllCategories => SelectedCategory is null;

    /// <summary>The selected entity's name.</summary>
    [ObservableProperty]
    public partial string Title { get; set; } = NothingSelected;

    /// <summary>The entity template the selected entity starts from, picked from the content folder's; null when it isn't in the scene file.</summary>
    [ObservableProperty]
    public partial AssetPickerViewModel? Template { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<ComponentViewModel> Components { get; set; } = [];

    /// <summary>Text the components are filtered by: a component stays when its name or one of its fields' labels contains it.</summary>
    [ObservableProperty]
    public partial string FilterText { get; set; } = "";

    /// <summary>The modules the components come from, in order: the category rail beside them.</summary>
    public IReadOnlyList<string> Categories => [.. Components.Select(component => component.Category).Distinct().Order(StringComparer.Ordinal)];

    /// <summary>Whether the rail shows: only when the components come from more than one module.</summary>
    public bool HasCategories => Categories.Count > 1;

    /// <summary>The category the rail shows, or null for all of them.</summary>
    [ObservableProperty]
    public partial string? SelectedCategory { get; set; }

    /// <summary>The components of <see cref="SelectedCategory"/> that match <see cref="FilterText"/>.</summary>
    public IReadOnlyList<ComponentViewModel> VisibleComponents => [.. Components.Where(MatchesFilter)];

    partial void OnFilterTextChanged(string value) => OnPropertyChanged(nameof(VisibleComponents));

    partial void OnSelectedCategoryChanged(string? value)
    {
        OnPropertyChanged(nameof(VisibleComponents));
        OnPropertyChanged(nameof(ShowsAllCategories));
    }

    /// <summary>The rail's All: shows every category again.</summary>
    [RelayCommand]
    public void ShowAllCategories() => SelectedCategory = null;

    partial void OnComponentsChanged(IReadOnlyList<ComponentViewModel> value)
    {
        if (SelectedCategory is { } category && !Categories.Contains(category))
        {
            SelectedCategory = null;
        }

        OnPropertyChanged(nameof(Categories));
        OnPropertyChanged(nameof(HasCategories));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(VisibleComponents));
    }

    private bool MatchesFilter(ComponentViewModel component)
    {
        if (SelectedCategory is { } category && component.Category != category)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(FilterText))
        {
            return true;
        }

        if (component.Title.Contains(FilterText, StringComparison.OrdinalIgnoreCase)
            || component.Header.Contains(FilterText, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (component.Building is not null && component.Building.Matches(FilterText))
        {
            return true;
        }

        return component.Fields.Any(field => field.Label.Contains(FilterText, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The registered components the selected entity doesn't have yet.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> AddableComponents { get; set; } = [];

    /// <summary>The addable components as the Add Component menu offers them, grouped by module with icons.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<MenuChoice> AddChoices { get; set; } = [];

    /// <summary>Gives the selected entity the component with its defaults.</summary>
    [RelayCommand]
    private void AddComponent(string component)
    {
        if (_scene.Selection.Selected is not { } entity)
        {
            return;
        }

        _scene.AddComponent(entity, component);
        Rebuild();
    }

    [RelayCommand]
    private void RemoveComponent(ComponentViewModel shown)
    {
        if (!shown.CanRemove || _scene.Selection.Selected is not { } entity)
        {
            return;
        }

        _scene.RemoveComponent(entity, shown.Component);
        Rebuild();
    }

    /// <summary>Builds the fields again from the rows, for an edit that changed which fields a row has (a box edited into points and faces).</summary>
    public void Reread()
    {
        Rebuild();
    }

    /// <summary>Shows changes made elsewhere, such as by a gizmo, and clears when the entity is gone.</summary>
    public void Refresh()
    {
        EditorScene world = _scene;
        if (_scene.Selection.Selected is not { } entity || !world.IsAlive(entity))
        {
            if (Components.Count > 0)
            {
                Rebuild();
            }

            return;
        }

        foreach (ComponentViewModel component in Components)
        {
            component.Refresh();
        }
    }

    private void Rebuild()
    {
        foreach (ComponentViewModel previous in Components)
        {
            if (previous.Component == "transform")
            {
                foreach (FieldViewModel item in previous.Fields)
                {
                    if (item.HasLink)
                    {
                        _scaleLinked = item.IsLinked;
                    }
                }
            }
        }

        EditorScene world = _scene;
        if (_scene.Selection.Selected is not { } entity || !world.IsAlive(entity))
        {
            Title = NothingSelected;
            Icon = NoIcon;
            Kind = "Entity";
            Place = "";
            Template = null;
            Components = [];
            AddableComponents = [];
            AddChoices = [];
            return;
        }

        Title = entity.Name;

        bool building = entity.Entry["building"] is not null;
        Icon = building ? "Building" : SceneIcons.For(entity);
        Kind = building ? "Building" : "Entity";
        Place = DescribePlace(entity);
        Template = CreateTemplatePicker(entity);
        List<ComponentViewModel> components = [];
        List<string> addable = [];
        IReadOnlyList<string> held = _scene.GetComponents(entity);
        bool placed = _scene.View.IsPlacedByGame(entity.Id);
        foreach (string component in held)
        {
            if (placed && component == "transform")
            {
                continue;
            }

            ComponentViewModel shown = new(_scene, entity, component, _files);
            if (component == "transform")
            {
                foreach (FieldViewModel item in shown.Fields)
                {
                    if (item.HasLink)
                    {
                        item.IsLinked = _scaleLinked;
                    }
                }
            }

            shown.IsExpanded = _expanded.GetValueOrDefault(component, components.Count < OpenComponents);
            shown.PropertyChanged += (_, change) => RememberFolding(shown, change.PropertyName);
            components.Add(shown);
        }

        foreach (string component in _scene.GetKnownComponents())
        {
            if (!held.Contains(component) && !(placed && component == "transform"))
            {
                addable.Add(component);
            }
        }

        Components = components;
        AddableComponents = addable;
        AddChoices = ComponentChoices.Build(addable, AddComponent, _scene.GetCategory);
    }

    private void RememberFolding(ComponentViewModel component, string? property)
    {
        if (property == nameof(ComponentViewModel.IsExpanded))
        {
            _expanded[component.Component] = component.IsExpanded;
        }
    }

    /// <summary>The entity's folder, then the names of the entities it is nested under, outermost first.</summary>
    private string DescribePlace(Entity entity)
    {
        EditorScene world = _scene;
        List<string> names = [];
        Entity top = entity;
        Entity? parent = _scene.GetParent(entity);
        while (parent is { } above)
        {
            names.Insert(0, above.Name);

            top = above;
            parent = _scene.GetParent(above);
        }

        if (world.GetFolder(top) is { } folder)
        {
            string[] folders = folder.Split('/', StringSplitOptions.RemoveEmptyEntries);
            names.InsertRange(0, folders);
        }

        return string.Join(" / ", names);
    }

    private AssetPickerViewModel? CreateTemplatePicker(Entity entity)
    {
        if (!_scene.Entities.Contains(entity))
        {
            return null;
        }

        AssetPickerViewModel picker = new(FindTemplates, acceptsNone: true, path => SetTemplate(entity, path));
        picker.Current = _scene.GetTemplate(entity);
        return picker;
    }

    private IReadOnlyList<string> FindTemplates() => _files([".slentity"]);

    private void SetTemplate(Entity entity, string? path)
    {
        _scene.SetTemplate(entity, path);
        Rebuild();
    }
}
