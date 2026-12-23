using System.Collections.Generic;
using System.Numerics;

using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Buildings;
using Straylight.Editor.Core.Architect;
using Straylight.Editor.Core.Buildings;
using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Tools;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Viewports;

public sealed partial class ViewportViewModel
{
    /// <summary>How far a label sits from its point, in pixels.</summary>
    private const float ArchitectLabelGap = 0;

    private readonly List<ArchitectLabel> _architectLabels = new List<ArchitectLabel>();

    /// <summary>The building entered in place, whose walls, corners and openings clicks pick; null in the scene.</summary>
    public ArchitectMode? Architect
    {
        get { return Mode as ArchitectMode; }
    }

    /// <summary>Greybox's Building tool while it draws a shape and raises its walls; null otherwise.</summary>
    public BuildingDrawMode? BuildingDraw
    {
        get { return Mode as BuildingDrawMode; }
    }

    public bool IsArchitect
    {
        get { return Mode is ArchitectMode; }
    }

    public bool IsDrawingBuilding
    {
        get { return Mode is BuildingDrawMode; }
    }

    /// <summary>Whether a building is entered or drawn, so its labels show over the view.</summary>
    public bool ShowsArchitectLabels
    {
        get { return Mode is ArchitectMode || Mode is BuildingDrawMode; }
    }

    /// <summary>Whether anything has labels over the view: a building, or a Landscape tool.</summary>
    public bool ShowsLabels
    {
        get { return ShowsArchitectLabels || (IsLandscape && Landscape.Tool is not null); }
    }

    /// <summary>The labels over the view: a building's rooms, lengths and heights, a Landscape tool's, and the amount being dragged.</summary>
    public PlanLabels ArchitectLabels { get; } = new PlanLabels();

    /// <summary>The Architect's Tool tab: the drawing's settings, or the picked part's numbers and the tools' settings.</summary>
    public ArchitectToolsViewModel ArchitectTools { get; private set; } = null!;

    private void CreateArchitectTools()
    {
        ArchitectTools = new ArchitectToolsViewModel(this);
    }

    /// <summary>Whether the game offers what the entry adds: a drawn kind only when the game has it, as a building needs the Architect.</summary>
    public bool IsOffered(AddEntry entry)
    {
        if (entry.Draws is null)
        {
            return true;
        }

        return Scene.Game.Components.Find(entry.Draws) is not null;
    }

    /// <summary>Starts drawing a building on the ground at the point's height: corners, then its walls raised.</summary>
    public bool StartBuilding(Vector3 point)
    {
        if (Scene.ScenePath is null)
        {
            Warn("Open a scene before adding a building: double-click one in the content browser.");
            return false;
        }

        if (Scene.View.IsPlaying || IsCreating)
        {
            return false;
        }

        if (!TryLeaveEntered())
        {
            return false;
        }

        BuildingDrawMode draw = new BuildingDrawMode(Scene, Camera, Gizmo.MoveSnap, point.Y);
        draw.DrawType = ArchitectTools.NextDrawType;
        draw.Finished += HandleBuildingDrawn;
        draw.Cancelled += HandleBuildingCancelled;
        draw.Changed += HandleBuildingDrawChanged;
        Selection.Select(null);
        PushMode(draw, false);
        ShowDrawHint(draw);
        return true;
    }

    /// <summary>Enters the building in place: the rest greys out, and clicks pick its walls, corners and openings.</summary>
    public bool EnterArchitect(Entity building)
    {
        if (Scene.View.IsPlaying || IsCreating)
        {
            return false;
        }

        if (!TryLeaveEntered())
        {
            return false;
        }

        string problem;
        ArchitectMode? architect = ArchitectMode.Enter(Scene, Camera, building, Gizmo.MoveSnap, out problem);
        if (architect is null)
        {
            Warn(problem);
            return false;
        }

        // A building is edited in Greybox, which stays after it is left.
        IsGreybox = true;
        Selection.Select(building);
        architect.Changed += NotifyArchitect;
        architect.Reported += Report;
        architect.Refused += Warn;
        PushMode(architect, false);
        string hint = Core.Architect.ArchitectTools.GetHint(ArchitectToolType.Select);
        Status = "Editing " + building.Name + ". " + hint;
        return true;
    }

    /// <summary>Leaves the building entered for the scene.</summary>
    [RelayCommand]
    public void LeaveArchitect()
    {
        LeaveArchitectCore();
    }

    /// <summary>Leaves the solid or building entered.</summary>
    [RelayCommand]
    public void LeaveEntered()
    {
        TryLeaveEntered();
    }

    // Leaves the solid or building entered; false while the solid asks to fill its holes first.
    private bool TryLeaveEntered(Action? leaveAfterFill = null)
    {
        if (!FinishMesh(leaveAfterFill))
        {
            return false;
        }

        LeaveArchitectCore();
        return true;
    }

    private void LeaveArchitectCore()
    {
        BuildingDrawMode? draw = BuildingDraw;
        if (draw is not null)
        {
            EndDraw(draw);
            return;
        }

        ArchitectMode? architect = Architect;
        if (architect is null)
        {
            return;
        }

        architect.CancelDrag();
        architect.Changed -= NotifyArchitect;
        architect.Reported -= Report;
        architect.Refused -= Warn;
        architect.Dispose();
        ArchitectLabels.Clear();
        PopMode();
        if (Scene.IsAlive(architect.Building))
        {
            Selection.Select(architect.Building);
        }

        Status = "Left " + architect.Building.Name + ".";
    }

    private void HandleBuildingDrawn(Entity building)
    {
        BuildingDrawMode? draw = BuildingDraw;
        if (draw is not null)
        {
            EndDraw(draw);
        }

        EnterArchitect(building);
    }

    private void HandleBuildingCancelled()
    {
        BuildingDrawMode? draw = BuildingDraw;
        if (draw is not null)
        {
            EndDraw(draw);
        }

        Status = "No building drawn.";
    }

    private void HandleBuildingDrawChanged()
    {
        BuildingDrawMode? draw = BuildingDraw;
        if (draw is not null)
        {
            ShowDrawHint(draw);
        }

        NotifyArchitect();
    }

    private void ShowDrawHint(BuildingDrawMode draw)
    {
        if (draw.IsRaising)
        {
            Status = "Building: move the mouse up for the walls' height, then click or press Enter; Escape goes back to the corners.";
        }
        else
        {
            Status = "Building: click each corner, click the first to close; Escape takes a corner back.";
        }
    }

    private void EndDraw(BuildingDrawMode draw)
    {
        draw.Finished -= HandleBuildingDrawn;
        draw.Cancelled -= HandleBuildingCancelled;
        draw.Changed -= HandleBuildingDrawChanged;
        ArchitectLabels.Clear();
        PopMode();
    }

    /// <summary>A double click on a building enters it; inside one it is taken and does nothing more.</summary>
    private bool DoubleClickArchitect(Vector2 pixel, int width, int height)
    {
        if (Mode is ArchitectMode || Mode is BuildingDrawMode)
        {
            return true;
        }

        SelectAt(pixel, width, height);
        Entity? picked = Selection.Selected;
        if (picked is null || picked.Entry[ArchitectMode.BuildingKind] is null)
        {
            return false;
        }

        return EnterArchitect(picked);
    }

    /// <summary>
    /// The keys while drawing or inside a building: Enter keeps and Escape takes back, X or Delete takes the picked part out, A and Ctrl+I
    /// pick every wall or the others, Alt+A none, Tab leaves, the Architect's keys choose its tools, the framing, game view and gizmo keys
    /// work as in the scene, and the scene's other keys and Greybox's wait. True when taken.
    /// </summary>
    private bool PressArchitectKey(ViewportKey key, ChordModifiers modifiers)
    {
        BuildingDrawMode? draw = BuildingDraw;
        KeyBindings bindings = Tools.Bindings;
        if (draw is not null)
        {
            if (key == ViewportKey.Escape)
            {
                draw.Cancel();
                return true;
            }

            if (key == ViewportKey.Enter)
            {
                draw.Apply();
                return true;
            }

            if (Tools.FindByKey(key, modifiers) is not null)
            {
                return true;
            }

            KeyBinding? drawn = bindings.Find(ViewportBindings.Viewport, key, modifiers);
            return drawn is not null && !IsViewKey(drawn.Id);
        }

        ArchitectMode? architect = Architect;
        if (architect is null)
        {
            return false;
        }

        if (key == ViewportKey.Escape)
        {
            if (architect.CancelDrag())
            {
                return true;
            }

            if (architect.Tool != ArchitectToolType.Select)
            {
                architect.Tool = ArchitectToolType.Select;
                return true;
            }

            if (architect.SelectedType != PlanPartType.None)
            {
                architect.Select(PlanPartType.None, -1);
            }

            return true;
        }

        // Tab and F change what is drawn while stairs or a roof are in hand; else they are the viewport's.
        if (key == ViewportKey.Tab && modifiers == ChordModifiers.None && architect.TakeNextKind())
        {
            return true;
        }

        if (key == ViewportKey.F && modifiers == ChordModifiers.None && architect.FlipTurn())
        {
            return true;
        }

        KeyBinding? binding = bindings.Find(Core.Architect.ArchitectTools.Section, key, modifiers);
        if (binding is not null && Core.Architect.ArchitectTools.RunStorey(architect, binding.Id))
        {
            return true;
        }

        ArchitectToolType tool;
        if (binding is not null && Core.Architect.ArchitectTools.TryGetTool(binding.Id, out tool))
        {
            ArchitectTools.Choose(tool);
            return true;
        }

        KeyBinding? viewport = bindings.Find(ViewportBindings.Viewport, key, modifiers);
        if (viewport is not null)
        {
            return RunArchitectViewportAction(architect, viewport.Id);
        }

        return Tools.FindByKey(key, modifiers) is not null;
    }

    // A viewport binding inside a building; false lets the scene's own handling run it.
    private bool RunArchitectViewportAction(ArchitectMode architect, string id)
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
                architect.DeleteSelected();
                return true;
            case ViewportBindings.SelectAll:
                architect.PickAllWalls(false);
                return true;
            case ViewportBindings.InvertSelection:
                architect.PickAllWalls(true);
                return true;
            case ViewportBindings.SelectNone:
                architect.Select(PlanPartType.None, -1);
                return true;
            default:
                return !IsViewKey(id);
        }
    }

    // The keys that only change the view or the gizmo, which work wherever the viewport is.
    private static bool IsViewKey(string id)
    {
        switch (id)
        {
            case ViewportBindings.Select:
            case ViewportBindings.Move:
            case ViewportBindings.Rotate:
            case ViewportBindings.Scale:
            case ViewportBindings.Frame:
            case ViewportBindings.FrameAll:
            case ViewportBindings.GameView:
                return true;
            default:
                return false;
        }
    }

    /// <summary>Draws the building entered or the one being drawn, instead of the scene's icons.</summary>
    private bool DrawArchitect(OverlayBuilder overlay, int viewportHeight)
    {
        ArchitectMode? architect = Architect;
        if (architect is not null)
        {
            architect.Draw(overlay, viewportHeight);
            return true;
        }

        BuildingDrawMode? draw = BuildingDraw;
        if (draw is not null)
        {
            draw.Draw(overlay, viewportHeight);
            return true;
        }

        return false;
    }

    /// <summary>Places the labels of the building entered or drawn beside their points, every frame, those behind the camera left out.</summary>
    public void UpdateArchitect(int width, int height, double scaling)
    {
        _architectLabels.Clear();
        ArchitectMode? architect = Architect;
        BuildingDrawMode? draw = BuildingDraw;
        if (architect is not null)
        {
            architect.CollectLabels(_architectLabels);
        }
        else if (draw is not null)
        {
            draw.CollectLabels(_architectLabels);
        }
        else if (ShowsLabels)
        {
            Landscape.Tool!.CollectLabels(_architectLabels);
        }
        else
        {
            if (ArchitectLabels.Count > 0)
            {
                ArchitectLabels.Clear();
            }

            return;
        }

        int shown = 0;
        int wide = System.Math.Max(width, 1);
        int high = System.Math.Max(height, 1);
        Vector3 eye = Camera.Forward;
        for (int index = 0; index < _architectLabels.Count; index++)
        {
            ArchitectLabel label = _architectLabels[index];
            Vector3 toLabel = label.Point - Camera.Position;
            if (Camera.Projection == CameraProjection.Perspective && Vector3.Dot(toLabel, eye) <= 0)
            {
                continue;
            }

            Vector2 pixel = Camera.Project(label.Point, wide, high);
            Vector2 centre = pixel / (float)scaling;
            centre.Y = centre.Y - ArchitectLabelGap;
            ArchitectLabels.Place(shown, centre.X, centre.Y, label.Title, label.Detail, label.Kind);
            shown++;
        }

        ArchitectLabels.Trim(shown);
    }

    private void NotifyArchitect()
    {
        OnPropertyChanged(nameof(Mode));
        OnPropertyChanged(nameof(Architect));
        OnPropertyChanged(nameof(BuildingDraw));
        OnPropertyChanged(nameof(IsArchitect));
        OnPropertyChanged(nameof(IsDrawingBuilding));
        OnPropertyChanged(nameof(ShowsArchitectLabels));
        OnPropertyChanged(nameof(ShowsLabels));
        ArchitectTools.Refresh();
        ToolRail.Refresh();
    }
}
