using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Menus;
using Straylight.Editor.Core.Tools;
using Straylight.Editor.Core.Viewports;
using Straylight.Engine.Services.Mathematics;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Viewports;

public sealed partial class ViewportViewModel
{
    private bool _greybox;
    private bool _snapBeforeGreybox;
    private bool _gridBeforeGreybox;
    private ViewportShading _compositionShading = ViewportShading.Game;
    private ViewportShading _greyboxShading = ViewportShading.Greybox;

    /// <summary>
    /// Whether the scene is in Greybox, where shapes are made: the picture is flat on a dark ground with the grid and snap on, a click
    /// picks only shapes, the rail and the right-click menu add them. Composition, the other mode, is the scene as the game draws it.
    /// Ctrl+Tab switches; the scene, its undo and its save are the same in both.
    /// </summary>
    public bool IsGreybox
    {
        get { return _greybox; }
        set
        {
            if (_greybox == value || (value && (IsCreating || IsPlaying)))
            {
                return;
            }

            _greybox = value;
            SceneMode.IsGreybox = value;
            ApplyShading();
            if (value)
            {
                _snapBeforeGreybox = Gizmo.MoveSnap.IsOn;
                _gridBeforeGreybox = ShowGrid;
                Gizmo.MoveSnap.IsOn = true;
                ShowGrid = true;
                DropNonShapes();
            }
            else
            {
                Gizmo.MoveSnap.IsOn = _snapBeforeGreybox;
                ShowGrid = _gridBeforeGreybox;
            }

            OnPropertyChanged(nameof(IsGreybox));
            OnPropertyChanged(nameof(IsComposition));
            Status = "Composition.";
            if (value)
            {
                string? key = GetGesture(ViewportBindings.SwitchMode);
                Status = "Greybox: right-click the grid to add a shape.";
                if (key is not null)
                {
                    Status = Status + " " + key + " goes back to Composition.";
                }
            }
        }
    }

    /// <summary>Whether the scene is in Composition, as the game draws it: the other side of <see cref="IsGreybox"/>.</summary>
    public bool IsComposition
    {
        get { return !_greybox; }
    }

    /// <summary>An explicit switch to Composition leaves the in-place editor, unlike hiding it under a creator.</summary>
    [RelayCommand]
    public void ChooseComposition()
    {
        if (IsGreybox && CanChangeMode() && TryLeaveEntered(ChooseComposition))
        {
            IsGreybox = false;
            return;
        }

        // Restore the one-way toggle buttons when the mode did not change.
        OnPropertyChanged(nameof(IsGreybox));
        OnPropertyChanged(nameof(IsComposition));
    }

    private bool CanChangeMode()
    {
        if (IsDrawingBuilding || Architect?.IsDrawingWall == true || Architect?.IsDragging == true)
        {
            Warn("Finish or cancel the building edit before changing modes.");
            return false;
        }

        if (IsTransforming || SceneMode.IsDragging || MeshTools.IsConfirming || Mesh?.IsTransforming == true || Mesh?.IsBoxing == true)
        {
            Warn("Finish or cancel the current edit before changing modes.");
            return false;
        }

        return true;
    }

    /// <summary>The mode bar's Greybox button.</summary>
    [RelayCommand]
    public void ChooseGreybox()
    {
        if (!IsGreybox && CanChangeMode())
        {
            IsGreybox = true;
        }

        OnPropertyChanged(nameof(IsGreybox));
        OnPropertyChanged(nameof(IsComposition));
    }

    /// <summary>How the viewport draws the scene in the mode it is in; each mode keeps its own, Game in Composition and Greybox in Greybox at first.</summary>
    public ViewportShading Shading
    {
        get { return _greybox ? _greyboxShading : _compositionShading; }
        set
        {
            if (_greybox)
            {
                GreyboxShading = value;
            }
            else
            {
                CompositionShading = value;
            }
        }
    }

    /// <summary>How the viewport draws the scene in Composition.</summary>
    public ViewportShading CompositionShading
    {
        get { return _compositionShading; }
        set
        {
            if (_compositionShading == value)
            {
                return;
            }

            _compositionShading = value;
            ApplyShading();
        }
    }

    /// <summary>How the viewport draws the scene in Greybox.</summary>
    public ViewportShading GreyboxShading
    {
        get { return _greyboxShading; }
        set
        {
            if (_greyboxShading == value)
            {
                return;
            }

            _greyboxShading = value;
            ApplyShading();
        }
    }

    /// <summary>Whether the scene is drawn as the game draws it, for the shading menu.</summary>
    public bool IsGameShading
    {
        get { return Shading == ViewportShading.Game; }
    }

    /// <summary>Whether the scene is drawn flat, as Greybox draws it, for the shading menu.</summary>
    public bool IsGreyboxShading
    {
        get { return Shading == ViewportShading.Greybox; }
    }

    /// <summary>The shading menu's entries: "Game" or "Greybox", kept for the mode the viewport is in.</summary>
    [RelayCommand]
    public void ChooseShading(string shading)
    {
        if (shading == "Greybox")
        {
            Shading = ViewportShading.Greybox;
        }
        else
        {
            Shading = ViewportShading.Game;
        }
    }

    private void ApplyShading()
    {
        Scene.View.IsFlat = Shading == ViewportShading.Greybox;
        OnPropertyChanged(nameof(Shading));
        OnPropertyChanged(nameof(IsGameShading));
        OnPropertyChanged(nameof(IsGreyboxShading));
    }

    /// <summary>The editor's tools: what Greybox adds and picks.</summary>
    public EditorTools Tools
    {
        get { return Scene.Tools; }
    }

    /// <summary>Adds the shape of the entry standing where the point is, snapped to the grid across when snap is on, and selects it.</summary>
    public Entity? AddShape(AddEntry entry, Vector3 point)
    {
        if (entry.Draws is not null)
        {
            if (IsOffered(entry))
            {
                StartBuilding(point);
            }

            return null;
        }

        if (Scene.ScenePath is null)
        {
            Warn("Open a scene before adding shapes: double-click one in the content browser.");
            return null;
        }

        Vector3 placed = point;
        placed.X = Gizmo.MoveSnap.Apply(point.X);
        placed.Z = Gizmo.MoveSnap.Apply(point.Z);
        JsonObject made = entry.Preset.Create(Scene.Entities, placed);
        Entity entity = Scene.AddEntity(made);
        Selection.Select(entity);
        Status = "Added " + entity.Name + ".";
        return entity;
    }

    /// <summary>Where a shape added at the pixel stands: on the body under it, else on the ground, else at the camera's pivot.</summary>
    public Vector3 FindAddPoint(Vector2 pixel, int width, int height)
    {
        Ray ray = Camera.GetRay(pixel, width, height);
        float distance;
        if (Scene.View.Raycast(ray, out distance))
        {
            Vector3 along = ray.Direction * distance;
            return ray.Origin + along;
        }

        Vector3 ground;
        if (TryCrossPlane(ray, Vector3.Zero, Vector3.UnitY, out ground))
        {
            return ground;
        }

        return GetPivotGround();
    }

    /// <summary>The ground under the camera's pivot, where the rail, the keys and Shift+A add a shape.</summary>
    public Vector3 GetPivotGround()
    {
        Vector3 pivot = Camera.Pivot;
        return new Vector3(pivot.X, 0, pivot.Z);
    }

    /// <summary>The Greybox's Add menu: every tool's entries under their headings, each adding its shape at the point.</summary>
    public List<MenuChoice> GetGreyboxChoices(Vector3 point)
    {
        return MakeGreyboxChoices(point, false);
    }

    /// <summary>The Greybox's Add menu that Shift+A opens: each entry adds its shape on the ground under the camera's pivot.</summary>
    public List<MenuChoice> GetGreyboxChoices()
    {
        return MakeGreyboxChoices(Vector3.Zero, true);
    }

    private List<MenuChoice> MakeGreyboxChoices(Vector3 point, bool atPivot)
    {
        List<MenuChoice> choices = new List<MenuChoice>();
        IReadOnlyList<AddEntry> entries = Tools.Entries;
        for (int index = 0; index < entries.Count; index++)
        {
            AddEntry entry = entries[index];
            if (!IsOffered(entry))
            {
                continue;
            }

            AddShapeChoice choice = new AddShapeChoice(this, entry, point, atPivot);
            Action run = choice.Run;
            choices.Add(new MenuChoice(entry.Name, run, entry.Heading, entry.Icon, entry.Gesture));
        }

        return choices;
    }

    /// <summary>A key in Greybox: a tool's key adds its shape at the pivot. True when the key was used.</summary>
    private bool GreyboxKeyPressed(ViewportKey key, ChordModifiers modifiers)
    {
        if (!_greybox)
        {
            return false;
        }

        AddEntry? entry = Tools.FindByKey(key, modifiers);
        if (entry is null || !IsOffered(entry))
        {
            return false;
        }

        Vector3 point = GetPivotGround();
        AddShape(entry, point);
        return true;
    }

    /// <summary>Greybox picks only shapes, so a selection of anything else is let go.</summary>
    private void DropNonShapes()
    {
        List<Entity> kept = new List<Entity>();
        foreach (Entity entity in Selection.Entities)
        {
            if (Tools.IsShape(entity))
            {
                kept.Add(entity);
            }
        }

        if (kept.Count == Selection.Entities.Count)
        {
            return;
        }

        Entity? primary = null;
        Entity? selected = Selection.Selected;
        if (selected is not null && kept.Contains(selected))
        {
            primary = selected;
        }

        Selection.SelectAll(kept, primary);
    }

    /// <summary>One entry of a Greybox Add menu: adds its shape at the point it was opened for.</summary>
    private sealed class AddShapeChoice
    {
        private readonly ViewportViewModel _viewport;
        private readonly AddEntry _entry;
        private readonly Vector3 _point;
        private readonly bool _atPivot;

        public AddShapeChoice(ViewportViewModel viewport, AddEntry entry, Vector3 point, bool atPivot)
        {
            _viewport = viewport;
            _entry = entry;
            _point = point;
            _atPivot = atPivot;
        }

        public void Run()
        {
            Vector3 point = _point;
            if (_atPivot)
            {
                point = _viewport.GetPivotGround();
            }

            _viewport.AddShape(_entry, point);
        }
    }
}
