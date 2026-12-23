using System.Collections.Generic;

using Straylight.Editor.Core.Architect;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Viewports;

public sealed partial class ViewportViewModel
{
    /// <summary>The key of the binding with the id as menus show it, or null when it has none.</summary>
    public string? GetGesture(string id)
    {
        Core.Input.KeyBinding? binding = Tools.Bindings.Get(id);
        if (binding is null)
        {
            return null;
        }

        return binding.Gesture;
    }

    /// <summary>Enters the selected building in the Architect, or the selected shape's mesh (Tab); else the reason is warned.</summary>
    public void EditSelected()
    {
        Entity? picked = Selection.Selected;
        if (picked is null || !Scene.IsAlive(picked))
        {
            return;
        }

        if (picked.Entry[ArchitectMode.BuildingKind] is not null)
        {
            EnterArchitect(picked);
            return;
        }

        EnterMesh(picked);
    }

    /// <summary>
    /// Selects every shown entity a click could pick (A), only shapes in Greybox, or with <paramref name="invert"/> those that were not
    /// selected in place of those that were (Ctrl+I).
    /// </summary>
    public void SelectAllEntities(bool invert)
    {
        List<Entity> chosen = new List<Entity>();
        foreach (Entity entity in Scene.Entities)
        {
            if (!IsSelectable(entity))
            {
                continue;
            }

            if (!invert || !Selection.Contains(entity))
            {
                chosen.Add(entity);
            }
        }

        Selection.SelectAll(chosen);
    }

    /// <summary>
    /// Hides the selected entities and what is nested under them in the editor's views (H), or with <paramref name="unselected"/> every
    /// other entity that holds nothing selected (Shift+H); the hidden are let go. Neither saved nor undone, as the outliner's eye.
    /// </summary>
    public void HideEntities(bool unselected)
    {
        List<Entity> hidden = new List<Entity>();
        if (unselected)
        {
            foreach (Entity entity in Scene.Entities)
            {
                if (!Scene.IsHidden(entity) && !Selection.Contains(entity) && !HoldsSelected(entity))
                {
                    hidden.Add(entity);
                }
            }
        }
        else
        {
            foreach (Entity entity in Selection.Entities)
            {
                if (Scene.IsAlive(entity))
                {
                    hidden.Add(entity);
                }
            }
        }

        if (hidden.Count == 0)
        {
            return;
        }

        Scene.SetHidden(hidden, true);
        if (!unselected)
        {
            Selection.Select(null);
        }
    }

    /// <summary>Shows every hidden entity and selects those a click could pick, beside the selection, as Blender does (Alt+H).</summary>
    public void RevealEntities()
    {
        List<Entity> revealed = new List<Entity>();
        foreach (Entity entity in Scene.Entities)
        {
            if (Scene.IsHidden(entity))
            {
                revealed.Add(entity);
            }
        }

        if (revealed.Count == 0)
        {
            return;
        }

        Scene.ShowAll();
        List<Entity> chosen = new List<Entity>();
        foreach (Entity entity in Selection.Entities)
        {
            chosen.Add(entity);
        }

        for (int index = 0; index < revealed.Count; index++)
        {
            if (IsSelectable(revealed[index]))
            {
                chosen.Add(revealed[index]);
            }
        }

        Selection.SelectAll(chosen, Selection.Selected);
    }

    // Shown, alive, and in Greybox a shape.
    private bool IsSelectable(Entity entity)
    {
        if (!Scene.IsAlive(entity) || Scene.IsHidden(entity))
        {
            return false;
        }

        return !IsGreybox || Tools.IsShape(entity);
    }

    private bool HoldsSelected(Entity entity)
    {
        IReadOnlyList<Entity> nested = Scene.GetDescendants(entity);
        for (int index = 0; index < nested.Count; index++)
        {
            if (Selection.Contains(nested[index]))
            {
                return true;
            }
        }

        return false;
    }
}
