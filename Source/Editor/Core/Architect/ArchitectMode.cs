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
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Architect.Making;
using Straylight.Extensions.Architect.Plans;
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
public sealed partial class ArchitectMode : IViewportMode, IDisposable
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
    private bool _narrowOnRelease;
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
    private readonly List<Vector2> _path = new List<Vector2>();
    private readonly List<int> _pickedWalls = new List<int>();
    private readonly List<Vector2> _pushNormals = new List<Vector2>();
    private readonly List<float> _pushDistances = new List<float>();
    private readonly List<Vector2> _lefts = new List<Vector2>();
    private readonly List<Vector2> _rights = new List<Vector2>();
    private Vector2 _roomStart;
    private Vector2 _roomEnd;
    private Vector2 _grab;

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
        StoreyIndex = plan.GetGround();
        _storeyId = plan.Storeys[StoreyIndex].Id;
        ShowStorey();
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

    /// <summary>Told why something asked for was not done.</summary>
    public event Action<string>? Refused;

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

    /// <summary>The storey the tools work on (<see cref="ChooseStorey"/>).</summary>
    public PlanStorey Storey
    {
        get { return _plan.Storeys[StoreyIndex]; }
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
            ShowStorey();
            if (value == ArchitectToolType.Opening || value == ArchitectToolType.Fitting)
            {
                SelectedType = PlanPartType.None;
                SelectedId = -1;
                _pickedWalls.Clear();
            }

            Changed?.Invoke();
            ReportHint();
        }
    }

    private void ReportHint()
    {
        string hint = ArchitectTools.GetHint(_tool);
        Reported?.Invoke(hint);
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

    /// <summary>The opening the Tool tab shows: the one the Opening or Door or window tool places next while it is in hand, else the one picked.</summary>
    public PlanOpening? EditedOpening
    {
        get
        {
            if (EditsDraft)
            {
                return Draft;
            }

            return SelectedOpening;
        }
    }

    /// <summary>Whether the Tool tab edits the opening the tool places next, which is no part of the plan yet: always while the tool is in hand.</summary>
    public bool EditsDraft
    {
        get { return _tool == ArchitectToolType.Opening || _tool == ArchitectToolType.Fitting; }
    }

    /// <summary>The pillar the Tool tab shows: the picked one, unless the Pillar tool is in hand, whose next pillar it edits then.</summary>
    public PlanPillar? EditedPillar
    {
        get
        {
            if (EditsNewPillar)
            {
                return null;
            }

            return SelectedPillar;
        }
    }

    /// <summary>Whether the Tool tab edits the Pillar tool's next pillar: always while the tool is in hand.</summary>
    public bool EditsNewPillar
    {
        get { return _tool == ArchitectToolType.Pillar; }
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

    public PlanPillar? SelectedPillar
    {
        get
        {
            if (SelectedType != PlanPartType.Pillar)
            {
                return null;
            }

            return Storey.FindPillar(SelectedId);
        }
    }

    /// <summary>How wide the Pillar tool's next pillar is.</summary>
    public float PillarSize { get; set; } = PlanPillar.DefaultSize;

    /// <summary>Whether the Pillar tool's next pillar is round.</summary>
    public bool PillarRound { get; set; }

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
        _pickedWalls.Clear();
        if (type == PlanPartType.None)
        {
            SelectedId = -1;
        }
        else if (type == PlanPartType.Wall)
        {
            _pickedWalls.Add(id);
        }

        ShowStorey();
        Changed?.Invoke();
    }

    /// <summary>The ids of the picked walls in the order picked, the selected one among them; empty when no wall is picked.</summary>
    public IReadOnlyList<int> PickedWallIds
    {
        get { return _pickedWalls; }
    }

    /// <summary>Whether the wall is one of the picked walls.</summary>
    public bool IsWallPicked(int wallId)
    {
        return SelectedType == PlanPartType.Wall && _pickedWalls.Contains(wallId);
    }

    /// <summary>
    /// Picks the wall: alone, or with <paramref name="additive"/> (Shift) beside the walls picked already, or dropped from them when it
    /// is one; whether it is picked after.
    /// </summary>
    public bool PickWall(int wallId, bool additive)
    {
        bool picked = IsWallPicked(wallId);
        if (additive && picked)
        {
            _pickedWalls.Remove(wallId);
            if (_pickedWalls.Count == 0)
            {
                Select(PlanPartType.None, -1);
                return false;
            }

            if (SelectedId == wallId)
            {
                SelectedId = _pickedWalls[_pickedWalls.Count - 1];
            }

            Changed?.Invoke();
            return false;
        }

        if (!additive || SelectedType != PlanPartType.Wall)
        {
            Select(PlanPartType.Wall, wallId);
            return true;
        }

        _handlePicked = false;
        _pickedWalls.Add(wallId);
        SelectedId = wallId;
        Changed?.Invoke();
        return true;
    }

    /// <summary>
    /// Picks every wall of the storey (A), or with <paramref name="invert"/> the walls that were not picked in place of those that were
    /// (Ctrl+I); nothing is picked when no wall is left.
    /// </summary>
    public void PickAllWalls(bool invert)
    {
        List<int> walls = new List<int>();
        List<PlanWall> all = Storey.Walls;
        for (int index = 0; index < all.Count; index++)
        {
            int id = all[index].Id;
            if (!invert || !IsWallPicked(id))
            {
                walls.Add(id);
            }
        }

        if (walls.Count == 0)
        {
            Select(PlanPartType.None, -1);
            return;
        }

        _handlePicked = false;
        _pickedWalls.Clear();
        _pickedWalls.AddRange(walls);
        SelectedType = PlanPartType.Wall;
        SelectedId = walls[walls.Count - 1];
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
        PointerPressed(pixel, width, height, false);
    }

    /// <summary>A click; with <paramref name="additive"/> (Shift) Select and Push wall add the wall clicked to the picked walls or drop it.</summary>
    public void PointerPressed(Vector2 pixel, int width, int height, bool additive)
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

        if (_tool == ArchitectToolType.Room)
        {
            PressRoom(pixel, ray);
            return;
        }

        if (_tool == ArchitectToolType.Pillar)
        {
            PressPillar(pixel, ray);
            return;
        }

        if (_tool == ArchitectToolType.SplitWall || _tool == ArchitectToolType.Arc)
        {
            PressOnWall(pixel, ray);
            return;
        }

        if (_tool == ArchitectToolType.Stairs)
        {
            PressStairs(pixel, ray);
            return;
        }

        if (_tool == ArchitectToolType.Elevator)
        {
            PressElevator(pixel, ray);
            return;
        }

        if (_tool == ArchitectToolType.Hole)
        {
            PressHole(pixel, ray);
            return;
        }

        if (_tool == ArchitectToolType.Roof)
        {
            if (!PressPickedRoof(pixel, ray))
            {
                PressRoof();
            }

            return;
        }

        if (_tool == ArchitectToolType.Select && PressPickedRoof(pixel, ray))
        {
            return;
        }

        if (_tool == ArchitectToolType.Select && (TakeStairsHandle(pixel, ray) || TakeElevatorHandle(pixel, ray)))
        {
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
            string name = "Set " + WallName(selectedWall) + "'s height";
            if (_pickedWalls.Count > 1)
            {
                name = "Set " + PickedWallsName() + "' height";
            }

            BeginDrag(ArchitectDragType.Height, name, pixel, ray, Storey.Level);
            return;
        }

        if (_tool == ArchitectToolType.Select || _tool == ArchitectToolType.MoveCorner)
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
        if (_tool == ArchitectToolType.Select)
        {
            PickBetweenStoreys(in ray, ref pick);
        }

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

        if (pick.Type == PlanPartType.Wall)
        {
            PressPickedWall(pick, pixel, ray, additive);
            return;
        }

        Select(pick.Type, pick.Id);
        if (pick.Type == PlanPartType.Opening)
        {
            BeginDrag(ArchitectDragType.Slide, "Slide " + OpeningName(Storey.FindOpening(pick.Id)!), pixel, ray, pick.Point.Y);
        }
        else if (pick.Type == PlanPartType.Pillar)
        {
            BeginPillarDrag(Storey.FindPillar(pick.Id)!, pixel, ray);
        }
        else if (pick.Type == PlanPartType.Stairs)
        {
            BeginStairsDrag(Storey.FindStairs(pick.Id)!, pixel, ray);
        }
        else if (pick.Type == PlanPartType.Elevator)
        {
            BeginElevatorDrag(_plan.FindElevator(pick.Id)!, pixel, ray, pick.Point.Y);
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
        if (_tool == ArchitectToolType.Select || _tool == ArchitectToolType.Stairs || _tool == ArchitectToolType.Elevator)
        {
            PickBetweenStoreys(in ray, ref _hover);
        }

        int corner = FindCornerAt(pixel);
        if (corner >= 0 && (_tool == ArchitectToolType.Select || _tool == ArchitectToolType.MoveCorner))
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

        if (_drag == ArchitectDragType.Rectangle)
        {
            ReleaseRoom();
            return;
        }

        if (_drag == ArchitectDragType.Hole)
        {
            ReleaseHole();
            return;
        }

        _drag = ArchitectDragType.None;
        if (_dragMoved)
        {
            if (MergeOverlaps())
            {
                Write();
            }

            History.EndGroup();
        }
        else
        {
            History.CancelGroup();
            if (_narrowOnRelease)
            {
                Select(PlanPartType.Wall, SelectedId);
            }
        }

        _narrowOnRelease = false;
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
        if (!IsSelectionThere())
        {
            Select(PlanPartType.None, -1);
        }

        Changed?.Invoke();
        return true;
    }

    /// <summary>Takes the selected wall, corner, opening or pillar out, with the fittings of the openings that go; false for nothing selected.</summary>
    public bool DeleteSelected()
    {
        List<PlanOpening> freed = new List<PlanOpening>();
        string name;
        if (SelectedType == PlanPartType.Wall && SelectedWall is not null)
        {
            name = "Delete " + PickedWallsName();
            History.BeginGroup(name);
            PlanEdits.RemoveWalls(Storey, _pickedWalls, freed);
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
        else if (SelectedType == PlanPartType.Pillar && SelectedPillar is not null)
        {
            PlanPillar pillar = SelectedPillar;
            name = "Delete " + PillarName(pillar);
            History.BeginGroup(name);
            Storey.Pillars.Remove(pillar);
        }
        else if (!RemoveBetweenStoreys(out name))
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

    /// <summary>The name a pillar goes by: Pillar and its id.</summary>
    public static string PillarName(PlanPillar pillar)
    {
        return "Pillar " + pillar.Id.ToString(CultureInfo.InvariantCulture);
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
        ShowUpTo(-1);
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
            if (PlanGeometry.TryGetPath(storey, wall, _path))
            {
                float length = PlanGeometry.GetLength(_path);
                Vector2 way;
                Vector2 middle = PlanGeometry.GetAlong(_path, length / 2, out way);
                Vector3 foot = ToWorld(new Vector3(middle.X, storey.Level, middle.Y));
                labels.Add(new ArchitectLabel(foot, Metres(length) + " m", WallName(wall), PlanLabelKind.Dimension));
            }

            if (_tool == ArchitectToolType.Arc && wall.IsArc)
            {
                string side = "in";
                if (wall.Bulge < 0)
                {
                    side = "out";
                }

                PlanLabelKind arcKind = PlanLabelKind.Dimension;
                if (_drag == ArchitectDragType.Arc)
                {
                    arcKind = PlanLabelKind.Drag;
                }

                Vector3 bend = GetArcHandle(wall);
                float reach = MathF.Abs(wall.Bulge);
                labels.Add(new ArchitectLabel(bend, "Arc", "bulge " + Metres(reach) + " m " + side, arcKind));
            }
        }

        LabelBetweenStoreys(labels, storey);
        PlanPillar? pillar = SelectedPillar;
        if (pillar is not null)
        {
            Vector3 head = ToWorld(new Vector3(pillar.X, storey.Level + storey.Height, pillar.Z));
            PlanLabelKind pillarKind = PlanLabelKind.Dimension;
            if (_drag == ArchitectDragType.Pillar)
            {
                pillarKind = PlanLabelKind.Drag;
            }

            string at = Metres(pillar.X) + ", " + Metres(pillar.Z);
            labels.Add(new ArchitectLabel(head, PillarName(pillar), at, pillarKind));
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
            if (IsWallPicked(wall.Id))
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

        for (int i = 0; i < storey.Pillars.Count; i++)
        {
            PlanPillar pillar = storey.Pillars[i];
            Vector4 color = WallColor;
            float width = 1;
            if (SelectedType == PlanPartType.Pillar && SelectedId == pillar.Id)
            {
                color = SelectedColor;
                width = 2.5f;
            }
            else if (_hover.Type == PlanPartType.Pillar && _hover.Id == pillar.Id)
            {
                color = HoverColor;
                width = 2;
            }

            Vector2 at = new Vector2(pillar.X, pillar.Z);
            DrawPillar(overlay, storey, at, pillar.Size, pillar.Round, color, width, false);
        }

        PlanWall? picked = SelectedWall;
        if (picked is not null && _tool == ArchitectToolType.Arc)
        {
            DrawArcHandle(overlay, storey, picked);
        }
        else if (picked is not null && _tool != ArchitectToolType.MoveCorner && _tool != ArchitectToolType.SplitWall)
        {
            Vector3 handle = GetHandlePoint(picked);
            float perPixel = _camera.WorldUnitsPerPixel(handle, viewportHeight);
            Vector3 lift = new Vector3(0, 40 * perPixel, 0);
            Vector3 tip = handle + lift;
            overlay.AddLine(handle, tip, HandleColor, 2);
            overlay.AddCone(tip, tip + (lift * 0.35f), 5, HandleColor);
            overlay.AddHandle(handle, 5, HandleColor, HandleColor);
        }

        DrawBetweenStoreys(overlay, storey);
        DrawPreview(overlay, storey);
    }

    private void DrawPreview(OverlayBuilder overlay, PlanStorey storey)
    {
        if (_tool == ArchitectToolType.Room && _drag == ArchitectDragType.Rectangle)
        {
            Vector2 low = Vector2.Min(_roomStart, _roomEnd);
            Vector2 high = Vector2.Max(_roomStart, _roomEnd);
            Vector3 a = ToWorld(new Vector3(low.X, storey.Level, low.Y));
            Vector3 b = ToWorld(new Vector3(high.X, storey.Level, low.Y));
            Vector3 c = ToWorld(new Vector3(high.X, storey.Level, high.Y));
            Vector3 d = ToWorld(new Vector3(low.X, storey.Level, high.Y));
            overlay.AddDashedLine(a, b, PreviewColor, 2);
            overlay.AddDashedLine(b, c, PreviewColor, 2);
            overlay.AddDashedLine(c, d, PreviewColor, 2);
            overlay.AddDashedLine(d, a, PreviewColor, 2);
            return;
        }

        if (_tool == ArchitectToolType.Room && _hasHoverFloor && _drag == ArchitectDragType.None)
        {
            Vector3 hover = ToWorld(new Vector3(_hoverFloor.X, storey.Level, _hoverFloor.Y));
            overlay.AddDot(hover, 4, PreviewColor);
            return;
        }

        if (_tool == ArchitectToolType.Pillar && _hasHoverFloor && _drag == ArchitectDragType.None && _hover.Type != PlanPartType.Pillar)
        {
            DrawPillar(overlay, storey, _hoverFloor, PillarSize, PillarRound, PreviewColor, 2, true);
            return;
        }

        if (_tool == ArchitectToolType.SplitWall && _drag == ArchitectDragType.None)
        {
            DrawSplitPreview(overlay, storey);
            return;
        }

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

    // A wall's top outline along its centre line's pieces; whole, as when picked or under the mouse, its box with the edges the wall
    // hides too.
    private void DrawWall(OverlayBuilder overlay, PlanStorey storey, PlanWall wall, Vector4 color, float width, bool whole)
    {
        if (!PlanGeometry.TryGetPath(storey, wall, _path))
        {
            return;
        }

        PlanGeometry.GetSides(_plan, storey, wall, _path, _lefts, _rights);
        float bottom = storey.Level;
        float top = storey.Level + BuildingPlan.GetHeight(storey, wall);
        int last = _lefts.Count - 1;
        for (int i = 0; i < last; i++)
        {
            DrawEdge(overlay, _lefts[i], _lefts[i + 1], bottom, top, color, width, whole);
            DrawEdge(overlay, _rights[i], _rights[i + 1], bottom, top, color, width, whole);
        }

        DrawEdge(overlay, _lefts[0], _rights[0], bottom, top, color, width, whole);
        DrawEdge(overlay, _lefts[last], _rights[last], bottom, top, color, width, whole);
        if (!whole)
        {
            return;
        }

        DrawUpright(overlay, _lefts[0], bottom, top, color, width);
        DrawUpright(overlay, _rights[0], bottom, top, color, width);
        DrawUpright(overlay, _lefts[last], bottom, top, color, width);
        DrawUpright(overlay, _rights[last], bottom, top, color, width);
    }

    // One edge of a wall's outline at its top, and at its foot too when it is drawn whole.
    private void DrawEdge(OverlayBuilder overlay, Vector2 a, Vector2 b, float bottom, float top, Vector4 color, float width, bool whole)
    {
        Vector3 highA = ToWorld(new Vector3(a.X, top, a.Y));
        Vector3 highB = ToWorld(new Vector3(b.X, top, b.Y));
        overlay.AddLine(highA, highB, color, width);
        if (!whole)
        {
            return;
        }

        Vector3 lowA = ToWorld(new Vector3(a.X, bottom, a.Y));
        Vector3 lowB = ToWorld(new Vector3(b.X, bottom, b.Y));
        overlay.AddLine(lowA, lowB, color, width * 0.6f);
    }

    private void DrawUpright(OverlayBuilder overlay, Vector2 at, float bottom, float top, Vector4 color, float width)
    {
        Vector3 low = ToWorld(new Vector3(at.X, bottom, at.Y));
        Vector3 high = ToWorld(new Vector3(at.X, top, at.Y));
        overlay.AddLine(low, high, color, width * 0.6f);
    }

    // A pillar's outline at its foot and head, square or round, with its uprights; dashed for the one the tool would stand.
    private void DrawPillar(OverlayBuilder overlay, PlanStorey storey, Vector2 at, float size, bool round, Vector4 color, float width, bool dashed)
    {
        const int RoundSides = 16;
        float half = size / 2;
        int count = 4;
        if (round)
        {
            count = RoundSides;
        }

        Span<Vector2> ring = stackalloc Vector2[RoundSides];
        if (round)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = MathF.Tau * i / count;
                ring[i] = at + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * half);
            }
        }
        else
        {
            ring[0] = at + new Vector2(-half, -half);
            ring[1] = at + new Vector2(half, -half);
            ring[2] = at + new Vector2(half, half);
            ring[3] = at + new Vector2(-half, half);
        }

        float bottom = storey.Level;
        float top = storey.Level + storey.Height;
        for (int i = 0; i < count; i++)
        {
            Vector2 a = ring[i];
            Vector2 b = ring[(i + 1) % count];
            Vector3 lowA = ToWorld(new Vector3(a.X, bottom, a.Y));
            Vector3 lowB = ToWorld(new Vector3(b.X, bottom, b.Y));
            Vector3 highA = ToWorld(new Vector3(a.X, top, a.Y));
            Vector3 highB = ToWorld(new Vector3(b.X, top, b.Y));
            if (dashed)
            {
                overlay.AddDashedLine(lowA, lowB, color, width);
                overlay.AddDashedLine(highA, highB, color, width);
            }
            else
            {
                overlay.AddLine(lowA, lowB, color, width * 0.6f);
                overlay.AddLine(highA, highB, color, width);
            }

            bool upright = !round || i % 4 == 0;
            if (upright && !dashed)
            {
                overlay.AddLine(lowA, highA, color, width * 0.6f);
            }
        }
    }

    // The Arc tool's handle on the picked wall, as the old editor drew it: the chord dashed at the wall's top, a line from its middle to
    // the arc's, and handles at its ends and on the arc.
    private void DrawArcHandle(OverlayBuilder overlay, PlanStorey storey, PlanWall wall)
    {
        Vector2 first;
        Vector2 last;
        if (!PlanGeometry.TryGetLine(storey, wall, out first, out last))
        {
            return;
        }

        float top = storey.Level + BuildingPlan.GetHeight(storey, wall);
        Vector3 chordFrom = ToWorld(new Vector3(first.X, top, first.Y));
        Vector3 chordTo = ToWorld(new Vector3(last.X, top, last.Y));
        Vector2 middle = (first + last) / 2;
        Vector3 chordMiddle = ToWorld(new Vector3(middle.X, top, middle.Y));
        Vector3 handle = GetArcHandle(wall);
        overlay.AddDashedLine(chordFrom, chordTo, WallColor, 1);
        overlay.AddLine(chordMiddle, handle, SelectedColor, 2.5f);
        overlay.AddHandle(chordFrom, 3.5f, WallColor, WallColor);
        overlay.AddHandle(chordTo, 3.5f, WallColor, WallColor);
        overlay.AddHandle(handle, 4.5f, SelectedColor, HandleColor);
    }

    // The middle of the wall's arc at its top, in the world.
    private Vector3 GetArcHandle(PlanWall wall)
    {
        PlanStorey storey = Storey;
        float top = storey.Level + BuildingPlan.GetHeight(storey, wall);
        if (!PlanGeometry.TryGetPath(storey, wall, _path))
        {
            return ToWorld(new Vector3(0, top, 0));
        }

        float length = PlanGeometry.GetLength(_path);
        Vector2 way;
        Vector2 bent = PlanGeometry.GetAlong(_path, length / 2, out way);
        return ToWorld(new Vector3(bent.X, top, bent.Y));
    }

    // Where the Split wall tool would put its corner on the wall under the mouse: a dot on its foot and a line up it.
    private void DrawSplitPreview(OverlayBuilder overlay, PlanStorey storey)
    {
        int wallId;
        float along;
        if (!TryGetWallUnderMouse(out wallId, out along))
        {
            return;
        }

        PlanWall wall = storey.FindWall(wallId)!;
        if (!PlanGeometry.TryGetPath(storey, wall, _path))
        {
            return;
        }

        Vector2 way;
        Vector2 point = PlanGeometry.GetAlong(_path, along, out way);
        float top = storey.Level + BuildingPlan.GetHeight(storey, wall);
        Vector3 foot = ToWorld(new Vector3(point.X, storey.Level, point.Y));
        Vector3 head = ToWorld(new Vector3(point.X, top, point.Y));
        overlay.AddLine(foot, head, PreviewColor, 2);
        overlay.AddDot(foot, 4, PreviewColor);
        overlay.AddDot(head, 4, PreviewColor);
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
        int last = walls[walls.Count - 1];
        if (Storey.FindWall(last) is not null)
        {
            Select(PlanPartType.Wall, last);
        }
        Reported?.Invoke("Drew a wall; click on to go on, Escape stops.");
    }

    // The Split wall tool cuts the wall under the mouse with a corner; the Arc tool picks it and drags its middle sideways.
    private void PressOnWall(Vector2 pixel, Ray ray)
    {
        _hover = PlanPicker.Pick(_plan, Storey, in ray);
        int wallId;
        float along;
        if (!TryGetWallUnderMouse(out wallId, out along))
        {
            Select(PlanPartType.None, -1);
            if (_tool == ArchitectToolType.SplitWall)
            {
                Refused?.Invoke("Click a wall where it should be split.");
            }
            else
            {
                Refused?.Invoke("Click a wall to bend it, then drag its middle sideways.");
            }

            return;
        }

        PlanWall wall = Storey.FindWall(wallId)!;
        if (_tool == ArchitectToolType.SplitWall)
        {
            History.BeginGroup("Split " + WallName(wall));
            int corner = PlanEdits.SplitWall(Storey, wallId, along);
            if (corner < 0)
            {
                History.CancelGroup();
                Refused?.Invoke("A wall is split away from its ends.");
                return;
            }

            Write();
            History.EndGroup();
            Select(PlanPartType.Corner, corner);
            Reported?.Invoke("Split " + WallName(wall) + ".");
            return;
        }

        Select(PlanPartType.Wall, wallId);
        BeginDrag(ArchitectDragType.Arc, "Arc " + WallName(wall), pixel, ray, _hover.Point.Y);
    }

    // The wall the pick under the mouse lies on, through an opening too, and where along it, snapped.
    private bool TryGetWallUnderMouse(out int wallId, out float along)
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

        along = _snap.Apply(_hover.Along);
        return Storey.FindWall(wallId) is not null;
    }

    // The Room tool takes the first corner of its rectangle where it is pressed, and draws the room when let go.
    private void PressRoom(Vector2 pixel, Ray ray)
    {
        Vector3 floor;
        if (!PlanPicker.TryGetFloorPoint(in ray, Storey.Level, out floor))
        {
            return;
        }

        _roomStart = Snap(new Vector2(floor.X, floor.Z));
        _roomEnd = _roomStart;
        Select(PlanPartType.None, -1);
        BeginDrag(ArchitectDragType.Rectangle, "Draw room", pixel, ray, Storey.Level);
    }

    private void ReleaseRoom()
    {
        _drag = ArchitectDragType.None;
        string name = PlanEdits.NextRoomName(Storey);
        if (!PlanEdits.AddRoom(Storey, _roomStart, _roomEnd, name))
        {
            History.CancelGroup();
            ReportHint();
            Changed?.Invoke();
            return;
        }

        Write();
        History.EndGroup();
        for (int i = 0; i < Storey.Rooms.Count; i++)
        {
            if (Storey.Rooms[i].Name == name)
            {
                Select(PlanPartType.Room, i);
            }
        }

        Reported?.Invoke("Drew " + name + ".");
        Changed?.Invoke();
    }

    // The Pillar tool takes a pillar under the mouse to move it, else stands a new one there and moves it while the button is held.
    private void PressPillar(Vector2 pixel, Ray ray)
    {
        _hover = PlanPicker.Pick(_plan, Storey, in ray);
        if (_hover.Type == PlanPartType.Pillar)
        {
            PlanPillar existing = Storey.FindPillar(_hover.Id)!;
            Select(PlanPartType.Pillar, existing.Id);
            BeginPillarDrag(existing, pixel, ray);
            return;
        }

        Vector3 floor;
        if (!PlanPicker.TryGetFloorPoint(in ray, Storey.Level, out floor))
        {
            return;
        }

        Vector2 at = Snap(new Vector2(floor.X, floor.Z));
        History.BeginGroup("Add pillar");
        int id = PlanEdits.AddPillar(Storey, at, PillarSize, PillarRound);
        Write();
        History.EndGroup();
        PlanPillar added = Storey.FindPillar(id)!;
        Select(PlanPartType.Pillar, id);
        BeginPillarDrag(added, pixel, ray);
        Reported?.Invoke("Stood " + PillarName(added) + "; drag to move it.");
    }

    // A press on a wall picks it (Shift adds or drops it) and pushes every picked wall; a press without a drag on one of several
    // picked walls picks only it when let go.
    private void PressPickedWall(PlanPick pick, Vector2 pixel, Ray ray, bool additive)
    {
        bool several = !additive && IsWallPicked(pick.Id) && _pickedWalls.Count > 1;
        if (several)
        {
            SelectedId = pick.Id;
            _handlePicked = false;
            Changed?.Invoke();
        }
        else if (!PickWall(pick.Id, additive))
        {
            return;
        }

        BeginDrag(ArchitectDragType.Push, "Push " + PickedWallsName(), pixel, ray, pick.Point.Y);
        _narrowOnRelease = several;
    }

    // The picked walls' name for a step: the wall's own name, or how many walls.
    private string PickedWallsName()
    {
        if (_pickedWalls.Count > 1)
        {
            return _pickedWalls.Count.ToString(CultureInfo.InvariantCulture) + " walls";
        }

        PlanWall? wall = SelectedWall;
        if (wall is null)
        {
            return "wall";
        }

        return WallName(wall);
    }

    // Drops picked walls the plan no longer has; the selected one becomes the last left, or nothing is picked.
    private void KeepPickedWalls()
    {
        if (SelectedType != PlanPartType.Wall)
        {
            return;
        }

        for (int i = _pickedWalls.Count - 1; i >= 0; i--)
        {
            if (Storey.FindWall(_pickedWalls[i]) is null)
            {
                _pickedWalls.RemoveAt(i);
            }
        }

        if (_pickedWalls.Count == 0)
        {
            Select(PlanPartType.None, -1);
            return;
        }

        if (!_pickedWalls.Contains(SelectedId))
        {
            SelectedId = _pickedWalls[_pickedWalls.Count - 1];
        }
    }

    // A pillar dragged keeps where it was taken under the mouse, across the storey's floor.
    private void BeginPillarDrag(PlanPillar pillar, Vector2 pixel, Ray ray)
    {
        Vector3 floor;
        PlanPicker.TryGetFloorPoint(in ray, Storey.Level, out floor);
        _grab = new Vector2(pillar.X - floor.X, pillar.Z - floor.Z);
        BeginDrag(ArchitectDragType.Pillar, "Move " + PillarName(pillar), pixel, ray, Storey.Level);
    }

    private void PressOpening(Ray ray)
    {
        int wallId;
        float along;
        PlanPick pick = PlanPicker.Pick(_plan, Storey, in ray);
        _hover = pick;
        if (!TryGetHoveredWall(out wallId, out along))
        {
            Refused?.Invoke("Click a wall to cut the opening through.");
            return;
        }

        if (_tool == ArchitectToolType.Fitting)
        {
            PlaceFitting(wallId, along);
            return;
        }

        History.BeginGroup("Add opening");
        PlanEdits.AddOpening(Storey, wallId, along, _openingDraft, Clearance);
        Write();
        History.EndGroup();
        Changed?.Invoke();
        Reported?.Invoke("Added an opening.");
    }

    // The fitting's template placed under the building and the opening it cuts, which names it, as one step.
    private void PlaceFitting(int wallId, float along)
    {
        FittingChoice? fitting = Fitting;
        if (fitting is null)
        {
            Refused?.Invoke("Pick a fitting in the Tool tab first.");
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
        Changed?.Invoke();
        Reported?.Invoke("Placed " + name + ".");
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
        _narrowOnRelease = false;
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
            if (MathF.Abs(height - storey.Height) < 1e-3f)
            {
                height = 0;
            }

            for (int i = 0; i < _pickedWalls.Count; i++)
            {
                PlanWall? picked = storey.FindWall(_pickedWalls[i]);
                if (picked is not null)
                {
                    picked.Height = height;
                }
            }
        }
        else if (_drag == ArchitectDragType.Push && onFloor)
        {
            Vector3 moved = floor - _dragFrom;
            Vector2 across = new Vector2(moved.X, moved.Z);
            _pushNormals.Clear();
            for (int i = 0; i < _pickedWalls.Count; i++)
            {
                PlanWall? wall = storey.FindWall(_pickedWalls[i]);
                Vector2 normal = Vector2.Zero;
                if (wall is not null)
                {
                    normal = PlanEdits.GetNormal(storey, wall);
                }

                _pushNormals.Add(normal);
            }

            _pushDistances.Clear();
            for (int i = 0; i < _pickedWalls.Count; i++)
            {
                float distance = _snap.Apply(Vector2.Dot(across, _pushNormals[i]));
                _pushDistances.Add(distance);
            }

            PlanEdits.PushWalls(storey, _pickedWalls, _pushDistances, Clearance);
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

            if (opening is null || wall is null || !PlanGeometry.TryGetPath(storey, wall, _path))
            {
                return;
            }

            float distance;
            Vector2 point = new Vector2(floor.X, floor.Z);
            float along = PlanGeometry.Project(_path, point, out distance);
            opening.Along = _snap.Apply(along);
            PlanEdits.KeepOpenings(storey, Clearance);
        }
        else if (_drag == ArchitectDragType.Arc && onFloor)
        {
            PlanWall? wall = storey.FindWall(SelectedId);
            Vector2 first;
            Vector2 last;
            if (wall is null || !PlanGeometry.TryGetLine(storey, wall, out first, out last) || Vector2.DistanceSquared(first, last) < 1e-8f)
            {
                return;
            }

            // The arc's middle follows the mouse across the chord, from where it was before the drag.
            Vector2 chord = Vector2.Normalize(last - first);
            Vector2 left = PlanGeometry.Left(chord);
            Vector3 moved = floor - _dragFrom;
            Vector2 across = new Vector2(moved.X, moved.Z);
            float bulge = _snap.Apply(wall.Bulge + Vector2.Dot(across, left));
            PlanEdits.SetBulge(storey, wall.Id, bulge, Clearance);
        }
        else if (_drag == ArchitectDragType.Rectangle && onFloor)
        {
            _roomEnd = Snap(new Vector2(floor.X, floor.Z));
            Changed?.Invoke();
            return;
        }
        else if (_drag == ArchitectDragType.Pillar && onFloor)
        {
            PlanPillar? pillar = storey.FindPillar(SelectedId);
            if (pillar is null)
            {
                return;
            }

            Vector2 point = new Vector2(floor.X, floor.Z) + _grab;
            Vector2 at = Snap(point);
            pillar.X = at.X;
            pillar.Z = at.Y;
        }
        else if (_drag == ArchitectDragType.Hole && onFloor)
        {
            _roomEnd = Snap(new Vector2(floor.X, floor.Z));
            Changed?.Invoke();
            return;
        }
        else if (IsStairsDrag && !DragStairs(storey, onFloor, floor))
        {
            return;
        }
        else if (_drag == ArchitectDragType.Pitch)
        {
            if (!DragPitch(pixel))
            {
                return;
            }
        }
        else if (IsElevatorDrag && !DragElevator(_plan, onFloor, floor))
        {
            return;
        }

        _dragMoved = true;
        Write();
        Changed?.Invoke();
    }

    // The plan written into the building's row, which the game shows at once.
    private void Write()
    {
        if (_drag == ArchitectDragType.None)
        {
            MergeOverlaps();
        }

        _plan.Stack();
        string text = WritePlan(_plan);
        JsonNode? node = JsonNode.Parse(text);
        _scene.SetComponent(_building, BuildingKind, node);
        _readRow = _building.Entry[BuildingKind];
    }

    // Leaves one wall wherever two lie over the same stretch, the fittings of openings that go destroyed; the selection is let go
    // when its wall went.
    private bool MergeOverlaps()
    {
        List<PlanOpening> freed = new List<PlanOpening>();
        if (!PlanEdits.MergeOverlaps(Storey, freed))
        {
            return false;
        }

        for (int i = 0; i < freed.Count; i++)
        {
            DestroyFitting(freed[i]);
        }

        KeepPickedWalls();
        return true;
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
        KeepStorey();
        KeepPickedWalls();
        if (!IsSelectionThere())
        {
            SelectedType = PlanPartType.None;
            SelectedId = -1;
            _pickedWalls.Clear();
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
            case PlanPartType.Pillar:
                return SelectedPillar is not null;
            case PlanPartType.Room:
                return SelectedRoom is not null;
            case PlanPartType.Stairs:
                return SelectedStairs is not null;
            case PlanPartType.Elevator:
                return SelectedElevator is not null;
            case PlanPartType.Hole:
                return SelectedHole is not null;
            case PlanPartType.Roof:
                return SelectedRoof is not null;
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
        float top = storey.Level + BuildingPlan.GetHeight(storey, wall);
        if (!PlanGeometry.TryGetPath(storey, wall, _path))
        {
            return ToWorld(new Vector3(0, top, 0));
        }

        float length = PlanGeometry.GetLength(_path);
        Vector2 way;
        Vector2 middle = PlanGeometry.GetAlong(_path, length / 2, out way);
        return ToWorld(new Vector3(middle.X, top, middle.Y));
    }

    private bool TryGetOpeningTop(PlanOpening opening, out Vector3 point)
    {
        point = Vector3.Zero;
        PlanStorey storey = Storey;
        PlanWall? wall = storey.FindWall(opening.Wall);
        if (wall is null || !PlanGeometry.TryGetPath(storey, wall, _path) || PlanGeometry.GetLength(_path) < 1e-4f)
        {
            return false;
        }

        float wallHeight = BuildingPlan.GetHeight(storey, wall);
        OpeningShape shape = WallMaker.Resolve(opening, opening.Width, opening.Height, opening.Corners, wallHeight);
        Vector2 way;
        Vector2 middle = PlanGeometry.GetAlong(_path, shape.Along, out way);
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
