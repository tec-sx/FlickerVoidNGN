using System.Collections.Generic;

using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Architect;
using Straylight.Editor.Core.Characters;
using Straylight.Editor.Core.Meshes;
using Straylight.Editor.Core.Viewports;

namespace Straylight.Editor.Viewports;

public sealed partial class ViewportViewModel
{
    private readonly List<ViewportLayer> _below = new List<ViewportLayer>();

    private List<EditorPathStep> _path = new List<EditorPathStep>();

    /// <summary>The editors under the one on top, from the scene up, which the bottom bar names and a click goes back to.</summary>
    public IReadOnlyList<EditorPathStep> EditorPath
    {
        get { return _path; }
    }

    /// <summary>How many editors lie under the one on top: 0 in the scene.</summary>
    public int StackDepth
    {
        get { return _below.Count; }
    }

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

    /// <summary>What Leave goes back to, as its tooltip says.</summary>
    public string LeaveTip
    {
        get
        {
            int last = _below.Count - 1;
            if (last < 0)
            {
                return string.Empty;
            }

            string name = GetModeName(_below[last].Mode);
            return "Back to " + name + " (Escape)";
        }
    }

    /// <summary>Leaves the editor on top for the one under it, as Escape does: a shape with holes asks to fill them first.</summary>
    [RelayCommand]
    public void LeaveTop()
    {
        if (IsCreating)
        {
            LeaveCreator();
            return;
        }

        TryLeaveEntered();
    }

    /// <summary>Leaves editors from the top until <paramref name="depth"/> lie under the one left on top, stopping where one asks to stay.</summary>
    [RelayCommand]
    public void LeaveTo(int depth)
    {
        while (_below.Count > depth)
        {
            int before = _below.Count;
            LeaveTop();
            if (_below.Count == before)
            {
                return;
            }
        }
    }

    /// <summary>
    /// Opens the editor over the one open now, which is hidden until it closes. A creator <paramref name="covers"/> it with its own
    /// stage, so the view under it, its mode, selection, greyed look and camera, is kept and given back.
    /// </summary>
    private void PushMode(IViewportMode mode, bool covers)
    {
        IViewportMode hidden = Mode;
        hidden.PointerReleased();
        ViewportLayer layer = new ViewportLayer(hidden, covers);
        if (covers)
        {
            layer.IsGreybox = IsGreybox;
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
        if (layer.IsCovered)
        {
            IsGreybox = layer.IsGreybox;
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

        CharacterStage? stage = mode as CharacterStage;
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
        List<EditorPathStep> path = new List<EditorPathStep>(_below.Count);
        for (int index = 0; index < _below.Count; index++)
        {
            string name = GetModeName(_below[index].Mode);
            path.Add(new EditorPathStep(name, index));
        }

        _path = path;
        NotifyArchitect();
        NotifyMesh();
        NotifyCreator();
        OnPropertyChanged(nameof(EditorPath));
        OnPropertyChanged(nameof(StackDepth));
        OnPropertyChanged(nameof(ShowsEditorBar));
        OnPropertyChanged(nameof(TopName));
        OnPropertyChanged(nameof(LeaveTip));
    }
}
