using System.Numerics;

using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Gizmos;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Meshes;
using Straylight.Editor.Core.Overlays;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Viewports;

public sealed partial class ViewportViewModel
{
    /// <summary>The solid entered in place, whose points, edges and faces clicks select; null in the scene.</summary>
    public MeshMode? Mesh
    {
        get { return Mode as MeshMode; }
    }

    /// <summary>Whether a solid of the scene is entered in place.</summary>
    public bool IsMeshEntered
    {
        get { return Mode is MeshMode; }
    }

    /// <summary>The scene's name when no editor is open.</summary>
    public string MeshSceneName
    {
        get { return System.IO.Path.GetFileNameWithoutExtension(Scene.ScenePath ?? "Scene"); }
    }

    /// <summary>The name of the entered solid's entity, or empty in the scene.</summary>
    public string MeshEntityName
    {
        get
        {
            MeshMode? mesh = Mesh;
            if (mesh is null)
            {
                return string.Empty;
            }

            return mesh.Entity.Name;
        }
    }

    /// <summary>The mesh tools of the entered solid: the element picked, the pending drag tool and its options.</summary>
    public MeshToolsViewModel MeshTools { get; private set; } = null!;

    private void CreateMeshTools()
    {
        MeshTools = new MeshToolsViewModel(GetMesh, Report, Warn, LeaveTop, Tools.Bindings);
    }

    private MeshMode? GetMesh()
    {
        return Mesh;
    }

    private void Report(string message)
    {
        Status = message;
    }

    /// <summary>
    /// Enters the entity's solid in place, in Greybox: the rest of the scene greys out and can't be picked, and clicks then select its
    /// points, edges or faces. True when it entered; else the reason is warned.
    /// </summary>
    public bool EnterMesh(Entity entity)
    {
        if (Scene.View.IsPlaying || IsCreating)
        {
            return false;
        }

        if (!Scene.Tools.IsShape(entity))
        {
            Warn(entity.Name + " is no shape to edit.");
            return false;
        }

        if (!TryLeaveEntered())
        {
            return false;
        }

        string problem;
        MeshMode? mesh = MeshMode.Enter(Scene, Camera, entity, out problem);
        if (mesh is null)
        {
            Warn(problem);
            return false;
        }

        // A shape is edited in Greybox, which stays after it is left.
        IsGreybox = true;
        Selection.Select(entity);
        mesh.Gizmo = Gizmo;
        mesh.Changed += MeshTools.Refresh;
        PushMode(mesh, false);
        Status = "Editing " + entity.Name + ". 1, 2 and 3 pick points, edges or faces.";
        return true;
    }

    /// <summary>Leaves the entered solid for the scene, cancelling a pending tool.</summary>
    [RelayCommand]
    public void LeaveMesh()
    {
        LeaveMeshCore();
    }

    /// <summary>
    /// Done or Tab in the solid: leaves it when it is closed; with holes it asks to fill them first, so bodies, paths and
    /// shadows always get a closed shape. False while it asks.
    /// </summary>
    private bool FinishMesh(Action? leaveAfterFill = null)
    {
        MeshMode? mesh = Mesh;
        if (mesh is null || mesh.Solid.IsClosed)
        {
            LeaveMeshCore();
            return true;
        }

        MeshTools.AskToFillHoles(leaveAfterFill);
        return false;
    }

    private void LeaveMeshCore()
    {
        CancelTransform();
        MeshMode? mesh = Mesh;
        if (mesh is null)
        {
            return;
        }

        mesh.Changed -= MeshTools.Refresh;
        mesh.Dispose();
        PopMode();
        if (Scene.IsAlive(mesh.Entity))
        {
            Selection.Select(mesh.Entity);
        }

        Status = "Left " + mesh.Entity.Name + ".";
    }

    /// <summary>Picks points (1), edges (2) or faces (3) of the entered solid.</summary>
    [RelayCommand]
    public void ChooseElement(string element)
    {
        if (element == "Point")
        {
            MeshTools.Element = MeshElement.Point;
        }
        else if (element == "Edge")
        {
            MeshTools.Element = MeshElement.Edge;
        }
        else
        {
            MeshTools.Element = MeshElement.Face;
        }
    }

    /// <summary>A double click in the scene enters the shape under the mouse; in an entered solid it selects the loop through what is hit.</summary>
    private bool DoubleClickMesh(Vector2 pixel, int width, int height, bool additive)
    {
        MeshMode? mesh = Mesh;
        if (mesh is not null)
        {
            mesh.SelectLoopAt(pixel, width, height, additive, false);
            return true;
        }

        SelectAt(pixel, width, height);
        Entity? picked = Selection.Selected;
        if (picked is null || !Scene.Tools.IsShape(picked))
        {
            return false;
        }

        return EnterMesh(picked);
    }

    /// <summary>A left click in the entered solid keeps a pending tool where the mouse put it, else drags the gizmo, else selects.</summary>
    private bool PressMesh(Vector2 pixel, int width, int height, bool additive, bool path)
    {
        MeshMode? mesh = Mesh;
        if (mesh is null)
        {
            return false;
        }

        if (MeshTools.PressArrow(pixel, width, height))
        {
            return true;
        }

        if (MeshTools.Settle())
        {
            return true;
        }

        if (MeshTools.PressArmed(pixel, width, height, additive))
        {
            return true;
        }

        if (!mesh.BeginGizmoDrag(pixel, width, height))
        {
            mesh.PressMesh(pixel, width, height, additive, path);
        }

        return true;
    }

    /// <summary>
    /// The keys of the entered solid, as bound (by default Blender's: 1, 2 and 3 pick points, edges or faces, E extrudes, I insets and
    /// Ctrl+B bevels by an amount the mouse then sets, a click or Enter keeping it and Escape cancelling it, Ctrl+R cuts a loop, M
    /// merges, Alt+Z sees through); Escape cancels, disarms or clears the selection; Tab leaves.
    /// True when taken.
    /// </summary>
    private bool PressMeshKey(ViewportKey key, ChordModifiers modifiers)
    {
        MeshMode? mesh = Mesh;
        if (mesh is null)
        {
            return false;
        }

        if (key == ViewportKey.Escape)
        {
            if (!CancelMeshTool() && mesh.MeshSelection.Points.Count > 0)
            {
                mesh.SelectNone();
            }

            return true;
        }

        if (MeshTools.IsDragging)
        {
            if (key == ViewportKey.Enter)
            {
                return MeshTools.ConfirmDrag();
            }

            // Other tools wait until the pending one is applied or cancelled.
            return true;
        }

        KeyBindings bindings = Tools.Bindings;
        KeyBinding? binding = bindings.Find(ViewportBindings.Mesh, key, modifiers);
        if (binding is not null)
        {
            RunMeshAction(binding.Id);
            return true;
        }

        KeyBinding? viewport = bindings.Find(ViewportBindings.Viewport, key, modifiers);
        if (viewport is not null)
        {
            return RunMeshViewportAction(mesh, viewport.Id);
        }

        // Greybox's keys don't add shapes in it.
        return Tools.FindByKey(key, modifiers) is not null;
    }

    internal bool CancelMeshTool()
    {
        if (MeshTools.IsDragging)
        {
            return MeshTools.CancelDrag();
        }

        if (Mesh?.CancelPointerDrag() == true)
        {
            return true;
        }

        if (!MeshTools.Disarm())
        {
            return false;
        }

        GizmoMode = GizmoMode.Select;
        return true;
    }

    /// <summary>
    /// A viewport binding in the entered solid: Tab leaves (asking to fill holes first), X and Delete open Blender's Delete menu, the
    /// selection and hiding keys work on its parts, G, R and S move its selected points, the gizmo, framing and game view keys work as
    /// in the scene; Duplicate waits until it is left.
    /// </summary>
    private bool RunMeshViewportAction(MeshMode mesh, string id)
    {
        switch (id)
        {
            case ViewportBindings.SwitchMode:
            case ViewportBindings.SwitchModeBack:
                return false;
            case ViewportBindings.Edit:
                LeaveTop();
                return true;
            case ViewportBindings.Delete:
            case ViewportBindings.DeleteSecond:
                MeshTools.OpenDeleteMenu();
                return true;
            case ViewportBindings.SelectAll:
                mesh.SelectAll();
                return true;
            case ViewportBindings.SelectNone:
                mesh.SelectNone();
                return true;
            case ViewportBindings.InvertSelection:
                mesh.InvertSelection();
                return true;
            case ViewportBindings.Hide:
                mesh.Hide(false);
                return true;
            case ViewportBindings.HideUnselected:
                mesh.Hide(true);
                return true;
            case ViewportBindings.Reveal:
                mesh.Reveal();
                return true;
            case ViewportBindings.Grab:
            case ViewportBindings.Turn:
            case ViewportBindings.Resize:
            case ViewportBindings.Select:
            case ViewportBindings.Move:
            case ViewportBindings.Rotate:
            case ViewportBindings.Scale:
            case ViewportBindings.Frame:
            case ViewportBindings.FrameAll:
            case ViewportBindings.GameView:
                RunViewportAction(id);
                return true;
            default:
                return true;
        }
    }

    private void RunMeshAction(string id)
    {
        switch (id)
        {
            case ViewportBindings.Points:
                MeshTools.Element = MeshElement.Point;
                break;
            case ViewportBindings.Edges:
                MeshTools.Element = MeshElement.Edge;
                break;
            case ViewportBindings.Faces:
                MeshTools.Element = MeshElement.Face;
                break;
            case ViewportBindings.Extrude:
                MeshTools.DragExtrude();
                break;
            case ViewportBindings.Inset:
                MeshTools.DragInset();
                break;
            case ViewportBindings.Bevel:
                MeshTools.DragBevel();
                break;
            case ViewportBindings.LoopCut:
                MeshTools.LoopCut();
                break;
            case ViewportBindings.Mirror:
                MeshTools.Mirror = !MeshTools.Mirror;
                break;
            case ViewportBindings.Weld:
                MeshTools.OpenMergeMenu();
                break;
            case ViewportBindings.Fill:
                MeshTools.Fill();
                break;
            case ViewportBindings.Dissolve:
                MeshTools.DissolveByMode();
                break;
            case ViewportBindings.SelectLinked:
                Mesh?.SelectLinkedUnderMouse(false);
                break;
            case ViewportBindings.DeselectLinked:
                Mesh?.SelectLinkedUnderMouse(true);
                break;
            case ViewportBindings.SelectLinkedAll:
                Mesh?.SelectLinkedToSelection();
                break;
            case ViewportBindings.SeeThrough:
                MeshTools.SeeThrough = !MeshTools.SeeThrough;
                break;
        }
    }

    /// <summary>Draws the entered solid's points, edges and faces, its selection and the gizmo, instead of the scene's icons.</summary>
    private bool DrawMesh(OverlayBuilder overlay, int viewportHeight)
    {
        MeshMode? mesh = Mesh;
        if (mesh is null)
        {
            return false;
        }

        mesh.Draw(overlay, viewportHeight);
        return true;
    }

    private void NotifyMesh()
    {
        OnPropertyChanged(nameof(Mode));
        OnPropertyChanged(nameof(Mesh));
        OnPropertyChanged(nameof(IsMeshEntered));
        OnPropertyChanged(nameof(MeshSceneName));
        OnPropertyChanged(nameof(MeshEntityName));
        MeshTools.Refresh();
        ToolRail.Refresh();
    }
}
