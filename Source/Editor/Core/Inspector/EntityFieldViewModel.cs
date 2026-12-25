using System;
using System.Collections.Generic;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Scenes;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Inspector;

/// <summary>
/// A text value naming an entity by its id, such as a follow's target: it shows the entity's name, picks from the scene's
/// entities by a searchable list, or takes the next entity clicked in the viewport or the outliner (<see cref="Pick"/>).
/// </summary>
public sealed partial class EntityFieldViewModel : FieldViewModel
{
    private const string NoneName = "None";
    private const string PlaceSeparator = " / ";

    private readonly EditorScene _scene;
    private readonly List<EntityChoice> _choices = new List<EntityChoice>();

    public EntityFieldViewModel(IEditableValue property, EditorScene scene)
        : base(property)
    {
        _scene = scene;
    }

    /// <summary>The id held, or empty for none.</summary>
    [ObservableProperty]
    public partial string Id { get; private set; } = "";

    /// <summary>The named entity's name, None, or the id with what is wrong when no entity of the scene has it.</summary>
    [ObservableProperty]
    public partial string Name { get; private set; } = NoneName;

    /// <summary>Whether the id names no entity of the scene.</summary>
    [ObservableProperty]
    public partial bool IsMissing { get; private set; }

    [ObservableProperty]
    public partial bool IsOpen { get; set; }

    [ObservableProperty]
    public partial string Search { get; set; } = "";

    [ObservableProperty]
    public partial IReadOnlyList<EntityChoice> Matches { get; private set; } = Array.Empty<EntityChoice>();

    /// <summary>Whether the next entity clicked in the viewport or the outliner is taken for the value.</summary>
    [ObservableProperty]
    public partial bool IsPicking { get; private set; }

    [RelayCommand]
    public void Choose(EntityChoice? choice)
    {
        IsOpen = false;
        if (choice is null)
        {
            return;
        }

        WriteId(choice.Id);
    }

    [RelayCommand]
    public void ChooseNone()
    {
        IsOpen = false;
        WriteId("");
    }

    /// <summary>Takes the next entity selected for the value, or stops waiting for one.</summary>
    [RelayCommand]
    public void Pick()
    {
        if (IsPicking)
        {
            _scene.Selection.StopPicking();
            return;
        }

        IsPicking = true;
        _scene.Selection.BeginPick(TakePicked);
    }

    protected override void Show(object? value)
    {
        string id = value as string ?? "";
        Id = id;
        if (id.Length == 0)
        {
            Name = NoneName;
            IsMissing = false;
            return;
        }

        Entity? found = _scene.FindById(id);
        if (found is null)
        {
            Name = id + " (not in this scene)";
            IsMissing = true;
            return;
        }

        Name = found.Name;
        IsMissing = false;
    }

    partial void OnIsOpenChanged(bool value)
    {
        Search = "";
        if (value)
        {
            Collect();
        }

        Filter();
    }

    partial void OnSearchChanged(string value)
    {
        Filter();
    }

    private void TakePicked(Entity? entity)
    {
        IsPicking = false;
        if (entity is null)
        {
            return;
        }

        WriteId(entity.Id);
    }

    private void WriteId(string id)
    {
        Write(id);
        Show(id);
    }

    /// <summary>Lists the scene's entities again each time the list opens, so ones added since show.</summary>
    private void Collect()
    {
        _choices.Clear();
        IReadOnlyList<Entity> entities = _scene.Entities;
        for (int index = 0; index < entities.Count; index++)
        {
            Entity entity = entities[index];
            string place = GetPlace(entity);
            EntityChoice choice = new EntityChoice(entity.Id, entity.Name, place);
            _choices.Add(choice);
        }
    }

    private string GetPlace(Entity entity)
    {
        string place = "";
        HashSet<Entity> seen = new HashSet<Entity>();
        seen.Add(entity);
        Entity? parent = _scene.GetParent(entity);
        while (parent is not null && seen.Add(parent))
        {
            if (place.Length == 0)
            {
                place = parent.Name;
            }
            else
            {
                place = parent.Name + PlaceSeparator + place;
            }

            parent = _scene.GetParent(parent);
        }

        return place;
    }

    private void Filter()
    {
        List<EntityChoice> matches = new List<EntityChoice>();
        for (int index = 0; index < _choices.Count; index++)
        {
            EntityChoice choice = _choices[index];
            bool named = choice.Name.Contains(Search, StringComparison.OrdinalIgnoreCase);
            bool placed = choice.Place.Contains(Search, StringComparison.OrdinalIgnoreCase);
            if (named || placed)
            {
                matches.Add(choice);
            }
        }

        Matches = matches;
    }
}
