using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Selection;

/// <summary>
/// The entities the editor works on: <see cref="Entities"/>, such as everything in an outline folder, and among them
/// <see cref="Selected"/>, the one the inspector shows and the gizmo sits on. Raises <see cref="Changed"/> when they change.
/// </summary>
public sealed class EditorSelection
{
    private Entity[] _entities = [];
    private Action<Entity?>? _picking;

    public Entity? Selected { get; private set; }

    public IReadOnlyList<Entity> Entities => _entities;

    public event Action? Changed;

    public bool Contains(Entity entity) => _entities.Contains(entity);

    /// <summary>Whether the next entity selected goes to a field picking one (<see cref="BeginPick"/>) rather than to the selection.</summary>
    public bool IsPicking
    {
        get { return _picking is not null; }
    }

    /// <summary>
    /// Hands the next entity selected, in the viewport, the outliner or a menu, to <paramref name="picked"/> instead of selecting it,
    /// as a field's eyedropper does; selecting nothing hands it null. A pick already waiting is handed null first.
    /// </summary>
    public void BeginPick(Action<Entity?> picked)
    {
        StopPicking();
        _picking = picked;
    }

    /// <summary>Ends a pick that waits, handing it null.</summary>
    public void StopPicking()
    {
        Action<Entity?>? waiting = _picking;
        _picking = null;
        if (waiting is not null)
        {
            waiting(null);
        }
    }

    /// <summary>Selects one entity, or nothing.</summary>
    public void Select(Entity? entity)
    {
        Entity[] entities = [];
        if (entity is { } one)
        {
            entities = [one];
        }

        SelectAll(entities, entity);
    }

    /// <summary>Selects the entities, with <paramref name="primary"/> (by default the last of them) for the inspector and gizmo.</summary>
    public void SelectAll(IEnumerable<Entity> entities, Entity? primary = null)
    {
        Entity[] distinct = [.. entities.Distinct()];
        Entity? chosen = primary;
        if (chosen is null || !distinct.Contains(chosen))
        {
            chosen = distinct.Length > 0 ? distinct[^1] : null;
        }

        Action<Entity?>? picking = _picking;
        if (picking is not null)
        {
            _picking = null;
            picking(chosen);
            Changed?.Invoke();
            return;
        }

        if (Selected == chosen && _entities.SequenceEqual(distinct))
        {
            return;
        }

        _entities = distinct;
        Selected = chosen;
        Changed?.Invoke();
    }

    /// <summary>Leaves the entity out of the selection, as when it is destroyed.</summary>
    public void Deselect(Entity entity)
    {
        if (!Contains(entity))
        {
            return;
        }

        Entity[] rest = [.. _entities.Where(selected => selected != entity)];
        Entity? primary = Selected == entity ? null : Selected;
        SelectAll(rest, primary);
    }
}
