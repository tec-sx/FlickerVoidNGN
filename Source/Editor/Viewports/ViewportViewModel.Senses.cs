using System.Collections.Generic;
using System.Numerics;

using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Menus;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Senses;
using Straylight.Framework.Entities;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Viewports;

public sealed partial class ViewportViewModel
{
    /// <summary>The handles of a selected perceiver: how far it sees, how wide and how far it hears.</summary>
    public SightHandles SightHandles { get; } = new SightHandles();

    /// <summary>"What do they notice?", over the ground about a perceiver.</summary>
    public NoticePreview Notice { get; private set; } = null!;

    /// <summary>Shows what the selected perceiver notices, or leaves that again.</summary>
    [RelayCommand]
    public void ToggleNotice()
    {
        if (Notice.IsOn)
        {
            Notice.Stop();
            return;
        }

        Entity? selected = Selection.Selected;
        if (IsPlaying || IsCreating || selected is null || !Notice.CanShow(selected))
        {
            Warn("Select somebody with a Perceiver first: what they notice is shown on the ground about them.");
            return;
        }

        Notice.Start(selected);
        Status = "Move the mouse to stand somewhere in " + selected.Name + "'s sight. N or Escape leaves.";
    }

    internal void AddSensesChoices(List<MenuChoice> choices)
    {
        choices.Add(new MenuChoice("Senses: what do they notice?", ToggleNotice, "View", "Eye", "N"));
    }

    // A perceiver selected in the preview is asked from then on; anything else selected leaves the one there was.
    private void FollowNotice()
    {
        Entity? selected = Selection.Selected;
        if (Notice.IsOn && selected != Notice.Perceiver && selected is not null && Notice.CanShow(selected))
        {
            Notice.Start(selected);
        }
    }

    private bool TryGetSight(out Entity perceiver, out SightShape shape)
    {
        shape = default;
        Entity? selected = Selection.Selected;
        perceiver = selected!;
        if (selected is null || Mode != SceneMode || IsGameView || IsPlaying || !Scene.IsAlive(selected) || !Scene.HasComponent(selected, SightShape.PerceiverKind))
        {
            return false;
        }

        Transform place = GetShownTransform(Scene, selected);
        shape = new SightShape(Scene, selected, in place);
        return true;
    }

    private bool PressSight(Vector2 pixel, int width, int height)
    {
        Entity perceiver;
        SightShape shape;
        if (!TryGetSight(out perceiver, out shape) || !SightHandles.BeginDrag(in shape, Camera, pixel, width, height))
        {
            return false;
        }

        Scene.History.BeginGroup(SightHandles.GetStepName(perceiver.Name));
        return true;
    }

    private bool MoveSight(Vector2 pixel, int width, int height)
    {
        if (Notice.IsOn)
        {
            Notice.Point(Camera, pixel, width, height);
        }

        Entity perceiver;
        SightShape shape;
        if (SceneMode.IsDragging || !TryGetSight(out perceiver, out shape))
        {
            return false;
        }

        if (SightHandles.IsDragging)
        {
            SightHandles.Drag(Scene, perceiver, in shape, Camera, pixel, width, height);
            return true;
        }

        if (!SightHandles.Hover(in shape, Camera, pixel, width, height))
        {
            return false;
        }

        SceneMode.PointerLeft();
        return true;
    }

    private void ReleaseSight()
    {
        if (SightHandles.IsDragging)
        {
            SightHandles.EndDrag();
            Scene.History.EndGroup();
        }
    }

    // Escape puts a handle in hand back first, then leaves the preview.
    private bool CancelSight()
    {
        if (SightHandles.IsDragging)
        {
            SightHandles.EndDrag();
            Scene.History.CancelGroup();
            return true;
        }

        if (Notice.IsOn)
        {
            Notice.Stop();
            return true;
        }

        return false;
    }

    private void DrawSenses(OverlayBuilder overlay)
    {
        if (Notice.IsOn)
        {
            Notice.Draw(overlay);
        }

        Entity perceiver;
        SightShape shape;
        if (TryGetSight(out perceiver, out shape))
        {
            SightHandles.Draw(overlay, in shape);
        }
    }
}
