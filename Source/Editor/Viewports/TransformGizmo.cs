using System;
using System.Numerics;

namespace Straylight.Editor.Viewports;

/// <summary>
/// The move, rotate and scale handles over the chosen entity, in the picture's pixels: arrows along the world's axes, rings about
/// them, and the entity's own axes with a box in the middle for scaling. It finds the handle under a pixel and turns a drag of one
/// into a new place, turn or scale; each handle reaches <see cref="HandlePixels"/> whatever the zoom.
/// </summary>
public sealed class TransformGizmo
{
    public const float HandlePixels = 90;
    public const float HitPixels = 8;
    public const float MiddlePixels = 10;
    public const int RingSegments = 48;
    public const float SnapMetres = 0.25f;
    public const float SnapDegrees = 15;
    public const float SnapScale = 0.1f;

    // An axis seen shorter than this, or a ring seen this nearly edge on, is hidden: it points at the camera.
    private const float ShortestAxisPixels = 12;
    private const float EdgeOn = 0.05f;

    public GizmoModeType Mode = GizmoModeType.Move;

    private readonly Vector3[] _axes = new Vector3[3];
    private readonly Vector2[] _ends = new Vector2[3];
    private readonly bool[] _shown = new bool[3];
    private readonly Vector2[] _rings = new Vector2[3 * (RingSegments + 1)];
    private Vector2 _origin;
    private Vector3 _worldOrigin;
    private Quaternion _worldRotation = Quaternion.Identity;
    private float _length = 1;
    private bool _placed;

    // What the drag started from, kept while the handles are laid out again over the moving entity.
    private readonly Vector3[] _dragAxes = new Vector3[3];
    private readonly Vector2[] _dragSeenAxes = new Vector2[3];
    private GizmoAxisType _dragAxis;
    private Vector2 _dragStart;
    private Vector2 _dragTangent;
    private Vector3 _dragOrigin;
    private Quaternion _dragRotation = Quaternion.Identity;
    private float _dragLength = 1;

    /// <summary>Whether the gizmo is in the picture.</summary>
    public bool IsPlaced
    {
        get { return _placed; }
    }

    public Vector2 Origin
    {
        get { return _origin; }
    }

    /// <summary>The handles' length in metres where the entity stands.</summary>
    public float Length
    {
        get { return _length; }
    }

    public GizmoAxisType DragAxis
    {
        get { return _dragAxis; }
    }

    /// <summary>Lays the handles out over a point of the world turned as the rotation; false when the point is not in front of the camera.</summary>
    public bool Place(OrbitCamera camera, int width, int height, Vector3 origin, Quaternion rotation)
    {
        _placed = false;
        _worldOrigin = origin;
        _worldRotation = rotation;
        Vector2 seen;
        if (Mode == GizmoModeType.Select || !camera.TryGetPixel(origin, width, height, out seen))
        {
            return false;
        }

        Quaternion cameraRotation = camera.Rotation;
        Vector3 right = Vector3.Transform(Vector3.UnitX, cameraRotation);
        Vector3 forward = Vector3.Transform(-Vector3.UnitZ, cameraRotation);
        Vector3 aside = origin + right;
        Vector2 asideSeen;
        if (!camera.TryGetPixel(aside, width, height, out asideSeen))
        {
            return false;
        }

        float pixelsPerMetre = Vector2.Distance(asideSeen, seen);
        if (pixelsPerMetre <= 0)
        {
            return false;
        }

        _origin = seen;
        _length = HandlePixels / pixelsPerMetre;
        for (int axis = 0; axis < 3; axis++)
        {
            Vector3 direction = GetWorldAxis(axis);
            if (Mode == GizmoModeType.Scale)
            {
                direction = Vector3.Transform(direction, rotation);
            }

            _axes[axis] = direction;
            Vector3 end = origin + (direction * _length);
            Vector2 endSeen;
            bool inFront = camera.TryGetPixel(end, width, height, out endSeen);
            _ends[axis] = endSeen;
            if (Mode == GizmoModeType.Rotate)
            {
                float facing = MathF.Abs(Vector3.Dot(direction, forward));
                _shown[axis] = facing > EdgeOn && LayRing(camera, width, height, axis);
            }
            else
            {
                _shown[axis] = inFront && Vector2.Distance(endSeen, seen) >= ShortestAxisPixels;
            }
        }

        _placed = true;
        return true;
    }

    /// <summary>Takes the handles out of the picture, as when nothing is chosen.</summary>
    public void Hide()
    {
        _placed = false;
    }

    public bool IsShown(GizmoAxisType axis)
    {
        int index = GetIndex(axis);
        return _placed && index >= 0 && _shown[index];
    }

    public Vector2 GetEnd(GizmoAxisType axis)
    {
        return _ends[GetIndex(axis)];
    }

    /// <summary>A ring's points in the picture, the first again at the end.</summary>
    public ReadOnlySpan<Vector2> GetRing(GizmoAxisType axis)
    {
        int index = GetIndex(axis);
        return new ReadOnlySpan<Vector2>(_rings, index * (RingSegments + 1), RingSegments + 1);
    }

    /// <summary>The handle within <see cref="HitPixels"/> of the pixel, the nearest if more are.</summary>
    public GizmoAxisType HitTest(Vector2 pixel)
    {
        if (!_placed)
        {
            return GizmoAxisType.None;
        }

        if (Mode == GizmoModeType.Scale && Vector2.Distance(pixel, _origin) <= MiddlePixels)
        {
            return GizmoAxisType.All;
        }

        GizmoAxisType found = GizmoAxisType.None;
        float best = HitPixels;
        for (int axis = 0; axis < 3; axis++)
        {
            if (!_shown[axis])
            {
                continue;
            }

            float distance;
            if (Mode == GizmoModeType.Rotate)
            {
                int unused;
                distance = GetRingDistance(axis, pixel, out unused);
            }
            else
            {
                distance = GetSegmentDistance(pixel, _origin, _ends[axis]);
            }

            if (distance <= best)
            {
                best = distance;
                found = (GizmoAxisType)(axis + 1);
            }
        }

        return found;
    }

    /// <summary>Starts dragging a handle from a pixel; the gizmo's place and turn as placed are where the drag starts from.</summary>
    public void Begin(GizmoAxisType axis, Vector2 pixel)
    {
        _dragAxis = axis;
        _dragStart = pixel;
        _dragTangent = Vector2.Zero;
        _dragOrigin = _worldOrigin;
        _dragRotation = _worldRotation;
        _dragLength = _length;
        for (int each = 0; each < 3; each++)
        {
            _dragAxes[each] = _axes[each];
            _dragSeenAxes[each] = _ends[each] - _origin;
        }

        int index = GetIndex(axis);
        if (Mode == GizmoModeType.Rotate && index >= 0)
        {
            int nearest;
            GetRingDistance(index, pixel, out nearest);
            int start = index * (RingSegments + 1);
            int before = nearest - 1;
            if (before < 0)
            {
                before = RingSegments - 1;
            }

            int after = nearest + 1;
            Vector2 along = _rings[start + after] - _rings[start + before];
            if (along.LengthSquared() > 0)
            {
                _dragTangent = Vector2.Normalize(along);
            }
        }
    }

    public void End()
    {
        _dragAxis = GizmoAxisType.None;
    }

    /// <summary>The world place the drag has moved the entity to, along the dragged axis; snapped to quarter metres.</summary>
    public Vector3 GetMoved(Vector2 pixel, bool snap)
    {
        int index = GetIndex(_dragAxis);
        if (index < 0)
        {
            return _dragOrigin;
        }

        Vector2 seenAxis = _dragSeenAxes[index];
        float seenLength = seenAxis.LengthSquared();
        if (seenLength <= 0)
        {
            return _dragOrigin;
        }

        Vector2 dragged = pixel - _dragStart;
        float metres = Vector2.Dot(dragged, seenAxis) / seenLength * _dragLength;
        if (snap)
        {
            metres = MathF.Round(metres / SnapMetres) * SnapMetres;
        }

        return _dragOrigin + (_dragAxes[index] * metres);
    }

    /// <summary>The world turn the drag along a ring has given the entity; snapped to 15 degrees.</summary>
    public Quaternion GetTurned(Vector2 pixel, bool snap)
    {
        int index = GetIndex(_dragAxis);
        if (index < 0)
        {
            return _dragRotation;
        }

        Vector2 dragged = pixel - _dragStart;
        float radians = Vector2.Dot(dragged, _dragTangent) / HandlePixels;
        if (snap)
        {
            float step = SnapDegrees * (MathF.PI / 180);
            radians = MathF.Round(radians / step) * step;
        }

        Quaternion turn = Quaternion.CreateFromAxisAngle(_dragAxes[index], radians);
        Quaternion turned = Quaternion.Concatenate(_dragRotation, turn);
        return Quaternion.Normalize(turned);
    }

    /// <summary>The scale the drag has given, from the scale at its start: one axis, or all for the middle; snapped to tenths.</summary>
    public Vector3 GetScaled(Vector2 pixel, Vector3 start, bool snap)
    {
        Vector2 dragged = pixel - _dragStart;
        if (_dragAxis == GizmoAxisType.All)
        {
            float factor = 1 + ((dragged.X - dragged.Y) / HandlePixels);
            factor = Snap(factor, snap);
            return start * MathF.Max(factor, 0.01f);
        }

        int index = GetIndex(_dragAxis);
        if (index < 0)
        {
            return start;
        }

        Vector2 seenAxis = _dragSeenAxes[index];
        float seenLength = seenAxis.LengthSquared();
        if (seenLength <= 0)
        {
            return start;
        }

        float grown = 1 + (Vector2.Dot(dragged, seenAxis) / seenLength);
        grown = MathF.Max(Snap(grown, snap), 0.01f);
        Vector3 scaled = start;
        if (index == 0)
        {
            scaled.X = start.X * grown;
        }
        else if (index == 1)
        {
            scaled.Y = start.Y * grown;
        }
        else
        {
            scaled.Z = start.Z * grown;
        }

        return scaled;
    }

    private static float Snap(float factor, bool snap)
    {
        if (!snap)
        {
            return factor;
        }

        return MathF.Round(factor / SnapScale) * SnapScale;
    }

    // The ring about an axis: points at angles that grow by the right hand about it, from the first of its two square axes.
    private bool LayRing(OrbitCamera camera, int width, int height, int axis)
    {
        Vector3 first = GetWorldAxis((axis + 1) % 3);
        Vector3 second = GetWorldAxis((axis + 2) % 3);
        int start = axis * (RingSegments + 1);
        for (int segment = 0; segment <= RingSegments; segment++)
        {
            float angle = segment * (2 * MathF.PI / RingSegments);
            Vector3 offset = (first * MathF.Cos(angle)) + (second * MathF.Sin(angle));
            Vector3 point = _worldOrigin + (offset * _length);
            Vector2 seen;
            if (!camera.TryGetPixel(point, width, height, out seen))
            {
                return false;
            }

            _rings[start + segment] = seen;
        }

        return true;
    }

    private float GetRingDistance(int axis, Vector2 pixel, out int nearest)
    {
        nearest = 0;
        float best = float.MaxValue;
        int start = axis * (RingSegments + 1);
        for (int segment = 0; segment < RingSegments; segment++)
        {
            Vector2 from = _rings[start + segment];
            Vector2 to = _rings[start + segment + 1];
            float distance = GetSegmentDistance(pixel, from, to);
            if (distance < best)
            {
                best = distance;
                nearest = segment;
                if (Vector2.DistanceSquared(pixel, to) < Vector2.DistanceSquared(pixel, from))
                {
                    nearest = segment + 1;
                }
            }
        }

        if (nearest == RingSegments)
        {
            nearest = 0;
        }

        return best;
    }

    private static float GetSegmentDistance(Vector2 point, Vector2 from, Vector2 to)
    {
        Vector2 along = to - from;
        float length = along.LengthSquared();
        if (length <= 0)
        {
            return Vector2.Distance(point, from);
        }

        float t = Math.Clamp(Vector2.Dot(point - from, along) / length, 0, 1);
        Vector2 closest = from + (along * t);
        return Vector2.Distance(point, closest);
    }

    private static Vector3 GetWorldAxis(int axis)
    {
        if (axis == 0)
        {
            return Vector3.UnitX;
        }

        if (axis == 1)
        {
            return Vector3.UnitY;
        }

        return Vector3.UnitZ;
    }

    private static int GetIndex(GizmoAxisType axis)
    {
        if (axis == GizmoAxisType.X)
        {
            return 0;
        }

        if (axis == GizmoAxisType.Y)
        {
            return 1;
        }

        if (axis == GizmoAxisType.Z)
        {
            return 2;
        }

        return -1;
    }
}
