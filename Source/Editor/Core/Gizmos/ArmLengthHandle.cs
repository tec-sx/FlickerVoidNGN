using System;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Overlays;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Editor.Core.Gizmos;

/// <summary>
/// A light blue arrow from a boomed camera toward its arm's origin, longer than the gizmo beside it: dragged along the arm, it gives
/// the arm's length, shorter as the mouse goes toward the origin.
/// </summary>
public sealed class ArmLengthHandle
{
    /// <summary>How long the arrow is on screen, longer than the gizmo's handles.</summary>
    public const float ArrowPixels = TransformGizmo.HandlePixels * 1.5f;

    private const float GrabPixels = 8;
    private const float ArrowShaft = 0.88f;
    private const float ConeRadius = 6;
    private const float LineWidth = OverlayLines.Handle;

    private static readonly Vector4 ArrowColor = new Vector4(0.45f, 0.8f, 1, 1);
    private static readonly Vector4 HoverColor = new Vector4(1, 0.85f, 0.1f, 1);

    private Vector3 _end;
    private Vector3 _toOrigin;
    private float _startLength;
    private float _startAlong;

    /// <summary>Whether the mouse is over the arrow, or drags it.</summary>
    public bool IsHovered { get; private set; }

    public bool IsDragging { get; private set; }

    public float GetArrowLength(EditorCamera camera, Vector3 end, int viewportHeight)
    {
        float unit = camera.WorldUnitsPerPixel(end, viewportHeight);
        return unit * ArrowPixels;
    }

    /// <summary>Finds whether the mouse is over the arrow; while dragging, keeps it.</summary>
    public bool Hover(EditorCamera camera, Vector3 end, Vector3 toOrigin, Vector2 pixel, int width, int height)
    {
        if (!IsDragging)
        {
            IsHovered = IsOver(camera, end, toOrigin, pixel, width, height);
        }

        return IsHovered;
    }

    public void Leave()
    {
        if (!IsDragging)
        {
            IsHovered = false;
        }
    }

    /// <summary>Starts dragging the arrow when the mouse is on it; false when it is not.</summary>
    public bool BeginDrag(EditorCamera camera, Vector3 end, Vector3 toOrigin, float length, Vector2 pixel, int width, int height)
    {
        if (!IsOver(camera, end, toOrigin, pixel, width, height))
        {
            return false;
        }

        Ray ray = camera.GetRay(pixel, width, height);
        float along;
        if (!ray.ClosestOnLine(end, toOrigin, out along))
        {
            return false;
        }

        _end = end;
        _toOrigin = toOrigin;
        _startLength = length;
        _startAlong = along;
        IsDragging = true;
        IsHovered = true;
        return true;
    }

    /// <summary>The arm's length for the mouse where it is: shorter by as far as the mouse went toward the origin, never below 0.</summary>
    public float Drag(EditorCamera camera, Vector2 pixel, int width, int height)
    {
        Ray ray = camera.GetRay(pixel, width, height);
        float along;
        if (!ray.ClosestOnLine(_end, _toOrigin, out along))
        {
            return _startLength;
        }

        float moved = along - _startAlong;
        float length = _startLength - moved;
        return MathF.Max(0, length);
    }

    public void EndDrag()
    {
        IsDragging = false;
    }

    public void Draw(OverlayBuilder overlay, EditorCamera camera, Vector3 end, Vector3 toOrigin, int viewportHeight)
    {
        float length = GetArrowLength(camera, end, viewportHeight);
        Vector3 tip = end + (toOrigin * length);
        Vector3 shaftEnd = end + (toOrigin * (length * ArrowShaft));
        Vector4 color = ArrowColor;
        if (IsHovered)
        {
            color = HoverColor;
        }

        overlay.AddLine(end, shaftEnd, color, LineWidth);
        overlay.AddCone(shaftEnd, tip, ConeRadius, color);
    }

    private bool IsOver(EditorCamera camera, Vector3 end, Vector3 toOrigin, Vector2 pixel, int width, int height)
    {
        float length = GetArrowLength(camera, end, height);
        Vector3 tip = end + (toOrigin * length);
        Vector2 endPixel = camera.Project(end, width, height);
        Vector2 tipPixel = camera.Project(tip, width, height);
        Vector2 along = tipPixel - endPixel;
        float lengthSquared = along.LengthSquared();
        if (lengthSquared <= 0)
        {
            return false;
        }

        // The first fifth stays the camera gizmo's, whose rings meet the arrow there.
        float projected = Vector2.Dot(pixel - endPixel, along) / lengthSquared;
        if (projected < 0.2f || projected > 1)
        {
            return false;
        }

        Vector2 nearest = endPixel + (along * projected);
        float distance = Vector2.Distance(pixel, nearest);
        return distance < GrabPixels;
    }
}
