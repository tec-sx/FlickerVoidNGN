using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Gizmos;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Undo;
using Straylight.Editor.Core.Viewports;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Solids;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Meshes;

/// <summary>
/// The viewport's mode while a solid of the scene is entered in place (a double-click on it): the rest of the scene is drawn black and
/// white and can't be picked, clicks select the solid's points, edges or faces (1, 2, 3), the gizmo moves, turns and scales what is
/// selected, and Extrude, Inset and Bevel follow the mouse until a click keeps them. Every change is written to the entity's
/// <c>solid</c> row and shown at once; undo and save stay the scene's. The old editor's creator mesh mode, on the Framework's solids.
/// </summary>
public sealed class MeshMode : IViewportMode, IDisposable
{
    private const string SolidKind = "solid";

    private readonly EditorScene _scene;
    private readonly EditorCamera _camera;
    private readonly Entity _entity;
    private SolidMesh _solid;
    private JsonNode? _readRow;
    private SolidMesh? _dragSolid;
    private MeshElement _dragElement;
    private int[] _dragFaces = Array.Empty<int>();
    private SolidEdge[] _dragEdges = Array.Empty<SolidEdge>();
    private int[] _dragPoints = Array.Empty<int>();
    private MeshSelection? _dragHidden;
    private SolidEdge _dragRing;
    private Vector3 _arrowBase;
    private Vector3 _arrowNormal;
    private bool _boxing;
    private bool _boxAdditive;
    private Vector2 _boxFrom;
    private Vector2 _boxTo;
    private int _boxWidth = 1;
    private int _boxHeight = 1;
    private bool _seeThrough;
    private SolidMesh? _previewSolid;
    private SolidEdge _previewEdge;
    private int _previewCuts;
    private List<SolidEdge> _previewEdges = new List<SolidEdge>();
    private SolidMesh? _previewOf;

    /// <summary>The arrow's length on screen, in pixels, as an extrude shows the way its faces go.</summary>
    public const float ArrowPixels = 70;

    /// <summary>How near the mouse must be to the arrow, in pixels, to take it.</summary>
    public const float ArrowReach = 9;

    /// <summary>How far the mouse must go, in pixels, before a press on nothing draws a box.</summary>
    public const float BoxSlop = 3;
    private MeshDragOptions _dragOptions;
    private float _dragAmount;
    private bool _dragShown;
    private Transform _gizmoStart;
    private Transform _gizmoPart;
    private SolidMesh? _gizmoSolid;
    private Transform _transformPart;
    private SolidMesh? _transformSolid;

    private MeshMode(EditorScene scene, EditorCamera camera, Entity entity, SolidMesh solid)
    {
        _scene = scene;
        _camera = camera;
        _entity = entity;
        _solid = solid;
        _readRow = entity.Entry[SolidKind];
        MeshSelection = new MeshSelection(solid);
        scene.Edited += RefreshMesh;
        scene.View.GreyAllBut(entity.Id);
    }

    /// <summary>Enters the entity's solid in place; null, with the reason, when it has none or its shape can't be edited here.</summary>
    public static MeshMode? Enter(EditorScene scene, EditorCamera camera, Entity entity, out string problem)
    {
        JsonNode? row = entity.Entry[SolidKind];
        SolidMesh? solid = SolidRow.Read(row, out problem);
        if (solid is null)
        {
            return null;
        }

        return new MeshMode(scene, camera, entity, solid);
    }

    /// <summary>The entity whose solid is entered.</summary>
    public Entity Entity
    {
        get { return _entity; }
    }

    public UndoHistory History
    {
        get { return _scene.History; }
    }

    /// <summary>What is selected of the solid.</summary>
    public MeshSelection MeshSelection { get; private set; }

    /// <summary>The solid as it is now.</summary>
    public SolidMesh Solid
    {
        get { return _solid; }
    }

    /// <summary>Whether edits are made on both sides of the solid's centre line across X.</summary>
    public bool Mirror { get; set; }

    /// <summary>The gizmo that moves, turns and scales the selection; null leaves it out.</summary>
    public TransformGizmo? Gizmo { get; set; }

    /// <summary>The element under the mouse, drawn lit.</summary>
    public MeshHit? Hover { get; private set; }

    /// <summary>The tool following the mouse, or null.</summary>
    public MeshDragTool? MeshDrag { get; private set; }

    /// <summary>
    /// The tool chosen on the rail and waiting for a click on what it works on (a face, or an edge for a bevel), or null; what is under
    /// the mouse shows what the click would do.
    /// </summary>
    public MeshDragTool? Armed { get; set; }

    /// <summary>How many loops an armed loop cut shows over the ring under the mouse.</summary>
    public int PreviewCuts { get; set; } = 1;

    /// <summary>Whether a press on nothing is drawing a box, which selects what it holds as the button is let go.</summary>
    public bool IsBoxing
    {
        get { return _boxing; }
    }

    /// <summary>Where the box was begun, in pixels from the viewport's top left.</summary>
    public Vector2 BoxFrom
    {
        get { return _boxFrom; }
    }

    /// <summary>Where the box's other corner is, in pixels.</summary>
    public Vector2 BoxTo
    {
        get { return _boxTo; }
    }

    /// <summary>
    /// X-ray: the solid is drawn as its edges alone, its look hidden, and the points and edges behind it are picked and boxed too.
    /// </summary>
    public bool SeeThrough
    {
        get { return _seeThrough; }
        set
        {
            if (_seeThrough == value)
            {
                return;
            }

            _seeThrough = value;
            string? id = null;
            if (value)
            {
                id = _entity.Id;
            }

            _scene.View.SetSeeThrough(id);
            Changed?.Invoke();
        }
    }

    /// <summary>How many faces (or edges, for a bevel) the pending tool works on; 0 with none pending.</summary>
    public int DragCount
    {
        get
        {
            if (MeshDrag is null)
            {
                return 0;
            }

            if (MeshDrag == MeshDragTool.Bevel)
            {
                return _dragEdges.Length;
            }

            if (MeshDrag == MeshDragTool.Weld)
            {
                return _dragPoints.Length;
            }

            if (MeshDrag == MeshDragTool.LoopCut)
            {
                return _dragOptions.Cuts;
            }

            return _dragFaces.Length;
        }
    }

    /// <summary>Raised when the selection, the element kind, the mirror or the tool in hand changed.</summary>
    public event Action? Changed;

    public bool Save()
    {
        return _scene.Save();
    }

    /// <summary>Selects every shown point, edge or face of the kind clicks pick (A).</summary>
    public void SelectAll()
    {
        MeshSelection.SelectAll();
        Changed?.Invoke();
    }

    /// <summary>Lets go of the whole selection (Alt+A).</summary>
    public void SelectNone()
    {
        MeshSelection.Clear();
        Changed?.Invoke();
    }

    /// <summary>Selects what was not selected and lets go of what was, of the kind clicks pick (Ctrl+I).</summary>
    public void InvertSelection()
    {
        MeshSelection.InvertSelection();
        Changed?.Invoke();
    }

    /// <summary>Hides the selection, or with <paramref name="unselected"/> the rest (H, Shift+H); false when nothing was hidden.</summary>
    public bool Hide(bool unselected)
    {
        bool hid = MeshSelection.Hide(unselected);
        if (hid)
        {
            Hover = null;
            Changed?.Invoke();
        }

        return hid;
    }

    /// <summary>Shows what is hidden and selects it (Alt+H); false when nothing was hidden.</summary>
    public bool Reveal()
    {
        bool revealed = MeshSelection.Reveal();
        if (revealed)
        {
            Changed?.Invoke();
        }

        return revealed;
    }

    public void SetElement(MeshElement element)
    {
        MeshSelection.SetElement(element);
        Changed?.Invoke();
    }

    public void PointerPressed(Vector2 pixel, int width, int height)
    {
        if (!BeginGizmoDrag(pixel, width, height))
        {
            PressMesh(pixel, width, height, false, false);
        }
    }

    /// <summary>
    /// Selects what is under the mouse: Shift adds to the selection or takes away, <paramref name="path"/> (Ctrl) selects the shortest
    /// path to it from the active element; a press on nothing starts a box.
    /// </summary>
    public void PressMesh(Vector2 pixel, int width, int height, bool additive, bool path)
    {
        MeshPicker picker = CreatePicker(width, height);
        MeshHit? hit = picker.Pick(MeshSelection.Element, pixel);
        if (hit is null)
        {
            _boxing = true;
            _boxAdditive = additive;
            _boxFrom = pixel;
            _boxTo = pixel;
            _boxWidth = width;
            _boxHeight = height;
            Changed?.Invoke();
            return;
        }

        if (path)
        {
            MeshSelection.SelectPath(hit.Value);
        }
        else
        {
            MeshSelection.Select(hit, additive);
        }

        Changed?.Invoke();
    }

    /// <summary>
    /// Selects the loop, or with <paramref name="ring"/> the ring, through the edge under the mouse (Alt+click, Ctrl+Alt+click, or a
    /// double click), as Blender picks it: the nearest edge in point and edge modes, the edge of the face nearest the mouse in face
    /// mode. Shift adds it. False when nothing is there.
    /// </summary>
    public bool SelectLoopAt(Vector2 pixel, int width, int height, bool additive, bool ring)
    {
        MeshPicker picker = CreatePicker(width, height);
        MeshElement element = MeshElement.Edge;
        if (MeshSelection.Element == MeshElement.Face)
        {
            element = MeshElement.Face;
        }

        MeshHit? hit = picker.Pick(element, pixel);
        if (hit is null)
        {
            return false;
        }

        if (ring)
        {
            MeshSelection.SelectRing(hit.Value, additive);
        }
        else
        {
            MeshSelection.SelectLoop(hit.Value, additive);
        }

        Changed?.Invoke();
        return true;
    }

    /// <summary>Selects what is joined to the element under the mouse (L), or with <paramref name="deselect"/> takes it out (Shift+L); false when nothing is under it.</summary>
    public bool SelectLinkedUnderMouse(bool deselect)
    {
        if (Hover is not { } hovered)
        {
            return false;
        }

        MeshSelection.SelectLinked(hovered, deselect);
        Changed?.Invoke();
        return true;
    }

    /// <summary>Selects what is joined to the selection (Ctrl+L).</summary>
    public void SelectLinkedToSelection()
    {
        MeshSelection.SelectLinkedToSelection();
        Changed?.Invoke();
    }

    public bool MoveMesh(Vector3 offset)
    {
        if (MeshSelection.Points.Count == 0)
        {
            return false;
        }

        SolidMesh edited = MeshEdit.Move(_solid, MeshSelection.Points, offset);
        return ApplyEdit(_solid, edited);
    }

    public bool RotateMesh(Vector3 degrees)
    {
        if (MeshSelection.Points.Count == 0)
        {
            return false;
        }

        SolidMesh edited = MeshEdit.Rotate(_solid, MeshSelection.Points, degrees);
        return ApplyEdit(_solid, edited);
    }

    public bool ScaleMesh(Vector3 factor)
    {
        if (MeshSelection.Points.Count == 0)
        {
            return false;
        }

        SolidMesh edited = MeshEdit.Scale(_solid, MeshSelection.Points, factor);
        return ApplyEdit(_solid, edited);
    }

    public bool ExtrudeMesh(float distance)
    {
        IReadOnlySet<int> faces = GetFaces(_solid, MeshSelection);
        MeshResult? result = MeshExtrude.Faces(_solid, faces, distance);
        return ApplyResult(result);
    }

    public bool InsetMesh(float thickness)
    {
        IReadOnlySet<int> faces = GetFaces(_solid, MeshSelection);
        MeshResult? result = MeshInset.Faces(_solid, faces, thickness);
        return ApplyResult(result);
    }

    public bool BevelMesh(float width, int rows, bool round)
    {
        IReadOnlySet<SolidEdge> edges = GetEdges(_solid, MeshSelection);
        MeshResult? result = MeshBevel.Edges(_solid, edges, width, rows, round);
        return ApplyResult(result);
    }

    /// <summary>Cuts loops across the ring of faces under the mouse, as one undo step; false when no face is there.</summary>
    public bool LoopCutMesh(Vector2 pixel, int width, int height, int cuts, float slide)
    {
        MeshPicker picker = CreatePicker(width, height);
        MeshHit? hit = picker.Pick(MeshElement.Face, pixel);
        if (hit is null)
        {
            return false;
        }

        MeshResult? result = CutLoops(_solid, hit.Value.Edge, cuts, slide);
        return ApplyResult(result);
    }

    /// <summary>The face under the pixel, with the edge of it nearest the mouse, or null.</summary>
    public MeshHit? PickFace(Vector2 pixel, int width, int height)
    {
        MeshPicker picker = CreatePicker(width, height);
        return picker.Pick(MeshElement.Face, pixel);
    }

    /// <summary>The element of the kind under the pixel, or null.</summary>
    public MeshHit? Pick(MeshElement element, Vector2 pixel, int width, int height)
    {
        MeshPicker picker = CreatePicker(width, height);
        return picker.Pick(element, pixel);
    }

    /// <summary>
    /// Starts a loop cut across the ring through the edge, waiting for Apply as the dragged tools do: its slide is the tool's amount,
    /// its cuts and weld distance its options. False when the ring can't be cut.
    /// </summary>
    public bool BeginLoopCut(SolidEdge edge, MeshDragOptions options, float slide)
    {
        EndMeshDrag(true);
        MeshResult? tried = CutLoops(_solid, edge, options.Cuts, slide);
        if (tried is null)
        {
            return false;
        }

        _dragSolid = _solid;
        _dragElement = MeshSelection.Element;
        _dragFaces = ToArray(MeshSelection.Faces);
        _dragEdges = ToArray(MeshSelection.Edges);
        _dragPoints = ToArray(MeshSelection.Points);
        _dragHidden = MeshSelection;
        _dragRing = edge;
        _dragOptions = options;
        _dragAmount = slide;
        _dragShown = false;
        MeshDrag = MeshDragTool.LoopCut;
        History.BeginGroup("Loop cut");
        DragMesh(slide);
        Changed?.Invoke();
        return true;
    }

    /// <summary>Starts a tool that follows the mouse; false when the selection has nothing it works on.</summary>
    public bool BeginMeshDrag(MeshDragTool tool, MeshDragOptions options)
    {
        EndMeshDrag(true);
        if (!HasWhatItWorksOn(tool))
        {
            return false;
        }

        _dragSolid = _solid;
        _dragElement = MeshSelection.Element;
        _dragFaces = ToArray(MeshSelection.Faces);
        _dragEdges = ToArray(MeshSelection.Edges);
        _dragPoints = ToArray(MeshSelection.Points);
        _dragHidden = MeshSelection;
        _dragOptions = options;
        _dragAmount = 0;
        _dragShown = false;
        MeshDrag = tool;
        History.BeginGroup(tool.ToString());
        Changed?.Invoke();
        return true;
    }

    /// <summary>How many points the solid had when the pending tool was taken, or has now when none is.</summary>
    public int DragStartPoints
    {
        get
        {
            if (_dragSolid is null)
            {
                return _solid.Points.Count;
            }

            return _dragSolid.Points.Count;
        }
    }

    /// <summary>Whether the selection has what the tool works on: faces, edges for a bevel, a point for Merge by Distance.</summary>
    public bool HasWhatItWorksOn(MeshDragTool tool)
    {
        if (tool == MeshDragTool.Bevel)
        {
            return MeshSelection.Edges.Count > 0;
        }

        if (tool == MeshDragTool.Weld)
        {
            return MeshSelection.Points.Count > 0;
        }

        if (tool == MeshDragTool.LoopCut)
        {
            return true;
        }

        return MeshSelection.Faces.Count > 0;
    }

    /// <summary>Shows the tool in hand at the amount, from the solid as it was when the tool was taken.</summary>
    public bool DragMesh(float amount)
    {
        if (MeshDrag is null || _dragSolid is null)
        {
            return false;
        }

        MeshDragTool tool = MeshDrag.Value;
        SolidMesh start = _dragSolid;
        _dragAmount = amount;
        MeshSelection selection = StartOfDrag(start);
        MeshResult? result = null;
        if (amount > 0 || (tool == MeshDragTool.Extrude && amount < 0) || tool == MeshDragTool.LoopCut)
        {
            result = RunDragTool(tool, start, selection, amount);
        }

        if (result is null)
        {
            if (_dragShown)
            {
                _dragShown = false;
                MeshSelection = selection;
                Write(start);
            }

            return false;
        }

        MeshSelection next = new MeshSelection(result.Solid);
        KeepDragHidden(next);
        SelectResult(next, result);
        _dragShown = true;
        MeshSelection = next;
        Write(result.Solid);
        return true;
    }

    public float DragAmount
    {
        get { return _dragAmount; }
    }

    public bool SetMeshDragOptions(MeshDragOptions options)
    {
        if (MeshDrag is null)
        {
            return false;
        }

        _dragOptions = options;
        return DragMesh(_dragAmount);
    }

    /// <summary>Keeps the tool's last amount as one undo step, or takes it back.</summary>
    public void EndMeshDrag(bool keep)
    {
        if (MeshDrag is null)
        {
            return;
        }

        MeshDrag = null;
        SolidMesh start = _dragSolid!;
        _dragSolid = null;
        if (keep)
        {
            History.EndGroup();
        }
        else
        {
            if (_dragShown)
            {
                Write(start);
            }

            History.CancelGroup();
            MeshSelection = StartOfDrag(start);
        }

        Changed?.Invoke();
    }

    /// <summary>The amount a mouse move from one point to another gives a dragged tool: metres at the pivot, up being more.</summary>
    public float GetMeshDragAmount(Vector2 from, Vector2 to, int height)
    {
        float perPixel = _camera.WorldUnitsPerPixel(_camera.Pivot, height);
        return (from.Y - to.Y) * perPixel;
    }

    public void PointerLeft()
    {
        if (Gizmo is not null)
        {
            Gizmo.Leave();
            if (Gizmo.IsDragging)
            {
                return;
            }
        }

        Hover = null;
    }

    public void PointerMoved(Vector2 pixel, int width, int height)
    {
        if (Gizmo is not null && Gizmo.IsDragging)
        {
            DragGizmo(pixel, width, height);
            return;
        }

        if (_boxing)
        {
            _boxTo = pixel;
            Changed?.Invoke();
            return;
        }

        Transform target;
        if (Gizmo is not null && MeshDrag is null && TryGetGizmoTarget(out target))
        {
            Gizmo.Hover(_camera, target, pixel, width, height);
        }

        MeshPicker picker = CreatePicker(width, height);
        MeshElement element = MeshSelection.Element;
        if (Armed is not null && MeshDrag is null)
        {
            element = GetArmedElement(Armed.Value);
        }

        Hover = picker.Pick(element, pixel);
    }

    /// <summary>What an armed tool is clicked on: an edge for a bevel, a point for a weld, else a face.</summary>
    public static MeshElement GetArmedElement(MeshDragTool tool)
    {
        if (tool == MeshDragTool.Bevel)
        {
            return MeshElement.Edge;
        }

        if (tool == MeshDragTool.Weld)
        {
            return MeshElement.Point;
        }

        return MeshElement.Face;
    }

    public bool CancelPointerDrag()
    {
        if (_boxing)
        {
            _boxing = false;
            Changed?.Invoke();
            return true;
        }

        if (Gizmo is null || !Gizmo.IsDragging)
        {
            return false;
        }

        Gizmo.EndDrag();
        _gizmoSolid = null;
        History.CancelGroup();
        return true;
    }

    public void PointerReleased()
    {
        if (_boxing)
        {
            FinishBox();
            return;
        }

        if (Gizmo is not null && Gizmo.IsDragging)
        {
            Gizmo.EndDrag();
            _gizmoSolid = null;
            History.EndGroup();
        }
    }

    public void Update()
    {
    }

    /// <summary>The selection's middle, placed and turned with the entity, where the gizmo stands; false with nothing selected.</summary>
    public bool TryGetGizmoTarget(out Transform target)
    {
        target = Transform.Identity;
        if (MeshSelection.Points.Count == 0 || !_scene.IsAlive(_entity))
        {
            return false;
        }

        Transform placed = _scene.GetWorldTransform(_entity);
        Vector3 centre = MeshEdit.GetCentre(_solid, MeshSelection.Points);
        Matrix4x4 toWorld = ToMatrix(placed);
        target.Position = Vector3.Transform(centre, toWorld);
        target.Rotation = placed.Rotation;
        target.Scale = Vector3.One;
        return true;
    }

    public bool BeginGizmoDrag(Vector2 pixel, int width, int height)
    {
        Transform target;
        if (Gizmo is null || MeshDrag is not null || Gizmo.Mode == GizmoMode.Select || !TryGetGizmoTarget(out target))
        {
            return false;
        }

        if (!Gizmo.BeginDrag(_camera, target, pixel, width, height))
        {
            return false;
        }

        _gizmoStart = target;
        _gizmoPart = _scene.GetWorldTransform(_entity);
        _gizmoSolid = _solid;
        History.BeginGroup(Gizmo.Mode.ToString() + " " + _entity.Name);
        return true;
    }

    /// <summary>
    /// Blender's Merge At Center, Collapse, At First or At Last on the selection, the joined points selected after in the points
    /// mode; false when the
    /// selection has too little to join, the merge leaves no closed solid, or a tool or a transform is pending.
    /// </summary>
    public bool Merge(MeshMergeKind kind)
    {
        if (MeshDrag is not null || IsTransforming)
        {
            return false;
        }

        MeshResult? result;
        switch (kind)
        {
            case MeshMergeKind.Collapse:
                result = MeshMerge.Collapse(_solid, MeshSelection.Edges);
                break;
            case MeshMergeKind.AtFirst:
                result = MeshMerge.AtPoint(_solid, MeshSelection.Points, MeshSelection.FirstPicked);
                break;
            case MeshMergeKind.AtLast:
                result = MeshMerge.AtPoint(_solid, MeshSelection.Points, MeshSelection.LastPicked);
                break;
            default:
                result = MeshMerge.AtCenter(_solid, MeshSelection.Points);
                break;
        }

        MeshElement element = MeshSelection.Element;
        if (!ApplyResult(result))
        {
            return false;
        }

        // As in Blender, edges and faces come out of a merge with nothing selected; points keep the joined one.
        if (element != MeshElement.Point)
        {
            MeshSelection.SetElement(element);
            MeshSelection.Clear();
            Changed?.Invoke();
        }

        return true;
    }

    /// <summary>
    /// Blender's Delete (X) of the selection as the kind says, as one undo step, leaving nothing selected; false while a tool is pending or
    /// when nothing goes or no face would be left. What is left may have holes, which Done asks to fill.
    /// </summary>
    public bool Delete(MeshDeleteKind kind)
    {
        if (MeshDrag is not null || IsTransforming)
        {
            return false;
        }

        MeshSelection selection = MeshSelection;
        MeshResult? result = MeshDelete.Delete(_solid, kind, selection.Points, selection.Edges, selection.Faces);
        MeshElement element = selection.Element;
        if (!ApplyResult(result))
        {
            return false;
        }

        MeshSelection.SetElement(element);
        MeshSelection.Clear();
        Changed?.Invoke();
        return true;
    }

    /// <summary>
    /// Blender's Make Edge/Face (F) on the selection, as one undo step (<see cref="MeshFill.Make"/>): the new face is selected in the
    /// mode picked, or, after a step round a hole, the edge it goes on from. False, with why, when it makes nothing.
    /// </summary>
    public bool Fill(out string problem)
    {
        problem = string.Empty;
        if (MeshDrag is not null || IsTransforming)
        {
            return false;
        }

        MeshResult? result = MeshFill.Make(_solid, MeshSelection, out problem);
        return ApplyKeepingMode(result);
    }

    /// <summary>
    /// One of Blender's dissolves on the selection (<see cref="MeshDissolve"/>), as one undo step: Faces and Edge Loops leave the joined
    /// faces selected in the mode picked, the others nothing. False while a tool is pending or when nothing dissolves.
    /// </summary>
    public bool Dissolve(MeshDissolveKind kind)
    {
        if (MeshDrag is not null || IsTransforming)
        {
            return false;
        }

        MeshSelection selection = MeshSelection;
        MeshResult? result;
        switch (kind)
        {
            case MeshDissolveKind.Points:
                result = MeshDissolve.Points(_solid, selection.Points);
                break;
            case MeshDissolveKind.Edges:
                result = MeshDissolve.Edges(_solid, selection.Edges);
                break;
            case MeshDissolveKind.Faces:
                result = MeshDissolve.Faces(_solid, selection.Faces);
                break;
            case MeshDissolveKind.Limited:
                result = MeshDissolve.Limited(_solid, selection.Points, selection.Edges, MeshDissolve.LimitedAngle);
                break;
            default:
                result = MeshDissolve.EdgeLoops(_solid, selection.Edges);
                break;
        }

        return ApplyKeepingMode(result);
    }

    /// <summary>Fills every hole with one face (Blender's Fill Holes), as one undo step; false when there is none it can fill.</summary>
    public bool FillHoles()
    {
        if (MeshDrag is not null || IsTransforming)
        {
            return false;
        }

        MeshResult? result = MeshFill.FillHoles(_solid);
        return ApplyKeepingMode(result);
    }

    /// <summary>How many holes the solid has that <see cref="FillHoles"/> can fill.</summary>
    public int GetHoleCount()
    {
        List<int[]> holes = MeshFill.FindHoles(_solid);
        return holes.Count;
    }

    // A fill or dissolve keeps the mode picked: its faces are selected as points, edges or faces, or the edge or point it goes on from.
    private bool ApplyKeepingMode(MeshResult? result)
    {
        MeshElement element = MeshSelection.Element;
        if (!ApplyResult(result))
        {
            return false;
        }

        MeshResult made = result!;
        MeshSelection selection = MeshSelection;
        selection.SetElement(element);
        selection.Clear();
        MeshTopology topology = new MeshTopology(made.Solid);
        if (made.Edges.Count > 0)
        {
            if (element == MeshElement.Edge)
            {
                selection.SelectEdges(made.Edges);
            }
            else
            {
                HashSet<int> ends = new HashSet<int>();
                for (int index = 0; index < made.Edges.Count; index++)
                {
                    ends.Add(made.Edges[index].A);
                    ends.Add(made.Edges[index].B);
                }

                selection.SelectPoints(ends);
            }
        }
        else if (made.Points.Count > 0)
        {
            if (element == MeshElement.Point)
            {
                selection.SelectPoints(made.Points);
            }
        }
        else if (element == MeshElement.Point)
        {
            HashSet<int> corners = new HashSet<int>();
            for (int index = 0; index < made.Faces.Count; index++)
            {
                IReadOnlyList<int> face = made.Solid.Faces[made.Faces[index]];
                corners.UnionWith(face);
            }

            selection.SelectPoints(corners);
        }
        else if (element == MeshElement.Edge)
        {
            HashSet<SolidEdge> sides = new HashSet<SolidEdge>();
            for (int index = 0; index < made.Faces.Count; index++)
            {
                List<SolidEdge> faceEdges = topology.GetFaceEdges(made.Faces[index]);
                sides.UnionWith(faceEdges);
            }

            selection.SelectEdges(sides);
        }
        else
        {
            selection.SelectFaces(made.Faces);
        }

        Changed?.Invoke();
        return true;
    }

    /// <summary>Whether G, R or S is moving the selected points, when the gizmo hides.</summary>
    public bool IsTransforming
    {
        get { return _transformSolid is not null; }
    }

    /// <summary>
    /// Starts G, R or S on the selected points as one undo step: the pivot is their middle in the world and the local orientation the
    /// entity's turn. False with nothing selected, or while the gizmo or a tool drags.
    /// </summary>
    public bool BeginTransform(string verb, out Vector3 pivot, out Quaternion local)
    {
        pivot = Vector3.Zero;
        local = Quaternion.Identity;
        Transform target;
        bool dragging = Gizmo is not null && Gizmo.IsDragging;
        if (IsTransforming || dragging || MeshDrag is not null || !TryGetGizmoTarget(out target))
        {
            return false;
        }

        pivot = target.Position;
        local = target.Rotation;
        _transformPart = _scene.GetWorldTransform(_entity);
        _transformSolid = _solid;
        History.BeginGroup(verb + " " + _entity.Name);
        return true;
    }

    /// <summary>Moves the selected points from where G, R or S found them by a change in the world, the mirror following.</summary>
    public void TransformSelection(in Matrix4x4 change)
    {
        SolidMesh? start = _transformSolid;
        if (start is null)
        {
            return;
        }

        Matrix4x4 toWorld = ToMatrix(_transformPart);
        Matrix4x4 toLocal;
        if (!Matrix4x4.Invert(toWorld, out toLocal))
        {
            return;
        }

        Matrix4x4 local = toWorld * change * toLocal;
        SolidMesh edited = MeshEdit.Transform(start, MeshSelection.Points, local);
        ApplyEdit(start, edited);
    }

    /// <summary>Keeps what G, R or S did as one undo step, or puts the points back where they were.</summary>
    public void EndTransform(bool keep)
    {
        SolidMesh? start = _transformSolid;
        if (start is null)
        {
            return;
        }

        _transformSolid = null;
        if (keep)
        {
            History.EndGroup();
        }
        else
        {
            Write(start);
            History.CancelGroup();
            MeshSelection.TryFollow(start);
        }

        Changed?.Invoke();
    }

    /// <summary>Draws the solid's points, edges and faces, the selection and what is under the mouse, then the gizmo.</summary>
    public void Draw(OverlayBuilder overlay, int viewportHeight)
    {
        Matrix4x4 toWorld = GetToWorld();
        MeshOverlay.Draw(overlay, _camera, _solid, toWorld, MeshSelection, Hover, _seeThrough);
        DrawLoopPreview(overlay, toWorld);
        Vector3 from;
        Vector3 to;
        if (TryGetArrow(viewportHeight, out from, out to))
        {
            MeshOverlay.DrawArrow(overlay, from, to);
            return;
        }

        Transform target;
        if (Gizmo is not null && MeshDrag is null && !IsTransforming && TryGetGizmoTarget(out target))
        {
            Gizmo.Draw(overlay, _camera, target, viewportHeight);
        }
    }

    /// <summary>
    /// The arrow an extrude shows, in the world: from the middle of the faces it pushes along the way they go, while it waits for
    /// Apply, or over the face under the mouse while Extrude is armed. False when there is none.
    /// </summary>
    public bool TryGetArrow(int viewportHeight, out Vector3 from, out Vector3 to)
    {
        from = Vector3.Zero;
        to = Vector3.Zero;
        Matrix4x4 toWorld = GetToWorld();
        Vector3 centre;
        Vector3 normal;
        if (MeshDrag == MeshDragTool.Extrude)
        {
            if (!TryGetFacesMiddle(_solid, MeshSelection.Faces, out centre, out normal))
            {
                return false;
            }
        }
        else if (MeshDrag is null && Armed == MeshDragTool.Extrude && Hover is { Element: MeshElement.Face } hovered)
        {
            HashSet<int> one = new HashSet<int>();
            one.Add(hovered.Index);
            if (!TryGetFacesMiddle(_solid, one, out centre, out normal))
            {
                return false;
            }
        }
        else
        {
            return false;
        }

        from = Vector3.Transform(centre, toWorld);
        Vector3 worldNormal = Vector3.Normalize(Vector3.TransformNormal(normal, toWorld));
        float length = _camera.WorldUnitsPerPixel(from, Math.Max(viewportHeight, 1)) * ArrowPixels;
        to = from + (worldNormal * length);
        _arrowBase = from;
        _arrowNormal = worldNormal;
        return true;
    }

    /// <summary>Whether the pixel is on the arrow of an extrude waiting for Apply.</summary>
    public bool HitsArrow(Vector2 pixel, int width, int height)
    {
        Vector3 from;
        Vector3 to;
        if (MeshDrag != MeshDragTool.Extrude || !TryGetArrow(height, out from, out to))
        {
            return false;
        }

        Vector2 start = _camera.Project(from, width, height);
        Vector2 end = _camera.Project(to, width, height);
        Vector2 along = end - start;
        float length = along.LengthSquared();
        float t = 0;
        if (length > 0)
        {
            t = Math.Clamp(Vector2.Dot(pixel - start, along) / length, 0, 1);
        }

        Vector2 closest = start + (along * t);
        return Vector2.Distance(closest, pixel) <= ArrowReach;
    }

    /// <summary>The metres a mouse move from one pixel to another drags the arrow along the way the faces go.</summary>
    public float GetArrowAmount(Vector2 from, Vector2 to, int width, int height)
    {
        Vector3 tip = _arrowBase + _arrowNormal;
        Vector2 start = _camera.Project(_arrowBase, width, height);
        Vector2 end = _camera.Project(tip, width, height);
        Vector2 perMetre = end - start;
        float squared = perMetre.LengthSquared();
        if (squared < 1e-6f)
        {
            return 0;
        }

        Vector2 moved = to - from;
        return Vector2.Dot(moved, perMetre) / squared;
    }

    public void Dispose()
    {
        EndTransform(false);
        EndMeshDrag(false);
        _scene.Edited -= RefreshMesh;
        _scene.View.GreyAllBut(null);
        _scene.View.SetSeeThrough(null);
    }

    private void DragGizmo(Vector2 pixel, int width, int height)
    {
        if (Gizmo is null || _gizmoSolid is null)
        {
            return;
        }

        SolidMesh start = _gizmoSolid;
        Transform dragged = Gizmo.Drag(_camera, pixel, width, height);
        Quaternion partTurn = _gizmoPart.Rotation;
        Quaternion inverse = Quaternion.Inverse(partTurn);
        SolidMesh edited;
        if (Gizmo.Mode == GizmoMode.Move)
        {
            Vector3 moved = dragged.Position - _gizmoStart.Position;
            Vector3 local = Vector3.Transform(moved, inverse);
            Vector3 scale = SafeScale(_gizmoPart.Scale);
            edited = MeshEdit.Move(start, MeshSelection.Points, local / scale);
        }
        else if (Gizmo.Mode == GizmoMode.Rotate)
        {
            Quaternion undone = Quaternion.Inverse(_gizmoStart.Rotation);
            Quaternion world = dragged.Rotation * undone;
            Quaternion turn = inverse * world * partTurn;
            Quaternion normal = Quaternion.Normalize(turn);
            edited = MeshEdit.Rotate(start, MeshSelection.Points, normal);
        }
        else
        {
            edited = MeshEdit.Scale(start, MeshSelection.Points, dragged.Scale);
        }

        ApplyEdit(start, edited);
    }

    // A move, turn or scale of the selected points: the selection follows, as the solid keeps its faces.
    private bool ApplyEdit(SolidMesh start, SolidMesh edited)
    {
        SolidMesh shown = edited;
        if (Mirror)
        {
            shown = MeshMirror.Follow(start, edited, MeshSelection.Points);
        }

        MeshSelection.TryFollow(shown);
        Write(shown);
        return true;
    }

    private bool ApplyResult(MeshResult? result)
    {
        if (result is null)
        {
            return false;
        }

        MeshSelection next = new MeshSelection(result.Solid);
        next.KeepHidden(MeshSelection);
        SelectResult(next, result);
        MeshSelection = next;
        Write(result.Solid);
        Changed?.Invoke();
        return true;
    }

    private static void SelectResult(MeshSelection selection, MeshResult result)
    {
        if (result.Points.Count > 0)
        {
            selection.SelectPoints(result.Points);
        }
        else if (result.Edges.Count > 0)
        {
            selection.SelectEdges(result.Edges);
        }
        else
        {
            selection.SelectFaces(result.Faces);
        }
    }

    // The solid written into the entity's row, which the game shows at once; what was hovered named the old solid's points, so it goes.
    private void Write(SolidMesh solid)
    {
        _solid = solid;
        Hover = null;
        JsonNode? row = _entity.Entry[SolidKind];
        JsonObject written = SolidRow.Write(row, solid);
        _scene.SetComponent(_entity, SolidKind, written);
        _readRow = _entity.Entry[SolidKind];
    }

    private MeshSelection StartOfDrag(SolidMesh start)
    {
        MeshSelection selection = new MeshSelection(start);
        selection.SetElement(_dragElement);
        if (_dragElement == MeshElement.Edge)
        {
            selection.SelectEdges(_dragEdges);
        }
        else if (_dragElement == MeshElement.Point)
        {
            selection.SelectPoints(_dragPoints);
        }
        else
        {
            selection.SelectFaces(_dragFaces);
        }

        KeepDragHidden(selection);
        return selection;
    }

    // What was hidden when the tool was taken stays hidden in each copy it shows.
    private void KeepDragHidden(MeshSelection selection)
    {
        if (_dragHidden is not null)
        {
            selection.KeepHidden(_dragHidden);
        }
    }

    private MeshResult? RunDragTool(MeshDragTool tool, SolidMesh solid, MeshSelection selection, float amount)
    {
        if (tool == MeshDragTool.Extrude)
        {
            IReadOnlySet<int> faces = GetFaces(solid, selection);
            return MeshExtrude.Faces(solid, faces, amount);
        }

        if (tool == MeshDragTool.Inset)
        {
            IReadOnlySet<int> faces = GetFaces(solid, selection);
            return MeshInset.Faces(solid, faces, amount);
        }

        if (tool == MeshDragTool.LoopCut)
        {
            MeshResult? cut = CutLoops(solid, _dragRing, _dragOptions.Cuts, amount);
            if (cut is null || _dragOptions.Weld <= 0)
            {
                return cut;
            }

            return MeshWeld.NewPointsToNearest(cut, solid.Points.Count, _dragOptions.Weld);
        }

        if (tool == MeshDragTool.Weld)
        {
            return MeshMerge.ByDistance(solid, selection.Points, selection.HiddenPoints, amount, _dragOptions.MergeUnselected, _dragOptions.MergeCentroid);
        }

        IReadOnlySet<SolidEdge> edges = GetEdges(solid, selection);
        return MeshBevel.Edges(solid, edges, amount, _dragOptions.Rows, _dragOptions.Round);
    }

    private MeshPicker CreatePicker(int width, int height)
    {
        Matrix4x4 toWorld = GetToWorld();
        return new MeshPicker(_solid, toWorld, _camera, width, height, _seeThrough, MeshSelection);
    }

    // The box let go: what it holds is selected, unless it never grew past a click.
    private void FinishBox()
    {
        _boxing = false;
        Vector2 size = Vector2.Abs(_boxTo - _boxFrom);
        if (size.X > BoxSlop || size.Y > BoxSlop)
        {
            MeshPicker picker = CreatePicker(_boxWidth, _boxHeight);
            List<int> numbers = new List<int>();
            List<SolidEdge> edges = new List<SolidEdge>();
            picker.GetBoxed(MeshSelection.Element, _boxFrom, _boxTo, numbers, edges);
            MeshSelection.SelectBoxed(numbers, edges, _boxAdditive);
        }
        else if (!_boxAdditive)
        {
            MeshSelection.Clear();
        }

        Changed?.Invoke();
    }

    // The middle of the faces and the way they face together, in the solid's own space.
    private static bool TryGetFacesMiddle(SolidMesh solid, IReadOnlySet<int> faces, out Vector3 centre, out Vector3 normal)
    {
        centre = Vector3.Zero;
        normal = Vector3.Zero;
        int corners = 0;
        foreach (int face in faces)
        {
            IReadOnlyList<int> points = solid.Faces[face];
            for (int corner = 0; corner < points.Count; corner++)
            {
                Vector3 current = solid.Points[points[corner]];
                Vector3 next = solid.Points[points[(corner + 1) % points.Count]];
                centre += current;
                normal += Vector3.Cross(current, next);
                corners++;
            }
        }

        if (corners == 0 || normal.LengthSquared() < 1e-12f)
        {
            return false;
        }

        centre /= corners;
        normal = Vector3.Normalize(normal);
        return true;
    }

    // An armed loop cut shows the loops it would cut across the ring under the mouse.
    private void DrawLoopPreview(OverlayBuilder overlay, in Matrix4x4 toWorld)
    {
        if (MeshDrag is not null || Armed != MeshDragTool.LoopCut || Hover is not { Element: MeshElement.Face } hovered)
        {
            return;
        }

        if (!ReferenceEquals(_previewOf, _solid) || _previewEdge != hovered.Edge || _previewCuts != PreviewCuts)
        {
            _previewOf = _solid;
            _previewEdge = hovered.Edge;
            _previewCuts = PreviewCuts;
            MeshResult? cut = MeshLoopCut.Cut(_solid, hovered.Edge, PreviewCuts, 0);
            _previewEdges = new List<SolidEdge>();
            _previewSolid = null;
            if (cut is not null)
            {
                _previewSolid = cut.Solid;
                _previewEdges.AddRange(cut.Edges);
            }
        }

        if (_previewSolid is null)
        {
            return;
        }

        for (int index = 0; index < _previewEdges.Count; index++)
        {
            SolidEdge edge = _previewEdges[index];
            Vector3 from = Vector3.Transform(_previewSolid.Points[edge.A], toWorld);
            Vector3 to = Vector3.Transform(_previewSolid.Points[edge.B], toWorld);
            overlay.AddLine(from, to, MeshOverlay.HoverColor, OverlayLines.Bold);
        }
    }

    private IReadOnlySet<int> GetFaces(SolidMesh solid, MeshSelection selected)
    {
        if (Mirror)
        {
            return MeshMirror.ExpandFaces(solid, selected.Faces);
        }

        return selected.Faces;
    }

    private IReadOnlySet<SolidEdge> GetEdges(SolidMesh solid, MeshSelection selected)
    {
        if (Mirror)
        {
            return MeshMirror.ExpandEdges(solid, selected.Edges);
        }

        return selected.Edges;
    }

    // With the mirror on, the ring across the centre line from the edge's is cut the same, unless it is the same ring.
    private MeshResult? CutLoops(SolidMesh solid, SolidEdge edge, int cuts, float slide)
    {
        MeshResult? first = MeshLoopCut.Cut(solid, edge, cuts, slide);
        if (first is null || !Mirror)
        {
            return first;
        }

        int[] twins = MeshMirror.FindTwins(solid);
        if (twins[edge.A] < 0 || twins[edge.B] < 0)
        {
            return first;
        }

        SolidEdge twin = SolidEdge.Of(twins[edge.A], twins[edge.B]);
        MeshTopology cut = new MeshTopology(first.Solid);
        MeshTopology before = new MeshTopology(solid);
        List<SolidEdge> ring = before.GetEdgeRing(edge);
        if (twin == edge || !cut.Has(twin) || ring.Contains(twin))
        {
            return first;
        }

        float[] slides = new float[] { slide, -slide };
        for (int index = 0; index < slides.Length; index++)
        {
            MeshResult? tried = MeshLoopCut.Cut(first.Solid, twin, cuts, slides[index]);
            if (tried is not null && AllTwinned(tried.Solid))
            {
                List<SolidEdge> edges = new List<SolidEdge>();
                edges.AddRange(first.Edges);
                edges.AddRange(tried.Edges);
                return new MeshResult(tried.Solid, tried.Faces) { Edges = edges };
            }
        }

        return first;
    }

    private static bool AllTwinned(SolidMesh solid)
    {
        int[] twins = MeshMirror.FindTwins(solid);
        for (int index = 0; index < twins.Length; index++)
        {
            if (twins[index] < 0)
            {
                return false;
            }
        }

        return true;
    }

    // An undo or redo, or another edit of the entity, gives it another shape: the selection follows it when it can.
    private void RefreshMesh()
    {
        JsonNode? row = _entity.Entry[SolidKind];
        if (ReferenceEquals(row, _readRow) || MeshDrag is not null)
        {
            return;
        }

        _readRow = row;
        string problem;
        SolidMesh? solid = SolidRow.Read(row, out problem);
        if (solid is null)
        {
            return;
        }

        _solid = solid;
        Hover = null;
        if (MeshSelection.TryFollow(solid))
        {
            Changed?.Invoke();
            return;
        }

        MeshSelection selection = new MeshSelection(solid);
        selection.SetElement(MeshSelection.Element);
        selection.KeepHidden(MeshSelection);
        MeshSelection = selection;
        Changed?.Invoke();
    }

    private Matrix4x4 GetToWorld()
    {
        Transform placed = _scene.GetWorldTransform(_entity);
        return ToMatrix(placed);
    }

    private static Matrix4x4 ToMatrix(in Transform transform)
    {
        Matrix4x4 scale = Matrix4x4.CreateScale(transform.Scale);
        Matrix4x4 rotation = Matrix4x4.CreateFromQuaternion(transform.Rotation);
        Matrix4x4 translation = Matrix4x4.CreateTranslation(transform.Position);
        return scale * rotation * translation;
    }

    private static Vector3 SafeScale(Vector3 scale)
    {
        Vector3 safe = scale;
        if (safe.X == 0)
        {
            safe.X = 1;
        }

        if (safe.Y == 0)
        {
            safe.Y = 1;
        }

        if (safe.Z == 0)
        {
            safe.Z = 1;
        }

        return safe;
    }

    private static T[] ToArray<T>(IReadOnlySet<T> values)
    {
        T[] array = new T[values.Count];
        int index = 0;
        foreach (T value in values)
        {
            array[index] = value;
            index++;
        }

        return array;
    }
}
