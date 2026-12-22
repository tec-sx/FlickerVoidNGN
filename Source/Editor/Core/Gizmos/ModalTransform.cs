using System;
using System.Globalization;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Gizmos;

/// <summary>
/// Blender's G, R and S: a move, turn or scale of the selection about its middle that follows the mouse until it is kept or
/// cancelled. X, Y or Z locks it to that axis of the scene's orientation, the same key again to the other orientation (local or
/// global) and a third time frees it; Shift with one locks it to the plane without that axis; C frees it. Typed numbers set it
/// instead of the mouse. A move keeps what is under the mouse under it (along the axis, by the line nearest the mouse's ray; on a
/// plane, where the ray meets it); a turn follows the mouse's angle round the pivot, about the view or the locked axis, turned so it
/// goes the way the mouse goes; a scale is the mouse's distance from the pivot over its first. Snapping rounds the change to steps,
/// and Shift slows the mouse ten times.
/// </summary>
public sealed class ModalTransform
{
    /// <summary>How much of the mouse's motion counts while Shift is held, and how much of a snapping step.</summary>
    public const float Precision = 0.1f;

    /// <summary>The cosine of 5 degrees: an axis this close to the view's direction is moved by the mouse's height instead.</summary>
    private const float AlongView = 0.9962f;

    /// <summary>How close to the pivot, in pixels, the mouse is too close to tell an angle or a scale from.</summary>
    private const float NearPivot = 2;

    private readonly EditorCamera _camera;
    private readonly int _width;
    private readonly int _height;
    private readonly Vector3 _pivot;
    private readonly Quaternion _local;
    private readonly bool _sceneIsLocal;
    private readonly Vector2 _pivotPixel;
    private readonly TransformNumbers _numbers = new TransformNumbers();

    private Vector2 _startMouse;
    private Vector2 _mouse;
    private Vector2 _lastMouse;
    private float _angle;
    private int _axes;
    private int _slot;
    private bool _precise;
    private bool _snap;
    private float _moveStep;
    private float _rotateStep;
    private float _scaleStep;

    /// <param name="camera">The viewport's camera, which the mouse is read through.</param>
    /// <param name="width">The viewport's width in pixels.</param>
    /// <param name="height">The viewport's height in pixels.</param>
    /// <param name="pivot">The middle of what moves, which it turns and scales about.</param>
    /// <param name="local">The active entity's turn, the local orientation.</param>
    /// <param name="sceneIsLocal">Whether the scene's orientation, the first an axis key locks to, is the local one.</param>
    /// <param name="mode">Move, rotate or scale.</param>
    /// <param name="mouse">The mouse when it starts, in pixels from the viewport's top left.</param>
    public ModalTransform(EditorCamera camera, int width, int height, Vector3 pivot, Quaternion local, bool sceneIsLocal, GizmoMode mode, Vector2 mouse)
    {
        _camera = camera;
        _width = Math.Max(width, 1);
        _height = Math.Max(height, 1);
        _pivot = pivot;
        _local = local;
        _sceneIsLocal = sceneIsLocal;
        _pivotPixel = camera.Project(pivot, _width, _height);
        _mouse = mouse;
        _lastMouse = mouse;
        SetMode(mode);
    }

    public GizmoMode Mode { get; private set; }

    /// <summary>The axes it is locked to, as bits: X 1, Y 2, Z 4; 0 when free.</summary>
    public int Axes
    {
        get { return _axes; }
    }

    /// <summary>Whether the lock follows the local orientation rather than the global one.</summary>
    public bool IsLocal
    {
        get
        {
            if (_slot == 1)
            {
                return _sceneIsLocal;
            }

            if (_slot == 2)
            {
                return !_sceneIsLocal;
            }

            return false;
        }
    }

    /// <summary>The orientation the lock follows: the active entity's turn when local, else none.</summary>
    public Quaternion Basis
    {
        get
        {
            if (IsLocal)
            {
                return _local;
            }

            return Quaternion.Identity;
        }
    }

    public Vector3 Pivot
    {
        get { return _pivot; }
    }

    /// <summary>The mouse as last moved, in pixels.</summary>
    public Vector2 Mouse
    {
        get { return _lastMouse; }
    }

    /// <summary>Whether numbers are typed, so they set the change and the mouse is left out.</summary>
    public bool IsTyping
    {
        get { return _numbers.IsTyping; }
    }

    /// <summary>Starts the mode over from where the mouse is, with what moved back where it was, free and with nothing typed.</summary>
    public void SetMode(GizmoMode mode)
    {
        Mode = mode;
        _axes = 0;
        _slot = 0;
        _angle = 0;
        _startMouse = _mouse;
        _numbers.Clear();
    }

    /// <summary>
    /// An axis key: X 0, Y 1, Z 2, with Shift the plane without it. A new lock takes the scene's orientation; the same lock again
    /// takes the other one, and a third time frees it.
    /// </summary>
    public void PressAxis(int axis, bool plane)
    {
        int bit = 1 << axis;
        int mask = bit;
        if (plane)
        {
            mask = 7 & ~bit;
        }

        if (_axes == 0 || mask == _axes)
        {
            _slot = (_slot + 1) % 3;
        }
        else
        {
            _slot = 1;
        }

        if (_slot == 0)
        {
            _axes = 0;
            return;
        }

        _axes = mask;
    }

    /// <summary>Frees it of any lock, as C does.</summary>
    public void ClearAxes()
    {
        _axes = 0;
        _slot = 0;
    }

    /// <summary>The mouse moved, in pixels; while it is precise (Shift) only a tenth of the motion counts.</summary>
    public void MoveMouse(Vector2 mouse, bool precise)
    {
        _precise = precise;
        Vector2 moved = mouse - _lastMouse;
        float share = 1;
        if (precise)
        {
            share = Precision;
        }

        Vector2 from = _lastMouse - _pivotPixel;
        Vector2 to = mouse - _pivotPixel;
        if (from.Length() >= NearPivot && to.Length() >= NearPivot)
        {
            float before = MathF.Atan2(-from.Y, from.X);
            float after = MathF.Atan2(-to.Y, to.X);
            float turned = WrapAngle(after - before);
            _angle += turned * share;
        }

        _mouse += moved * share;
        _lastMouse = mouse;
    }

    /// <summary>A number key, a point, minus, Backspace or Tab, for the numbers typed; false for any other key.</summary>
    public bool TypeKey(ViewportKey key)
    {
        int fields = GetFieldCount();
        return _numbers.Type(key, fields);
    }

    /// <summary>Whether it snaps, and its steps: metres for a move, degrees for a turn, a share of the size for a scale.</summary>
    public void SetSnap(bool on, float move, float rotateDegrees, float scale)
    {
        _snap = on;
        _moveStep = move;
        _rotateStep = rotateDegrees;
        _scaleStep = scale;
    }

    /// <summary>
    /// The change as a world matrix about the pivot, with the lock along a basis: <see cref="Basis"/>, or each entity's own turn when
    /// the lock is local, as Blender moves each object along its own axes.
    /// </summary>
    public Matrix4x4 GetChange(Quaternion basis)
    {
        if (Mode == GizmoMode.Move)
        {
            Vector3 offset = GetOffset(basis);
            return Matrix4x4.CreateTranslation(offset);
        }

        Matrix4x4 toPivot = Matrix4x4.CreateTranslation(-_pivot);
        Matrix4x4 back = Matrix4x4.CreateTranslation(_pivot);
        if (Mode == GizmoMode.Rotate)
        {
            Quaternion turn = GetTurn(basis);
            Matrix4x4 turning = Matrix4x4.CreateFromQuaternion(turn);
            return toPivot * turning * back;
        }

        if (Mode == GizmoMode.Scale)
        {
            Vector3 factors = GetFactors();
            Quaternion undone = Quaternion.Inverse(basis);
            Matrix4x4 intoBasis = Matrix4x4.CreateFromQuaternion(undone);
            Matrix4x4 scaling = Matrix4x4.CreateScale(factors);
            Matrix4x4 outOfBasis = Matrix4x4.CreateFromQuaternion(basis);
            return toPivot * intoBasis * scaling * outOfBasis * back;
        }

        return Matrix4x4.Identity;
    }

    /// <summary>An entity's place after the change: moved, turned or scaled about the pivot, its scale along its own axes.</summary>
    public Transform Apply(in Transform start, Quaternion basis)
    {
        Matrix4x4 change = GetChange(basis);
        Transform result = start;
        result.Position = Vector3.Transform(start.Position, change);
        if (Mode == GizmoMode.Rotate)
        {
            Quaternion turn = GetTurn(basis);
            Quaternion turned = turn * start.Rotation;
            result.Rotation = Quaternion.Normalize(turned);
        }
        else if (Mode == GizmoMode.Scale)
        {
            float x = GetStretch(change, start.Rotation, Vector3.UnitX);
            float y = GetStretch(change, start.Rotation, Vector3.UnitY);
            float z = GetStretch(change, start.Rotation, Vector3.UnitZ);
            Vector3 stretch = new Vector3(x, y, z);
            result.Scale = start.Scale * stretch;
        }

        return result;
    }

    /// <summary>The world direction of an axis of the lock's orientation, for drawing it.</summary>
    public Vector3 GetAxis(int axis)
    {
        Vector3 unit = GetUnit(axis);
        Quaternion basis = Basis;
        return Vector3.Transform(unit, basis);
    }

    /// <summary>What it does, for the status bar, as Blender's header: "Move 2.5 m along global X", "Rotate 90° about global Z".</summary>
    public string Describe()
    {
        string locked = DescribeLock();
        if (Mode == GizmoMode.Move)
        {
            string amounts = DescribeMove();
            return "Move " + amounts + " m" + locked;
        }

        if (Mode == GizmoMode.Rotate)
        {
            string degrees;
            if (_numbers.IsTyping)
            {
                degrees = _numbers.GetText(0);
            }
            else
            {
                float radians = GetAngle();
                degrees = Format(float.RadiansToDegrees(radians));
            }

            if (_axes == 0)
            {
                return "Rotate " + degrees + "° about the view";
            }

            return "Rotate " + degrees + "°" + locked;
        }

        string factors = DescribeScale();
        return "Scale " + factors + locked;
    }

    private Vector3 GetOffset(Quaternion basis)
    {
        Vector3 values = GetMoveValues();
        if (_axes == 0)
        {
            return values;
        }

        return Vector3.Transform(values, basis);
    }

    /// <summary>A move's amounts: the world's offset when free, else along the lock's orientation's axes.</summary>
    private Vector3 GetMoveValues()
    {
        if (_numbers.IsTyping)
        {
            return GetTypedAlongAxes(0);
        }

        Ray from = _camera.GetRay(_startMouse, _width, _height);
        Ray to = _camera.GetRay(_mouse, _width, _height);
        if (_axes == 0)
        {
            Vector3 offset = GetViewOffset(from, to);
            return new Vector3(SnapMove(offset.X), SnapMove(offset.Y), SnapMove(offset.Z));
        }

        Quaternion basis = Basis;
        int single = GetSingleAxis();
        if (single >= 0)
        {
            Vector3 unit = GetUnit(single);
            Vector3 axis = Vector3.Transform(unit, basis);
            float along = GetAlong(axis, from, to);
            float snapped = SnapMove(along);
            return unit * snapped;
        }

        int across = GetPlaneNormalAxis();
        Vector3 normalUnit = GetUnit(across);
        Vector3 normal = Vector3.Transform(normalUnit, basis);
        Vector3 moved = GetPlaneOffset(normal, from, to);
        Quaternion undone = Quaternion.Inverse(basis);
        Vector3 local = Vector3.Transform(moved, undone);
        Vector3 kept = new Vector3(SnapMove(local.X), SnapMove(local.Y), SnapMove(local.Z));
        return kept * (Vector3.One - normalUnit);
    }

    /// <summary>The offset between where two rays meet the plane through the pivot that faces the view.</summary>
    private Vector3 GetViewOffset(Ray from, Ray to)
    {
        Vector3 facing = _camera.Forward;
        Vector3 start;
        Vector3 end;
        if (!from.IntersectPlane(_pivot, facing, out start) || !to.IntersectPlane(_pivot, facing, out end))
        {
            return Vector3.Zero;
        }

        return end - start;
    }

    /// <summary>
    /// How far the mouse moved along an axis through the pivot: between the axis's points nearest each ray, or, for an axis within 5
    /// degrees of the view's direction, by the mouse's height, up going away from the eye.
    /// </summary>
    private float GetAlong(Vector3 axis, Ray from, Ray to)
    {
        float facing = Vector3.Dot(axis, _camera.Forward);
        if (MathF.Abs(facing) > AlongView)
        {
            float perPixel = _camera.WorldUnitsPerPixel(_pivot, _height);
            float up = _startMouse.Y - _mouse.Y;
            float sign = 1;
            if (facing < 0)
            {
                sign = -1;
            }

            return up * perPixel * sign;
        }

        float start;
        float end;
        if (!from.ClosestOnLine(_pivot, axis, out start) || !to.ClosestOnLine(_pivot, axis, out end))
        {
            return 0;
        }

        return end - start;
    }

    /// <summary>The offset between where two rays meet a plane through the pivot; for a plane seen edge on, the view's offset laid on it.</summary>
    private Vector3 GetPlaneOffset(Vector3 normal, Ray from, Ray to)
    {
        Vector3 start;
        Vector3 end;
        float facing = MathF.Abs(Vector3.Dot(normal, _camera.Forward));
        if (facing > 1 - AlongView && from.IntersectPlane(_pivot, normal, out start) && to.IntersectPlane(_pivot, normal, out end))
        {
            return end - start;
        }

        Vector3 offset = GetViewOffset(from, to);
        float across = Vector3.Dot(offset, normal);
        return offset - (normal * across);
    }

    private Quaternion GetTurn(Quaternion basis)
    {
        Vector3 axis = -_camera.Forward;
        if (_axes != 0)
        {
            int index = GetTurnAxis();
            Vector3 unit = GetUnit(index);
            axis = Vector3.Transform(unit, basis);
        }

        float angle = GetAngle();
        Vector3 unitAxis = Vector3.Normalize(axis);
        return Quaternion.CreateFromAxisAngle(unitAxis, angle);
    }

    /// <summary>
    /// The turn in radians: as typed, or the mouse's angle round the pivot, turned the other way for an axis that points into the
    /// screen so the selection goes the way the mouse goes.
    /// </summary>
    private float GetAngle()
    {
        if (_numbers.IsTyping)
        {
            float typed = _numbers.GetValue(0);
            return float.DegreesToRadians(typed);
        }

        float angle = _angle;
        if (_axes != 0)
        {
            int index = GetTurnAxis();
            Vector3 axis = GetAxis(index);
            if (Vector3.Dot(axis, _camera.Forward) > 0)
            {
                angle = -angle;
            }
        }

        if (!_snap || _rotateStep <= 0)
        {
            return angle;
        }

        float step = float.DegreesToRadians(GetStep(_rotateStep));
        return MathF.Round(angle / step) * step;
    }

    /// <summary>The scale along each axis of the lock's orientation: what is typed, or the mouse's distance from the pivot over its first.</summary>
    private Vector3 GetFactors()
    {
        int axes = _axes;
        if (axes == 0)
        {
            axes = 7;
        }

        Vector3 factors = Vector3.One;
        if (_numbers.IsTyping)
        {
            Vector3 typed = GetTypedAlongAxes(1);
            if (_numbers.HasOnlyFirst())
            {
                float first = _numbers.GetValue(0);
                typed = new Vector3(first, first, first);
            }

            return Pick(axes, typed, factors);
        }

        float ratio = GetRatio();
        Vector3 scaled = new Vector3(ratio, ratio, ratio);
        return Pick(axes, scaled, factors);
    }

    private float GetRatio()
    {
        float first = Vector2.Distance(_startMouse, _pivotPixel);
        if (first < NearPivot)
        {
            return 1;
        }

        float now = Vector2.Distance(_mouse, _pivotPixel);
        float ratio = now / first;
        if (!_snap || _scaleStep <= 0)
        {
            return ratio;
        }

        float step = GetStep(_scaleStep);
        return MathF.Round(ratio / step) * step;
    }

    /// <summary>
    /// The typed fields along the axes they set: free, X Y Z in turn; locked to an axis, the first field along it; locked to a plane,
    /// the first two along its two axes. An axis with nothing typed for it takes the given value.
    /// </summary>
    private Vector3 GetTypedAlongAxes(float unset)
    {
        Vector3 values = new Vector3(unset, unset, unset);
        int field = 0;
        for (int axis = 0; axis < 3; axis++)
        {
            bool used = _axes == 0 || (_axes & (1 << axis)) != 0;
            if (!used)
            {
                continue;
            }

            if (_numbers.HasValue(field))
            {
                float value = _numbers.GetValue(field);
                values = SetComponent(values, axis, value);
            }

            field++;
        }

        return values;
    }

    private int GetFieldCount()
    {
        if (Mode == GizmoMode.Rotate)
        {
            return 1;
        }

        if (_axes == 0)
        {
            return 3;
        }

        if (GetSingleAxis() >= 0)
        {
            return 1;
        }

        return 2;
    }

    /// <summary>The one axis it is locked to; -1 when free or on a plane.</summary>
    private int GetSingleAxis()
    {
        switch (_axes)
        {
            case 1:
                return 0;
            case 2:
                return 1;
            case 4:
                return 2;
            default:
                return -1;
        }
    }

    /// <summary>The axis a plane lock leaves out, its normal.</summary>
    private int GetPlaneNormalAxis()
    {
        if ((_axes & 1) == 0)
        {
            return 0;
        }

        if ((_axes & 2) == 0)
        {
            return 1;
        }

        return 2;
    }

    /// <summary>The axis a turn goes about: the one locked to, or a plane's normal, as Blender turns on a plane.</summary>
    private int GetTurnAxis()
    {
        int single = GetSingleAxis();
        if (single >= 0)
        {
            return single;
        }

        return GetPlaneNormalAxis();
    }

    private float SnapMove(float value)
    {
        if (!_snap || _moveStep <= 0)
        {
            return value;
        }

        float step = GetStep(_moveStep);
        return MathF.Round(value / step) * step;
    }

    /// <summary>A snapping step, a tenth of it while Shift is held.</summary>
    private float GetStep(float step)
    {
        if (_precise)
        {
            return step * Precision;
        }

        return step;
    }

    private string DescribeLock()
    {
        if (_axes == 0)
        {
            return string.Empty;
        }

        string orientation = "global";
        if (IsLocal)
        {
            orientation = "local";
        }

        if (Mode == GizmoMode.Rotate)
        {
            int about = GetTurnAxis();
            return " about " + orientation + " " + GetAxisName(about);
        }

        int single = GetSingleAxis();
        if (single >= 0)
        {
            return " along " + orientation + " " + GetAxisName(single);
        }

        string plane = string.Empty;
        for (int axis = 0; axis < 3; axis++)
        {
            if ((_axes & (1 << axis)) != 0)
            {
                plane += GetAxisName(axis);
            }
        }

        return " on " + orientation + " " + plane;
    }

    private string DescribeMove()
    {
        if (_numbers.IsTyping)
        {
            return DescribeTyped();
        }

        Vector3 values = GetMoveValues();
        return DescribeValues(values);
    }

    private string DescribeScale()
    {
        if (_numbers.IsTyping)
        {
            if (_axes == 0 && _numbers.HasOnlyFirst())
            {
                return _numbers.GetText(0);
            }

            return DescribeTyped();
        }

        float ratio = GetRatio();
        return Format(ratio);
    }

    /// <summary>The typed fields as typed, a 0 for one left empty, joined by commas.</summary>
    private string DescribeTyped()
    {
        int fields = GetFieldCount();
        string text = string.Empty;
        for (int field = 0; field < fields; field++)
        {
            string typed = _numbers.GetText(field);
            if (typed.Length == 0)
            {
                typed = "0";
            }

            if (field > 0)
            {
                text += ", ";
            }

            text += typed;
        }

        return text;
    }

    /// <summary>The amounts on the axes it works on, joined by commas.</summary>
    private string DescribeValues(Vector3 values)
    {
        string text = string.Empty;
        for (int axis = 0; axis < 3; axis++)
        {
            bool used = _axes == 0 || (_axes & (1 << axis)) != 0;
            if (!used)
            {
                continue;
            }

            if (text.Length > 0)
            {
                text += ", ";
            }

            float value = GetComponent(values, axis);
            text += Format(value);
        }

        return text;
    }

    private static string Format(float value)
    {
        float rounded = MathF.Round(value, 3);
        if (rounded == 0)
        {
            rounded = 0;
        }

        return rounded.ToString("0.###", CultureInfo.InvariantCulture);
    }

    /// <summary>How long an entity's own axis grows under a change, the scale along it after.</summary>
    private static float GetStretch(in Matrix4x4 change, Quaternion rotation, Vector3 unit)
    {
        Vector3 axis = Vector3.Transform(unit, rotation);
        Vector3 stretched = Vector3.TransformNormal(axis, change);
        return stretched.Length();
    }

    /// <summary>The value's components on the axes the mask names, the fallback's elsewhere.</summary>
    private static Vector3 Pick(int axes, Vector3 value, Vector3 fallback)
    {
        Vector3 picked = fallback;
        for (int axis = 0; axis < 3; axis++)
        {
            if ((axes & (1 << axis)) != 0)
            {
                float component = GetComponent(value, axis);
                picked = SetComponent(picked, axis, component);
            }
        }

        return picked;
    }

    private static float GetComponent(Vector3 value, int axis)
    {
        switch (axis)
        {
            case 0:
                return value.X;
            case 1:
                return value.Y;
            default:
                return value.Z;
        }
    }

    private static Vector3 SetComponent(Vector3 value, int axis, float component)
    {
        Vector3 changed = value;
        switch (axis)
        {
            case 0:
                changed.X = component;
                break;
            case 1:
                changed.Y = component;
                break;
            default:
                changed.Z = component;
                break;
        }

        return changed;
    }

    private static Vector3 GetUnit(int axis)
    {
        switch (axis)
        {
            case 0:
                return Vector3.UnitX;
            case 1:
                return Vector3.UnitY;
            default:
                return Vector3.UnitZ;
        }
    }

    private static string GetAxisName(int axis)
    {
        switch (axis)
        {
            case 0:
                return "X";
            case 1:
                return "Y";
            default:
                return "Z";
        }
    }

    /// <summary>An angle brought into -pi..pi, so crossing the line behind the pivot does not jump a whole turn.</summary>
    private static float WrapAngle(float angle)
    {
        float wrapped = angle;
        while (wrapped > MathF.PI)
        {
            wrapped -= 2 * MathF.PI;
        }

        while (wrapped < -MathF.PI)
        {
            wrapped += 2 * MathF.PI;
        }

        return wrapped;
    }
}
