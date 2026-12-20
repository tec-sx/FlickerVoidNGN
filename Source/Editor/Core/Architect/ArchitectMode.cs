using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Buildings;
using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Gizmos;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Undo;
using Straylight.Editor.Core.Viewports;
using Straylight.Engine.Services.SLMath;
using Straylight.Extensions.Gameplay.Architect.Making;
using Straylight.Extensions.Gameplay.Architect.Plans;
using Straylight.Framework.Entities;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Architect;

/// <summary>
/// The viewport's mode while a building is entered in place (a double-click on it): the rest of the scene is drawn black and white,
/// clicks pick its walls, corners, openings and rooms, a picked wall is pushed along its normal, a corner moved, an opening slid along
/// its wall and a wall's own height dragged by its green handle; the Wall tool draws inside walls, the Opening tool cuts openings and
/// the Fitting tool places a door or window from a pack, which cuts its own. Every change is written to the entity's <c>building</c>
/// row and shown at once; undo and save stay the scene's.
/// </summary>
public sealed class ArchitectMode : IViewportMode, IDisposable
{
    public const string BuildingKind = "building";

    /// <summary>How near the mouse must be to a corner, in pixels, to take it.</summary>
    public const float CornerReach = 12;

    /// <summary>How near the mouse must be to a wall's height handle, in pixels, to take it.</summary>
    public const float HandleReach = 10;

    /// <summary>The lowest a wall's own height goes, in metres.</summary>
    public const float LowestWall = 0.2f;

    public static readonly Vector4 WallColor = new Vector4(0.85f, 0.8f, 0.7f, 0.55f);
    public static readonly Vector4 SelectedColor = EditorIcons.SelectedColor;
    public static readonly Vector4 HoverColor = new Vector4(1, 0.9f, 0.5f, 1);
    public static readonly Vector4 HandleColor = new Vector4(0.45f, 0.85f, 0.3f, 1);
    public static readonly Vector4 OpeningColor = new Vector4(0.55f, 0.75f, 1, 0.9f);
    public static readonly Vector4 PreviewColor = new Vector4(1, 0.75f, 0.2f, 1);

    private readonly EditorScene _scene;
    private readonly EditorCamera _camera;
    private readonly Entity _building;
    private readonly GizmoSnap _snap;
    private BuildingPlan _plan;
    private JsonNode? _readRow;
    private Matrix4x4 _world = Matrix4x4.Identity;
    private Matrix4x4 _toLocal = Matrix4x4.Identity;
    private int _width = 1;
    private int _height = 1;
    private ArchitectDragType _drag;
    private string _dragStart = string.Empty;
    private Vector3 _dragFrom;
    private float _dragLevel;
    private Vector2 _pressPixel;
    private float _startHeight;
    private bool _dragMoved;
    private bool _hasWallStart;
    private Vector2 _wallStart;
    private bool _hasHoverFloor;
    private Vector2 _hoverFloor;
    private PlanPick _hover = PlanPick.None;
    private ArchitectToolType _tool;
    private FittingChoice? _fitting;
    private bool _handlePicked;
    private readonly OpeningOverlay _openingOverlay = new OpeningOverlay();
    private readonly PlanOpening _openingDraft = MakeDraft();
    private readonly PlanOpening _fittingDraft = MakeDraft();

    private ArchitectMode(EditorScene scene, EditorCamera camera, Entity building, GizmoSnap snap, BuildingPlan plan)
    {
        _scene = scene;
        _camera = camera;
        _building = building;
        _snap = snap;
        _plan = plan;
        _readRow = building.Entry[BuildingKind];
        SelectedType = PlanPartType.None;
        SelectedId = -1;
        scene.Edited += HandleEdited;
        scene.View.GreyAllBut(building.Id);
        PlaceWorld();
    }

    /// <summary>Enters the entity's building in place; null, with the reason, when it has none or its plan can't be read.</summary>
    public static ArchitectMode? Enter(EditorScene scene, EditorCamera camera, Entity building, GizmoSnap snap, out string problem)
    {
        JsonNode? row = building.Entry[BuildingKind];
        if (row is null)
        {
            problem = building.Name + " is no building.";
            return null;
        }

        BuildingPlan? plan = ReadPlan(row.ToJsonString(), out problem);
        if (plan is null)
        {
            problem = building.Name + ": " + problem;
            return null;
        }

        if (plan.Storeys.Count == 0)
        {
            plan.Storeys.Add(new PlanStorey());
        }

        return new ArchitectMode(scene, camera, building, snap, plan);
    }

    /// <summary>The plan in the text of a building row, or null with what is wrong.</summary>
    public static BuildingPlan? ReadPlan(string text, out string problem)
    {
        using JsonDocument document = JsonDocument.Parse(text);
        BuildingPlan plan;
        if (!PlanJson.TryRead(document.RootElement, out plan, out problem))
        {
            return null;
        }

        return plan;
    }

    /// <summary>The plan as its row writes it.</summary>
    public static string WritePlan(BuildingPlan plan)
    {
        using MemoryStream stream = new MemoryStream();
        using (Utf8JsonWriter writer = new Utf8JsonWriter(stream))
        {
            PlanJson.Write(writer, plan);
        }

        byte[] bytes = stream.ToArray();
        return Encoding.UTF8.GetString(bytes);
    }

    public event Action? Changed;

    /// <summary>Raised with what the mode did or why it couldn't, for the status line.</summary>
    public event Action<string>? Reported;

    /// <summary>The building entered.</summary>
    public Entity Building
    {
        get { return _building; }
    }

    public UndoHistory History
    {
        get { return _scene.History; }
    }

    /// <summary>The plan as it is now; change it through the mode's edits so it is written.</summary>
    public BuildingPlan Plan
    {
        get { return _plan; }
    }

    /// <summary>The storey the tools work on: the first, as the Architect has one storey for now.</summary>
    public PlanStorey Storey
    {
        get { return _plan.Storeys[0]; }
    }

    public ArchitectToolType Tool
    {
        get { return _tool; }
        set
        {
            if (_tool == value)
            {
                return;
            }

            CancelDrag();
            _tool = value;
            _hasWallStart = false;
            if (value == ArchitectToolType.Opening || value == ArchitectToolType.Fitting)
            {
                SelectedType = PlanPartType.None;
                SelectedId = -1;
            }

            Changed?.Invoke();
        }
    }

    public PlanPartType SelectedType { get; private set; }

    /// <summary>The id of the selected wall, corner or opening, or the index of the selected room; -1 for none.</summary>
    public int SelectedId { get; private set; }

    /// <summary>The fitting the Fitting tool places; picking one starts the next opening from its look.</summary>
    public FittingChoice? Fitting
    {
        get { return _fitting; }
        set
        {
            _fitting = value;
            if (value is not null)
            {
                _fittingDraft.CopyLook(value.Opening);
            }

            Changed?.Invoke();
        }
    }

    /// <summary>
    /// The opening the tool in hand places next, which the Tool tab edits before it is placed: the Opening tool's doorway, or the
    /// picked fitting's look for the Door or window tool.
    /// </summary>
    public PlanOpening Draft
    {
        get
        {
            if (_tool == ArchitectToolType.Fitting)
            {
                return _fittingDraft;
            }

            return _openingDraft;
        }
    }

    /// <summary>The opening the Tool tab shows: the one picked, else the one the tool in hand places next, else none.</summary>
    public PlanOpening? EditedOpening
    {
        get
        {
            PlanOpening? picked = SelectedOpening;
            if (picked is not null)
            {
                return picked;
            }

            if (_tool == ArchitectToolType.Opening || _tool == ArchitectToolType.Fitting)
            {
                return Draft;
            }

            return null;
        }
    }

    /// <summary>Whether the Tool tab edits the opening the tool places next, which is no part of the plan yet.</summary>
    public bool EditsDraft
    {
        get { return SelectedOpening is null && EditedOpening is not null; }
    }

    /// <summary>Whether a drag is under way.</summary>
    public bool IsDragging
    {
        get { return _drag != ArchitectDragType.None; }
    }

    /// <summary>Whether the Wall tool has its first point and waits for the next.</summary>
    public bool IsDrawingWall
    {
        get { return _hasWallStart; }
    }

    /// <summary>How far an opening's side keeps from its wall's ends.</summary>
    public float Clearance
    {
        get { return (_plan.Wall / 2) + PlanEdits.EndClearance; }
    }

    public PlanWall? SelectedWall
    {
        get
        {
            if (SelectedType != PlanPartType.Wall)
            {
                return null;
            }

            return Storey.FindWall(SelectedId);
        }
    }

    public PlanOpening? SelectedOpening
    {
        get
        {
            if (SelectedType != PlanPartType.Opening)
            {
                return null;
            }

            return Storey.FindOpening(SelectedId);
        }
    }

    public PlanCorner? SelectedCorner
    {
        get
        {
            if (SelectedType != PlanPartType.Corner)
            {
                return null;
            }

            return Storey.FindCorner(SelectedId);
        }
    }

    public PlanRoom? SelectedRoom
    {
        get
        {
            if (SelectedType != PlanPartType.Room || SelectedId < 0 || SelectedId >= Storey.Rooms.Count)
            {
                return null;
            }

            return Storey.Rooms[SelectedId];
        }
    }

    public void Select(PlanPartType type, int id)
    {
        _handlePicked = false;
        SelectedType = type;
        SelectedId = id;
        if (type == PlanPartType.None)
        {
            SelectedId = -1;
        }

        Changed?.Invoke();
    }

    /// <summary>Tells that the opening the tool places next was changed in the Tool tab: no step, as it is no part of the plan.</summary>
    public void EditDraft()
    {
        Changed?.Invoke();
    }

    /// <summary>Begins a change of the plan made from the Tool tab: call <see cref="Apply"/> after changing <see cref="Plan"/>.</summary>
    public void Apply(string name)
    {
        PlanEdits.KeepOpenings(Storey, Clearance);
        History.BeginGroup(name);
        Write();
        History.EndGroup();
        Changed?.Invoke();
    }

    public void PointerPressed(Vector2 pixel, int width, int height)
    {
        _width = width;
        _height = height;
        PlaceWorld();
        Ray ray = GetLocalRay(pixel);
        if (_tool == ArchitectToolType.Wall)
        {
            PressWall(ray);
            return;
        }

        if (_tool == ArchitectToolType.Opening || _tool == ArchitectToolType.Fitting)
        {
            PressOpening(ray);
            return;
        }

        PlanOpening? selectedOpening = SelectedOpening;
        if (_tool == ArchitectToolType.Select && selectedOpening is not null && selectedOpening.Door is not null && HitsDoorHandle(selectedOpening, pixel))
        {
            BeginDrag(ArchitectDragType.Handle, "Move " + OpeningName(selectedOpening) + "'s handle", pixel, ray, Storey.Level);
            _handlePicked = true;
            Changed?.Invoke();
            return;
        }

        PlanWall? selectedWall = SelectedWall;
        if (_tool != ArchitectToolType.MoveCorner && selectedWall is not null && HitsHeightHandle(selectedWall, pixel))
        {
            _startHeight = BuildingPlan.GetHeight(Storey, selectedWall);
            BeginDrag(ArchitectDragType.Height, "Set " + WallName(selectedWall) + "'s height", pixel, ray, Storey.Level);
            return;
        }

        if (_tool != ArchitectToolType.PushWall)
        {
            int corner = FindCornerAt(pixel);
            if (corner >= 0)
            {
                Select(PlanPartType.Corner, corner);
                BeginDrag(ArchitectDragType.Corner, "Move corner", pixel, ray, Storey.Level);
                return;
            }
        }

        if (_tool == ArchitectToolType.MoveCorner)
        {
            Select(PlanPartType.None, -1);
            return;
        }

        PlanPick pick = PlanPicker.Pick(_plan, Storey, in ray);
        if (_tool == ArchitectToolType.PushWall && pick.Type == PlanPartType.Opening)
        {
            PlanOpening? through = Storey.FindOpening(pick.Id);
            pick.Type = PlanPartType.Wall;
            pick.Id = through!.Wall;
        }

        if (_tool == ArchitectToolType.PushWall && pick.Type != PlanPartType.Wall)
        {
            Select(PlanPartType.None, -1);
            return;
        }

        Select(pick.Type, pick.Id);
        if (pick.Type == PlanPartType.Wall)
        {
            PlanWall wall = Storey.FindWall(pick.Id)!;
            BeginDrag(ArchitectDragType.Push, "Push " + WallName(wall), pixel, ray, pick.Point.Y);
        }
        else if (pick.Type == PlanPartType.Opening)
        {
            BeginDrag(ArchitectDragType.Slide, "Slide " + OpeningName(Storey.FindOpening(pick.Id)!), pixel, ray, pick.Point.Y);
        }
    }

    public void PointerMoved(Vector2 pixel, int width, int height)
    {
        _width = width;
        _height = height;
        PlaceWorld();
        Ray ray = GetLocalRay(pixel);
        Vector3 floor;
        _hasHoverFloor = PlanPicker.TryGetFloorPoint(in ray, Storey.Level, out floor);
        _hoverFloor = Snap(new Vector2(floor.X, floor.Z));
        if (_drag != ArchitectDragType.None)
        {
            DragTo(pixel, ray);
            return;
        }

        _hover = PlanPicker.Pick(_plan, Storey, in ray);
        int corner = FindCornerAt(pixel);
        if (corner >= 0 && _tool != ArchitectToolType.PushWall && _tool != ArchitectToolType.Opening && _tool != ArchitectToolType.Fitting)
        {
            _hover.Type = PlanPartType.Corner;
            _hover.Id = corner;
        }
    }

    public void PointerLeft()
    {
        _hover = PlanPick.None;
        _hasHoverFloor = false;
    }

    public void PointerReleased()
    {
        if (_drag == ArchitectDragType.None)
        {
            return;
        }

        _drag = ArchitectDragType.None;
        if (_dragMoved)
        {
            History.EndGroup();
        }
        else
        {
            History.CancelGroup();
        }

        Changed?.Invoke();
    }

    public void Update()
    {
        PlaceWorld();
    }

    public bool Save()
    {
        return _scene.Save();
    }

    /// <summary>Puts a drag under way back as it started; false when there is none. The Wall tool's first point is let go too.</summary>
    public bool CancelDrag()
    {
        if (_hasWallStart && _drag == ArchitectDragType.None)
        {
            _hasWallStart = false;
            return true;
        }

        if (_drag == ArchitectDragType.None)
        {
            return false;
        }

        _drag = ArchitectDragType.None;
        string problem;
        BuildingPlan? start = ReadPlan(_dragStart, out problem);
        if (start is not null)
        {
            _plan = start;
            if (_dragMoved)
            {
                Write();
            }
        }

        History.CancelGroup();
        Changed?.Invoke();
        return true;
    }

    /// <summary>Takes the selected wall, corner or opening out, with the fittings of the openings that go; false for nothing selected.</summary>
    public bool DeleteSelected()
    {
        List<PlanOpening> freed = new List<PlanOpening>();
        string name;
        if (SelectedType == PlanPartType.Wall && SelectedWall is not null)
        {
            name = "Delete " + WallName(SelectedWall);
            History.BeginGroup(name);
            PlanEdits.RemoveWall(Storey, SelectedId, freed);
        }
        else if (SelectedType == PlanPartType.Corner && SelectedCorner is not null)
        {
            name = "Delete corner";
            History.BeginGroup(name);
            PlanEdits.RemoveCorner(Storey, SelectedId, freed, Clearance);
        }
        else if (SelectedType == PlanPartType.Opening && SelectedOpening is not null)
        {
            PlanOpening opening = SelectedOpening;
            name = "Delete " + OpeningName(opening);
            History.BeginGroup(name);
            Storey.Openings.Remove(opening);
            freed.Add(opening);
        }
        else
        {
            return false;
        }

        Write();
        for (int i = 0; i < freed.Count; i++)
        {
            DestroyFitting(freed[i]);
        }

        History.EndGroup();
        Select(PlanPartType.None, -1);
        Reported?.Invoke(name + ".");
        return true;
    }

    /// <summary>The name a wall goes by: Wall and its id.</summary>
    public static string WallName(PlanWall wall)
    {
        return "Wall " + wall.Id.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>The name an opening goes by: its fitting's, else Opening and its id.</summary>
    public string OpeningName(PlanOpening opening)
    {
        if (!opening.Fitting.IsNone)
        {
            string id = opening.Fitting.ToString();
            Entity? fitting = _scene.FindById(id);
            if (fitting is not null)
            {
                return fitting.Name;
            }
        }

        return "Opening " + opening.Id.ToString(CultureInfo.InvariantCulture);
    }

    public void Dispose()
    {
        _scene.Edited -= HandleEdited;
        _scene.View.GreyAllBut(null);
    }

    /// <summary>The labels over the building: rooms with their areas, the picked wall's length and height, an opening's place, a drag's amount.</summary>
    public void CollectLabels(List<ArchitectLabel> labels)
    {
        PlanStorey storey = Storey;
        for (int i = 0; i < storey.Rooms.Count; i++)
        {
            PlanRoom room = storey.Rooms[i];
            float area = PlanEdits.GetRoomArea(storey, room);
            Vector3 point = ToWorld(new Vector3(room.X, storey.Level + 0.05f, room.Z));
            string detail = Metres(area) + " m²";
            labels.Add(new ArchitectLabel(point, room.Name, detail, PlanLabelKind.Room));
        }

        PlanWall? wall = SelectedWall;
        if (wall is not null)
        {
            Vector3 top = GetHandlePoint(wall);
            float height = BuildingPlan.GetHeight(storey, wall);
            string about = "to the ceiling";
            if (wall.Height > 0)
            {
                about = "its own";
            }

            PlanLabelKind kind = PlanLabelKind.Dimension;
            if (_drag == ArchitectDragType.Height)
            {
                kind = PlanLabelKind.Drag;
            }

            labels.Add(new ArchitectLabel(top, Metres(height) + " m", about, kind));
            Vector2 start;
            Vector2 end;
            if (PlanGeometry.TryGetLine(storey, wall, out start, out end))
            {
                Vector2 middle = (start + end) / 2;
                Vector3 foot = ToWorld(new Vector3(middle.X, storey.Level, middle.Y));
                float length = Vector2.Distance(start, end);
                labels.Add(new ArchitectLabel(foot, Metres(length) + " m", WallName(wall), PlanLabelKind.Dimension));
            }
        }

        PlanOpening? opening = SelectedOpening;
        if (opening is not null)
        {
            Vector3 point;
            if (TryGetOpeningTop(opening, out point))
            {
                PlanLabelKind kind = PlanLabelKind.Dimension;
                if (_drag == ArchitectDragType.Slide)
                {
                    kind = PlanLabelKind.Drag;
                }

                labels.Add(new ArchitectLabel(point, OpeningName(opening), Metres(opening.Along) + " m along", kind));
            }
        }
    }

    /// <summary>Draws the plan over the building: its walls' outlines, corners and openings, what is picked and hovered, the height handle and the tool's preview.</summary>
    public void Draw(OverlayBuilder overlay, int viewportHeight)
    {
        PlaceWorld();
        PlanStorey storey = Storey;
        for (int i = 0; i < storey.Walls.Count; i++)
        {
            PlanWall wall = storey.Walls[i];
            Vector4 color = WallColor;
            float width = 1;
            bool whole = true;
            if (SelectedType == PlanPartType.Wall && SelectedId == wall.Id)
            {
                color = SelectedColor;
                width = 2.5f;
            }
            else if (_hover.Type == PlanPartType.Wall && _hover.Id == wall.Id)
            {
                color = HoverColor;
                width = 2;
            }
            else
            {
                whole = false;
            }

            DrawWall(overlay, storey, wall, color, width, whole);
        }

        for (int i = 0; i < storey.Openings.Count; i++)
        {
            PlanOpening opening = storey.Openings[i];
            Vector4 color = OpeningColor;
            float width = 1.5f;
            if (SelectedType == PlanPartType.Opening && SelectedId == opening.Id)
            {
                color = SelectedColor;
                width = 2.5f;
            }
            else if (_hover.Type == PlanPartType.Opening && _hover.Id == opening.Id)
            {
                color = HoverColor;
                width = 2;
            }

            bool isPicked = SelectedType == PlanPartType.Opening && SelectedId == opening.Id;
            bool isHovered = _hover.Type == PlanPartType.Opening && _hover.Id == opening.Id;
            if (_openingOverlay.Begin(_plan, storey, opening, opening.Wall, opening.Along, _world))
            {
                _openingOverlay.Draw(overlay, _camera.Position, color, width, isPicked, isHovered, isPicked && _handlePicked);
            }
        }

        for (int i = 0; i < storey.Corners.Count; i++)
        {
            PlanCorner corner = storey.Corners[i];
            Vector3 point = ToWorld(new Vector3(corner.X, storey.Level, corner.Z));
            bool selected = SelectedType == PlanPartType.Corner && SelectedId == corner.Id;
            bool hovered = _hover.Type == PlanPartType.Corner && _hover.Id == corner.Id;
            if (selected)
            {
                overlay.AddHandle(point, 6, SelectedColor, SelectedColor);
            }
            else if (hovered)
            {
                overlay.AddHandle(point, 5, HoverColor, HoverColor);
            }
            else
            {
                overlay.AddDot(point, 3, WallColor);
            }
        }

        PlanWall? picked = SelectedWall;
        if (picked is not null && _tool != ArchitectToolType.MoveCorner)
        {
            Vector3 handle = GetHandlePoint(picked);
            float perPixel = _camera.WorldUnitsPerPixel(handle, viewportHeight);
            Vector3 lift = new Vector3(0, 40 * perPixel, 0);
            Vector3 tip = handle + lift;
            overlay.AddLine(handle, tip, HandleColor, 2);
            overlay.AddCone(tip, tip + (lift * 0.35f), 5, HandleColor);
            overlay.AddHandle(handle, 5, HandleColor, HandleColor);
        }

        DrawPreview(overlay, storey);
    }

    private void DrawPreview(OverlayBuilder overlay, PlanStorey storey)
    {
        if (_tool == ArchitectToolType.Wall && _hasHoverFloor)
        {
            Vector3 hover = ToWorld(new Vector3(_hoverFloor.X, storey.Level, _hoverFloor.Y));
            overlay.AddDot(hover, 4, PreviewColor);
            if (_hasWallStart)
            {
                Vector3 start = ToWorld(new Vector3(_wallStart.X, storey.Level, _wallStart.Y));
                overlay.AddDashedLine(start, hover, PreviewColor, 2);
                overlay.AddDot(start, 4, PreviewColor);
            }

            return;
        }

        if ((_tool != ArchitectToolType.Opening && _tool != ArchitectToolType.Fitting) || _drag != ArchitectDragType.None)
        {
            return;
        }

        int wallId;
        float along;
        if (!TryGetHoveredWall(out wallId, out along))
        {
            return;
        }

        if (_openingOverlay.Begin(_plan, storey, Draft, wallId, along, _world))
        {
            _openingOverlay.Draw(overlay, _camera.Position, PreviewColor, 2, false, false, false);
        }
    }

    // A wall's top outline; whole, as when picked or under the mouse, its box with the edges the wall hides too.
    private void DrawWall(OverlayBuilder overlay, PlanStorey storey, PlanWall wall, Vector4 color, float width, bool whole)
    {
        Vector2 startLeft;
        Vector2 startRight;
        Vector2 endLeft;
        Vector2 endRight;
        PlanGeometry.GetSides(_plan, storey, wall, out startLeft, out startRight, out endLeft, out endRight);
        float bottom = storey.Level;
        float top = storey.Level + BuildingPlan.GetHeight(storey, wall);
        Span<Vector2> ring = stackalloc Vector2[4];
        ring[0] = startLeft;
        ring[1] = endLeft;
        ring[2] = endRight;
        ring[3] = startRight;
        for (int i = 0; i < 4; i++)
        {
            Vector2 a = ring[i];
            Vector2 b = ring[(i + 1) % 4];
            Vector3 lowA = ToWorld(new Vector3(a.X, bottom, a.Y));
            Vector3 lowB = ToWorld(new Vector3(b.X, bottom, b.Y));
            Vector3 highA = ToWorld(new Vector3(a.X, top, a.Y));
            Vector3 highB = ToWorld(new Vector3(b.X, top, b.Y));
            overlay.AddLine(highA, highB, color, width);
            if (!whole)
            {
                continue;
            }

            overlay.AddLine(lowA, lowB, color, width * 0.6f);
            overlay.AddLine(lowA, highA, color, width * 0.6f);
        }
    }

    // A doorway of a metre by 2.1 on the floor, with a look of its own, as the Opening tool starts.
    private static PlanOpening MakeDraft()
    {
        PlanOpening draft = new PlanOpening(0, 0, 0);
        draft.HasLook = true;
        draft.Lift = 0.9f;
        return draft;
    }

    private void PressWall(Ray ray)
    {
        Vector3 floor;
        if (!PlanPicker.TryGetFloorPoint(in ray, Storey.Level, out floor))
        {
            return;
        }

        Vector2 point = Snap(new Vector2(floor.X, floor.Z));
        if (!_hasWallStart)
        {
            _wallStart = point;
            _hasWallStart = true;
            Reported?.Invoke("Wall: click where it ends; Escape stops.");
            return;
        }

        History.BeginGroup("Draw wall");
        List<int> walls = PlanEdits.AddWall(Storey, _wallStart, point, false);
        if (walls.Count == 0)
        {
            History.CancelGroup();
            return;
        }

        Write();
        History.EndGroup();
        _wallStart = point;
        Select(PlanPartType.Wall, walls[walls.Count - 1]);
        Reported?.Invoke("Drew a wall; click on to go on, Escape stops.");
    }

    private void PressOpening(Ray ray)
    {
        int wallId;
        float along;
        PlanPick pick = PlanPicker.Pick(_plan, Storey, in ray);
        _hover = pick;
        if (!TryGetHoveredWall(out wallId, out along))
        {
            Reported?.Invoke("Click a wall to cut the opening through.");
            return;
        }

        if (_tool == ArchitectToolType.Fitting)
        {
            PlaceFitting(wallId, along);
            return;
        }

        History.BeginGroup("Add opening");
        int id = PlanEdits.AddOpening(Storey, wallId, along, _openingDraft, Clearance);
        Write();
        History.EndGroup();
        Select(PlanPartType.Opening, id);
        Reported?.Invoke("Added an opening; drag it along its wall.");
    }

    // The fitting's template placed under the building and the opening it cuts, which names it, as one step.
    private void PlaceFitting(int wallId, float along)
    {
        FittingChoice? fitting = Fitting;
        if (fitting is null)
        {
            Reported?.Invoke("Pick a fitting in the Tool tab first.");
            return;
        }

        History.BeginGroup("Place " + fitting.Name);
        JsonObject entry = new JsonObject();
        string name = NextFittingName(fitting.Name);
        entry[Straylight.Editor.Game.SceneEntity.NameKey] = name;
        entry[EditorScene.TemplateKey] = fitting.Path;
        Entity placed = _scene.AddEntity(entry);
        _scene.SetParent(placed, _building);
        int id = PlanEdits.AddOpening(Storey, wallId, along, _fittingDraft, Clearance);
        PlanOpening opening = Storey.FindOpening(id)!;
        opening.Fitting = EntityId.Parse(placed.Id);
        Write();
        History.EndGroup();
        Select(PlanPartType.Opening, id);
        Reported?.Invoke("Placed " + name + "; drag it along its wall.");
    }

    private string NextFittingName(string kind)
    {
        for (int number = 1; ; number++)
        {
            string name = kind + " " + number.ToString(CultureInfo.InvariantCulture);
            if (_scene.Find(name) is null)
            {
                return name;
            }
        }
    }

    private void DestroyFitting(PlanOpening opening)
    {
        if (opening.Fitting.IsNone)
        {
            return;
        }

        string id = opening.Fitting.ToString();
        Entity? fitting = _scene.FindById(id);
        if (fitting is not null)
        {
            _scene.DestroyEntity(fitting);
        }
    }

    // The wall the hovered pick lies on, and where along it, as an opening tool places on it.
    private bool TryGetHoveredWall(out int wallId, out float along)
    {
        wallId = -1;
        along = 0;
        if (_hover.Type == PlanPartType.Wall)
        {
            wallId = _hover.Id;
        }
        else if (_hover.Type == PlanPartType.Opening)
        {
            PlanOpening? opening = Storey.FindOpening(_hover.Id);
            if (opening is null)
            {
                return false;
            }

            wallId = opening.Wall;
        }
        else
        {
            return false;
        }

        PlanWall wall = Storey.FindWall(wallId)!;
        float length = PlanEdits.GetLength(Storey, wall);
        along = _snap.Apply(_hover.Along);
        float half = (Draft.Width / 2) + Clearance;
        if (length <= 2 * half)
        {
            along = length / 2;
        }
        else
        {
            along = Math.Clamp(along, half, length - half);
        }

        return true;
    }

    // A drag of a wall or an opening follows the mouse across the height it was taken at, so the part stays under the mouse.
    private void BeginDrag(ArchitectDragType type, string name, Vector2 pixel, Ray ray, float level)
    {
        _drag = type;
        _dragMoved = false;
        _pressPixel = pixel;
        _dragStart = WritePlan(_plan);
        _dragLevel = level;
        Vector3 floor;
        PlanPicker.TryGetFloorPoint(in ray, level, out floor);
        _dragFrom = floor;
        History.BeginGroup(name);
    }

    private void DragTo(Vector2 pixel, Ray ray)
    {
        string problem;
        BuildingPlan? start = ReadPlan(_dragStart, out problem);
        if (start is null)
        {
            return;
        }

        _plan = start;
        PlanStorey storey = Storey;
        Vector3 floor;
        bool onFloor = PlanPicker.TryGetFloorPoint(in ray, _dragLevel, out floor);
        if (_drag == ArchitectDragType.Height)
        {
            PlanWall? wall = storey.FindWall(SelectedId);
            if (wall is null)
            {
                return;
            }

            Vector3 handle = GetHandlePoint(wall);
            float perPixel = _camera.WorldUnitsPerPixel(handle, _height);
            float raised = (_pressPixel.Y - pixel.Y) * perPixel;
            float height = MathF.Max(_snap.Apply(_startHeight + raised), LowestWall);
            wall.Height = height;
            if (MathF.Abs(height - storey.Height) < 1e-3f)
            {
                wall.Height = 0;
            }
        }
        else if (_drag == ArchitectDragType.Push && onFloor)
        {
            PlanWall? wall = storey.FindWall(SelectedId);
            if (wall is null)
            {
                return;
            }

            Vector2 normal = PlanEdits.GetNormal(storey, wall);
            Vector3 moved = floor - _dragFrom;
            Vector2 across = new Vector2(moved.X, moved.Z);
            float distance = _snap.Apply(Vector2.Dot(across, normal));
            PlanEdits.PushWall(storey, wall.Id, distance, Clearance);
        }
        else if (_drag == ArchitectDragType.Corner && onFloor)
        {
            Vector2 point = Snap(new Vector2(floor.X, floor.Z));
            PlanEdits.MoveCorner(storey, SelectedId, point, Clearance);
        }
        else if (_drag == ArchitectDragType.Handle)
        {
            PlanOpening? opening = storey.FindOpening(SelectedId);
            if (opening is null || opening.Door is null || !_openingOverlay.Begin(_plan, storey, opening, opening.Wall, opening.Along, _world))
            {
                return;
            }

            Ray world = _camera.GetRay(pixel, _width, _height);
            if (!_openingOverlay.DragHandle(opening.Door, world, _snap.IsOn))
            {
                return;
            }
        }
        else if (_drag == ArchitectDragType.Slide && onFloor)
        {
            PlanOpening? opening = storey.FindOpening(SelectedId);
            PlanWall? wall = null;
            if (opening is not null)
            {
                wall = storey.FindWall(opening.Wall);
            }

            Vector2 lineStart;
            Vector2 lineEnd;
            if (opening is null || wall is null || !PlanGeometry.TryGetLine(storey, wall, out lineStart, out lineEnd))
            {
                return;
            }

            float distance;
            Vector2 point = new Vector2(floor.X, floor.Z);
            float along = PlanEdits.Project(lineStart, lineEnd, point, out distance);
            opening.Along = _snap.Apply(along);
            PlanEdits.KeepOpenings(storey, Clearance);
        }

        _dragMoved = true;
        Write();
        Changed?.Invoke();
    }

    // The plan written into the building's row, which the game shows at once.
    private void Write()
    {
        string text = WritePlan(_plan);
        JsonNode? node = JsonNode.Parse(text);
        _scene.SetComponent(_building, BuildingKind, node);
        _readRow = _building.Entry[BuildingKind];
    }

    // An undo or a change elsewhere: the plan is read again from the row.
    private void HandleEdited()
    {
        JsonNode? row = _building.Entry[BuildingKind];
        if (row is null || ReferenceEquals(row, _readRow) || _drag != ArchitectDragType.None)
        {
            return;
        }

        _readRow = row;
        string problem;
        BuildingPlan? plan = ReadPlan(row.ToJsonString(), out problem);
        if (plan is null)
        {
            return;
        }

        if (plan.Storeys.Count == 0)
        {
            plan.Storeys.Add(new PlanStorey());
        }

        _plan = plan;
        if (!IsSelectionThere())
        {
            SelectedType = PlanPartType.None;
            SelectedId = -1;
        }

        Changed?.Invoke();
    }

    private bool IsSelectionThere()
    {
        switch (SelectedType)
        {
            case PlanPartType.Wall:
                return SelectedWall is not null;
            case PlanPartType.Corner:
                return SelectedCorner is not null;
            case PlanPartType.Opening:
                return SelectedOpening is not null;
            case PlanPartType.Room:
                return SelectedRoom is not null;
            default:
                return true;
        }
    }

    private int FindCornerAt(Vector2 pixel)
    {
        PlanStorey storey = Storey;
        int best = -1;
        float nearest = CornerReach;
        for (int i = 0; i < storey.Corners.Count; i++)
        {
            PlanCorner corner = storey.Corners[i];
            Vector3 low = ToWorld(new Vector3(corner.X, storey.Level, corner.Z));
            Vector3 high = ToWorld(new Vector3(corner.X, storey.Level + storey.Height, corner.Z));
            Vector2 lowPixel = _camera.Project(low, _width, _height);
            Vector2 highPixel = _camera.Project(high, _width, _height);
            float distance = MathF.Min(Vector2.Distance(lowPixel, pixel), Vector2.Distance(highPixel, pixel));
            if (distance <= nearest)
            {
                nearest = distance;
                best = corner.Id;
            }
        }

        return best;
    }

    private bool HitsDoorHandle(PlanOpening opening, Vector2 pixel)
    {
        if (!_openingOverlay.Begin(_plan, Storey, opening, opening.Wall, opening.Along, _world))
        {
            return false;
        }

        return _openingOverlay.FindHandle(_camera, pixel, _width, _height, HandleReach) >= 0;
    }

    private bool HitsHeightHandle(PlanWall wall, Vector2 pixel)
    {
        Vector3 handle = GetHandlePoint(wall);
        Vector2 seen = _camera.Project(handle, _width, _height);
        return Vector2.Distance(seen, pixel) <= HandleReach;
    }

    // The middle of the wall's top, in the world, where its height handle stands.
    private Vector3 GetHandlePoint(PlanWall wall)
    {
        PlanStorey storey = Storey;
        Vector2 start;
        Vector2 end;
        PlanGeometry.TryGetLine(storey, wall, out start, out end);
        Vector2 middle = (start + end) / 2;
        float top = storey.Level + BuildingPlan.GetHeight(storey, wall);
        return ToWorld(new Vector3(middle.X, top, middle.Y));
    }

    private bool TryGetOpeningTop(PlanOpening opening, out Vector3 point)
    {
        point = Vector3.Zero;
        PlanStorey storey = Storey;
        PlanWall? wall = storey.FindWall(opening.Wall);
        Vector2 start;
        Vector2 end;
        if (wall is null || !PlanGeometry.TryGetLine(storey, wall, out start, out end) || Vector2.DistanceSquared(start, end) < 1e-8f)
        {
            return false;
        }

        OpeningShape shape = WallMaker.Resolve(opening, opening.Width, opening.Height, opening.Corners, BuildingPlan.GetHeight(storey, wall));
        Vector2 way = Vector2.Normalize(end - start);
        Vector2 middle = start + (way * shape.Along);
        point = ToWorld(new Vector3(middle.X, storey.Level + shape.Top, middle.Y));
        return true;
    }

    private Vector2 Snap(Vector2 point)
    {
        return new Vector2(_snap.Apply(point.X), _snap.Apply(point.Y));
    }

    private Ray GetLocalRay(Vector2 pixel)
    {
        Ray world = _camera.GetRay(pixel, _width, _height);
        Vector3 origin = Vector3.Transform(world.Origin, _toLocal);
        Vector3 along = Vector3.TransformNormal(world.Direction, _toLocal);
        Vector3 direction = Vector3.Normalize(along);
        return new Ray(origin, direction);
    }

    private Vector3 ToWorld(Vector3 local)
    {
        return Vector3.Transform(local, _world);
    }

    private void PlaceWorld()
    {
        if (!_scene.IsAlive(_building))
        {
            return;
        }

        Transform place = _scene.GetWorldTransform(_building);
        Matrix4x4 scale = Matrix4x4.CreateScale(place.Scale);
        Matrix4x4 turn = Matrix4x4.CreateFromQuaternion(place.Rotation);
        Matrix4x4 move = Matrix4x4.CreateTranslation(place.Position);
        Matrix4x4 scaled = scale * turn;
        _world = scaled * move;
        Matrix4x4 inverse;
        if (Matrix4x4.Invert(_world, out inverse))
        {
            _toLocal = inverse;
        }
    }

    private static string Metres(float value)
    {
        return value.ToString("0.00", CultureInfo.InvariantCulture);
    }
}
