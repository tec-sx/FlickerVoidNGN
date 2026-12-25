using System.Collections.Generic;

using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Architect;
using Straylight.Editor.Core.Creations;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Meshes;
using Straylight.Editor.Core.Viewports;

namespace Straylight.Editor.Viewports;

public sealed partial class ViewportViewModel
{
    private readonly List<ViewportLayer> _below = new List<ViewportLayer>();

    /// <summary>Whether an editor is open over the scene, so the bottom bar shows; a building being drawn has its own Apply and Cancel.</summary>
    public bool ShowsEditorBar
    {
        get { return _below.Count > 0 && Mode is not BuildingDrawMode; }
    }

    /// <summary>The name of the editor on top: the building, the shape or the creation, or the scene's.</summary>
    public string TopName
    {
        get { return GetModeName(Mode); }
    }

    public string? LeaveGesture
    {
        get
        {
            if (IsCreating)
            {
                return "Esc";
            }

            return GetGesture(ViewportBindings.Edit);
        }
    }

    private void NotifyLeaveGesture()
    {
        OnPropertyChanged(nameof(LeaveGesture));
    }

    /// <summary>Leaves just the current editor: Tab in a shape or building, Escape in a creator.</summary>
    [RelayCommand]
    public void LeaveTop()
    {
        if (IsCreating)
        {
            LeaveCreator();
            return;
        }

        if (CanChangeMode())
        {
            TryLeaveEntered();
        }
    }

    /// <summary>
    /// Opens the editor over the one open now, which is hidden until it closes. A creator <paramref name="covers"/> it with its own
    /// stage, so the view under it, its mode, selection, greyed look and camera, is kept and given back.
    /// </summary>
    private void PushMode(IViewportMode mode, bool covers)
    {
        IViewportMode hidden = Mode;
        CoverTools();
        hidden.PointerReleased();
        ViewportLayer layer = new ViewportLayer(hidden, covers);
        if (covers)
        {
            layer.ModeType = ModeType;
            layer.Selected = Selection.Selected;
            layer.KeptInColour = Scene.View.KeptInColour;
            layer.SeeThrough = Scene.View.SeeThrough;
            layer.Pivot = Camera.Pivot;
            layer.Yaw = Camera.Yaw;
            layer.Pitch = Camera.Pitch;
            layer.Distance = Camera.PivotDistance;
            layer.Projection = Camera.Projection;
        }

        _below.Add(layer);
        Mode = mode;
        if (covers)
        {
            Scene.View.GreyAllBut(null);
            Scene.View.SetSeeThrough(null);
        }

        NotifyModes();
    }

    /// <summary>Closes the editor on top: the one under it shows again, as a creator found it.</summary>
    private void PopMode()
    {
        int last = _below.Count - 1;
        if (last < 0)
        {
            return;
        }

        ViewportLayer layer = _below[last];
        _below.RemoveAt(last);
        Mode = layer.Mode;
        ShowSceneMode();
        if (layer.IsCovered)
        {
            ModeType = layer.ModeType;
            Selection.Select(layer.Selected);
            Scene.View.GreyAllBut(layer.KeptInColour);
            Scene.View.SetSeeThrough(layer.SeeThrough);
            Camera.Projection = layer.Projection;
            Camera.LookAt(layer.Pivot, layer.Yaw, layer.Pitch, layer.Distance);
        }

        NotifyModes();
    }

    private string GetModeName(IViewportMode mode)
    {
        ArchitectMode? architect = mode as ArchitectMode;
        if (architect is not null)
        {
            return architect.Building.Name;
        }

        MeshMode? mesh = mode as MeshMode;
        if (mesh is not null)
        {
            return mesh.Entity.Name;
        }

        CreationStage? stage = mode as CreationStage;
        if (stage is not null)
        {
            return System.IO.Path.GetFileNameWithoutExtension(stage.Path);
        }

        if (mode is BuildingDrawMode)
        {
            return "New building";
        }

        return MeshSceneName;
    }

    private void NotifyModes()
    {
        NotifyArchitect();
        NotifyMesh();
        NotifyCreator();
        OnPropertyChanged(nameof(ShowsEditorBar));
        OnPropertyChanged(nameof(TopName));
        NotifyLeaveGesture();
    }
}
