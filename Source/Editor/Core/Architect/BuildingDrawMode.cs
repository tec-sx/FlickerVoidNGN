using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Buildings;
using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Gizmos;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Undo;
using Straylight.Editor.Core.Viewports;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Presentation.Architect.Making;
using Straylight.Extensions.Presentation.Architect.Plans;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Architect;

/// <summary>
/// Greybox's Building tool: corners clicked on the ground (snapped to the grid and to right angles, the first clicked again to close)
/// or a rectangle dragged, then the walls raised by moving up and kept by a click, which adds the building entity and enters it.
/// </summary>
public sealed class BuildingDrawMode : IViewportMode
{
    public const float DefaultHeight = 3;
    public const float LowestHeight = 0.5f;
    public const float HighestHeight = 30;

    /// <summary>How far from the right angle to the last wall a corner still snaps to it, in degrees.</summary>
    public const float RightAngleReach = 8;

    private readonly EditorScene _scene;
    private readonly EditorCamera _camera;
    private readonly GizmoSnap _snap;
    private readonly float _ground;
    private readonly List<Vector2> _corners = new List<Vector2>();
    private int _width = 1;
    private int _height = 1;
    private bool _hasHover;
    private Vector2 _hover;
    private bool _dragging;
    private Vector2 _dragStart;
    private float _raise = DefaultHeight;

    public BuildingDrawMode(EditorScene scene, EditorCamera camera, GizmoSnap snap, float ground)
    {
        _scene = scene;
        _camera = camera;
        _snap = snap;
        _ground = ground;
    }

    /// <summary>Raised with the building made once its walls are kept.</summary>
    public event Action<Entity>? Finished;

    /// <summary>Raised when the drawing is given up.</summary>
    public event Action? Cancelled;

    public event Action? Changed;

    public UndoHistory History
    {
        get { return _scene.History; }
    }

    /// <summary>How the shape is drawn: corner by corner, or as a rectangle in one drag.</summary>
    public BuildingDrawType DrawType { get; set; }

    /// <summary>Whether the shape is closed and the walls follow the mouse up.</summary>
    public bool IsRaising { get; private set; }

    /// <summary>Whether corners snap to right angles with the wall before.</summary>
    public bool SnapsRightAngles { get; set; } = true;

    /// <summary>The walls' thickness and the floor's, given to the new building.</summary>
    public float Wall { get; set; } = 0.3f;

    public float Floor { get; set; } = 0.2f;

    /// <summary>The corners so far, across X and Z of the world.</summary>
    public IReadOnlyList<Vector2> Corners
    {
        get { return _corners; }
    }

    /// <summary>The walls' height while raising.</summary>
    public float RaisedHeight
    {
        get { return _raise; }
        set { _raise = Math.Clamp(value, LowestHeight, HighestHeight); }
    }

    /// <summary>What the Apply bar says: the corners so far, or the height being raised.</summary>
    public string Summary
    {
        get
        {
            if (IsRaising)
            {
                return "height " + Metres(_raise) + " m";
            }

            return _corners.Count.ToString(CultureInfo.InvariantCulture) + " corners";
        }
    }

    public void PointerPressed(Vector2 pixel, int width, int height)
    {
        _width = width;
        _height = height;
        if (IsRaising)
        {
            Finish();
            return;
        }

        Vector2 point;
        if (!TryGetGround(pixel, out point))
        {
            return;
        }

        if (DrawType == BuildingDrawType.Rectangle)
        {
            _dragging = true;
            _dragStart = point;
            _hover = point;
            _hasHover = true;
            return;
        }

        if (_corners.Count >= 3 && (IsOnFirst(pixel) || Vector2.DistanceSquared(_corners[0], point) < 1e-6f))
        {
            Close();
            return;
        }

        if (_corners.Count > 0 && Vector2.DistanceSquared(_corners[_corners.Count - 1], point) < 1e-6f)
        {
            return;
        }

        _corners.Add(point);
        Changed?.Invoke();
    }

    public void PointerMoved(Vector2 pixel, int width, int height)
    {
        _width = width;
        _height = height;
        if (IsRaising)
        {
            Raise(pixel);
            return;
        }

        Vector2 point;
        _hasHover = TryGetGround(pixel, out point);
        if (_hasHover)
        {
            _hover = point;
        }
    }

    public void PointerLeft()
    {
        if (!_dragging)
        {
            _hasHover = false;
        }
    }

    public void PointerReleased()
    {
        if (!_dragging)
        {
            return;
        }

        _dragging = false;
        Vector2 size = Vector2.Abs(_hover - _dragStart);
        if (size.X < _snap.Step / 2 || size.Y < _snap.Step / 2)
        {
            return;
        }

        _corners.Clear();
        _corners.Add(_dragStart);
        _corners.Add(new Vector2(_hover.X, _dragStart.Y));
        _corners.Add(_hover);
        _corners.Add(new Vector2(_dragStart.X, _hover.Y));
        Close();
    }

    public void Update()
    {
    }

    public bool Save()
    {
        return _scene.Save();
    }

    /// <summary>Enter: closes the shape, or keeps the raised walls. False when there is nothing to keep yet.</summary>
    public bool Apply()
    {
        if (IsRaising)
        {
            Finish();
            return true;
        }

        if (_corners.Count >= 3)
        {
            Close();
            return true;
        }

        return false;
    }

    /// <summary>Escape: lowers the raised walls back to the shape, takes the last corner back, or gives the drawing up.</summary>
    public void Cancel()
    {
        if (IsRaising)
        {
            IsRaising = false;
            if (DrawType == BuildingDrawType.Rectangle)
            {
                _corners.Clear();
            }

            Changed?.Invoke();
            return;
        }

        if (_corners.Count > 0)
        {
            _corners.RemoveAt(_corners.Count - 1);
            Changed?.Invoke();
            return;
        }

        Cancelled?.Invoke();
    }

    /// <summary>Takes the shape as closed, its walls to be raised.</summary>
    public void Close()
    {
        if (_corners.Count < 3)
        {
            return;
        }

        IsRaising = true;
        _dragging = false;
        Changed?.Invoke();
    }

    /// <summary>Adds the building as drawn, standing at its first corner, and raises <see cref="Finished"/>; null when the shape has no area.</summary>
    public Entity? Finish()
    {
        Vector2 origin = _corners[0];
        Vector2[] local = new Vector2[_corners.Count];
        for (int i = 0; i < _corners.Count; i++)
        {
            local[i] = _corners[i] - origin;
        }

        PlanStorey? storey = PlanEdits.MakeOutline(local, _raise, "Room");
        if (storey is null)
        {
            Cancel();
            return null;
        }

        BuildingPlan plan = new BuildingPlan();
        plan.Wall = Wall;
        plan.Floor = Floor;
        plan.Storeys.Add(storey);
        string row = ArchitectMode.WritePlan(plan);
        JsonObject entry = new JsonObject();
        entry[Straylight.Editor.Game.SceneEntity.NameKey] = NextName();
        JsonObject transform = new JsonObject();
        transform["position"] = new JsonArray((double)origin.X, (double)_ground, (double)origin.Y);
        entry[Straylight.Editor.Game.SceneEntity.TransformKey] = transform;
        entry[ArchitectMode.BuildingKind] = JsonNode.Parse(row);
        Entity building = _scene.AddEntity(entry);
        Finished?.Invoke(building);
        return building;
    }

    /// <summary>The corners and the wall to the mouse while drawing, the walls' outline at their height while raising.</summary>
    public void Draw(OverlayBuilder overlay, int viewportHeight)
    {
        int count = _corners.Count;
        Vector3 up = new Vector3(0, _raise, 0);
        for (int i = 0; i < count; i++)
        {
            Vector3 corner = ToWorld(_corners[i]);
            overlay.AddHandle(corner, 4, ArchitectMode.PreviewColor, ArchitectMode.PreviewColor);
            bool closing = i == count - 1;
            if (closing && !IsRaising)
            {
                continue;
            }

            Vector3 next = ToWorld(_corners[(i + 1) % count]);
            overlay.AddLine(corner, next, ArchitectMode.PreviewColor, OverlayLines.Bold);
            if (IsRaising)
            {
                Vector3 top = corner + up;
                Vector3 nextTop = next + up;
                overlay.AddLine(top, nextTop, ArchitectMode.PreviewColor, OverlayLines.Bold);
                overlay.AddLine(corner, top, ArchitectMode.PreviewColor, OverlayLines.Thin);
            }
        }

        if (IsRaising || !_hasHover)
        {
            return;
        }

        Vector3 hover = ToWorld(_hover);
        if (_dragging)
        {
            Vector3 a = ToWorld(_dragStart);
            Vector3 b = ToWorld(new Vector2(_hover.X, _dragStart.Y));
            Vector3 d = ToWorld(new Vector2(_dragStart.X, _hover.Y));
            overlay.AddLine(a, b, ArchitectMode.PreviewColor, OverlayLines.Bold);
            overlay.AddLine(b, hover, ArchitectMode.PreviewColor, OverlayLines.Bold);
            overlay.AddLine(hover, d, ArchitectMode.PreviewColor, OverlayLines.Bold);
            overlay.AddLine(d, a, ArchitectMode.PreviewColor, OverlayLines.Bold);
            return;
        }

        overlay.AddDot(hover, 4, ArchitectMode.PreviewColor);
        if (count == 0)
        {
            return;
        }

        Vector3 last = ToWorld(_corners[count - 1]);
        overlay.AddDashedLine(last, hover, ArchitectMode.PreviewColor, OverlayLines.Bold);
        if (count >= 2)
        {
            Vector3 first = ToWorld(_corners[0]);
            overlay.AddDashedLine(hover, first, ArchitectMode.WallColor, OverlayLines.Thin);
        }
    }

    /// <summary>The lengths of the walls drawn and of the one to the mouse, or the walls' height while raising.</summary>
    public void CollectLabels(List<ArchitectLabel> labels)
    {
        int count = _corners.Count;
        if (IsRaising)
        {
            Vector3 top = ToWorld(_corners[0]) + new Vector3(0, _raise, 0);
            labels.Add(new ArchitectLabel(top, Metres(_raise) + " m", "high", PlanLabelKind.Drag));
            return;
        }

        for (int i = 0; i + 1 < count; i++)
        {
            AddLength(labels, _corners[i], _corners[i + 1], PlanLabelKind.Dimension);
        }

        if (count > 0 && _hasHover && !_dragging)
        {
            AddLength(labels, _corners[count - 1], _hover, PlanLabelKind.Drag);
        }

        if (_dragging && _hasHover)
        {
            AddLength(labels, _dragStart, new Vector2(_hover.X, _dragStart.Y), PlanLabelKind.Drag);
            AddLength(labels, new Vector2(_hover.X, _dragStart.Y), _hover, PlanLabelKind.Drag);
        }
    }

    private void AddLength(List<ArchitectLabel> labels, Vector2 from, Vector2 to, PlanLabelKind kind)
    {
        float length = Vector2.Distance(from, to);
        if (length < 1e-3f)
        {
            return;
        }

        Vector2 middle = (from + to) / 2;
        Vector3 point = ToWorld(middle);
        labels.Add(new ArchitectLabel(point, Metres(length) + " m", string.Empty, kind));
    }

    private bool TryGetGround(Vector2 pixel, out Vector2 point)
    {
        Ray ray = _camera.GetRay(pixel, _width, _height);
        Vector3 floor;
        point = Vector2.Zero;
        if (!PlanPicker.TryGetFloorPoint(in ray, _ground, out floor))
        {
            return false;
        }

        Vector2 flat = new Vector2(floor.X, floor.Z);
        Vector2 snapped = new Vector2(_snap.Apply(flat.X), _snap.Apply(flat.Y));
        point = SnapRightAngle(snapped);
        return true;
    }

    /// <summary>A corner close to square with the last wall, or in line with the last corner across an axis, put square.</summary>
    private Vector2 SnapRightAngle(Vector2 point)
    {
        int count = _corners.Count;
        if (!SnapsRightAngles || count == 0)
        {
            return point;
        }

        Vector2 last = _corners[count - 1];
        Vector2 along = point - last;
        float length = along.Length();
        if (length < 1e-4f)
        {
            return point;
        }

        Vector2 axis = Vector2.UnitX;
        if (count >= 2)
        {
            Vector2 before = last - _corners[count - 2];
            if (before.LengthSquared() > 1e-8f)
            {
                axis = Vector2.Normalize(before);
            }
        }

        Vector2 across = new Vector2(-axis.Y, axis.X);
        Vector2 direction = along / length;
        float reach = MathF.Sin(float.DegreesToRadians(RightAngleReach));
        float acrossAmount = Vector2.Dot(direction, across);
        float alongAmount = Vector2.Dot(direction, axis);
        if (MathF.Abs(alongAmount) <= reach)
        {
            float distance = Vector2.Dot(along, across);
            return last + (across * distance);
        }

        if (MathF.Abs(acrossAmount) <= reach)
        {
            float distance = Vector2.Dot(along, axis);
            return last + (axis * distance);
        }

        return point;
    }

    private bool IsOnFirst(Vector2 pixel)
    {
        Vector3 first = ToWorld(_corners[0]);
        Vector2 seen = _camera.Project(first, _width, _height);
        return Vector2.Distance(seen, pixel) <= ArchitectMode.CornerReach;
    }

    /// <summary>The walls follow the mouse up the vertical through the last corner, snapped.</summary>
    private void Raise(Vector2 pixel)
    {
        Ray ray = _camera.GetRay(pixel, _width, _height);
        Vector3 foot = ToWorld(_corners[_corners.Count - 1]);
        float rise = GetRise(ray, foot);
        float snapped = _snap.Apply(rise);
        RaisedHeight = snapped;
        Changed?.Invoke();
    }

    /// <summary>How far up the vertical through the foot the ray passes nearest to it.</summary>
    public static float GetRise(in Ray ray, Vector3 foot)
    {
        Vector3 up = Vector3.UnitY;
        Vector3 offset = foot - ray.Origin;
        float facing = Vector3.Dot(ray.Direction, up);
        float denominator = 1 - (facing * facing);
        if (denominator < 1e-6f)
        {
            return 0;
        }

        float alongUp = Vector3.Dot(offset, up);
        float alongRay = Vector3.Dot(offset, ray.Direction);
        float t = ((facing * alongRay) - alongUp) / denominator;
        return t;
    }

    private Vector3 ToWorld(Vector2 point)
    {
        return new Vector3(point.X, _ground, point.Y);
    }

    private string NextName()
    {
        for (int number = 1; ; number++)
        {
            string name = "Building " + number.ToString(CultureInfo.InvariantCulture);
            if (_scene.Find(name) is null)
            {
                return name;
            }
        }
    }

    private static string Metres(float value)
    {
        return value.ToString("0.00", CultureInfo.InvariantCulture);
    }
}
