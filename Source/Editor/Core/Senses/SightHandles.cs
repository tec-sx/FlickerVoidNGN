using System;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Game;
using Straylight.Engine.Services.Mathematics;

namespace Straylight.Editor.Core.Senses;

/// <summary>
/// A selected perceiver over the scene: its cone of sight with the part it sees best in, the ring within which it notices all about
/// it and the dashed ring it hears in, lying on its ground, and three handles that drag how far it sees, how wide and how far it hears.
/// </summary>
public sealed class SightHandles
{
    // Over the ground, not to shimmer in it.
    private const float Lift = 0.04f;
    private const float GrabPixels = 9;
    private const float HandlePixels = 4.5f;
    private const float FocusFill = 0.1f;
    private const float EdgeAlpha = 0.45f;
    private const float DegreesPerSegment = 4;
    private const float MostRange = 200;
    private const float LeastRange = 0.5f;

    private static readonly Vector4 Line = EditorIcons.SelectedColor;
    private static readonly Vector4 Lit = new Vector4(1, 0.85f, 0.1f, 1);
    private static readonly Vector4 Fill = new Vector4(0.12f, 0.1f, 0.08f, 0.9f);
    private static readonly Vector4 Hearing = new Vector4(0.55f, 0.75f, 0.95f, 0.8f);

    private SightHandleType _dragged;

    /// <summary>The handle under the mouse or in hand.</summary>
    public SightHandleType Hovered { get; private set; }

    public bool IsDragging
    {
        get
        {
            return _dragged != SightHandleType.None;
        }
    }

    public void Leave()
    {
        if (!IsDragging)
        {
            Hovered = SightHandleType.None;
        }
    }

    /// <summary>Finds the handle under the mouse; false for none.</summary>
    public bool Hover(in SightShape shape, EditorCamera camera, Vector2 pixel, int width, int height)
    {
        if (IsDragging)
        {
            return true;
        }

        Hovered = SightHandleType.None;
        float nearest = GrabPixels;
        for (SightHandleType type = SightHandleType.Range; type <= SightHandleType.Hearing; type++)
        {
            Vector3 place = GetPlace(in shape, type);
            float distance = Vector2.Distance(camera.Project(place, width, height), pixel);
            if (distance < nearest)
            {
                nearest = distance;
                Hovered = type;
            }
        }

        return Hovered != SightHandleType.None;
    }

    public bool BeginDrag(in SightShape shape, EditorCamera camera, Vector2 pixel, int width, int height)
    {
        if (!Hover(in shape, camera, pixel, width, height))
        {
            return false;
        }

        _dragged = Hovered;
        return true;
    }

    /// <summary>Writes what the handle in hand says with the mouse where it is, as one edit of the perceiver's row.</summary>
    public void Drag(EditorScene scene, SceneEntity entity, in SightShape shape, EditorCamera camera, Vector2 pixel, int width, int height)
    {
        Ray ray = camera.GetRay(pixel, width, height);
        float drop = shape.Place.Y + Lift - ray.Origin.Y;
        if (MathF.Abs(ray.Direction.Y) < 1e-4f || drop / ray.Direction.Y < 0)
        {
            return;
        }

        Vector3 ground = ray.Origin + (ray.Direction * (drop / ray.Direction.Y));
        Vector3 toward = ground - shape.Place;
        toward.Y = 0;
        switch (_dragged)
        {
            case SightHandleType.Range:
                Set(scene, entity, "sightRange", Math.Clamp(Round(toward.Length(), 10), LeastRange, MostRange));
                break;
            case SightHandleType.Hearing:
                Set(scene, entity, "hearingRange", Math.Clamp(Round(toward.Length(), 10), 0, MostRange));
                break;
            case SightHandleType.Angle:
                float away = MathF.Atan2(toward.X, toward.Z) - shape.Heading;
                float half = MathF.Abs(MathF.IEEERemainder(away, MathF.Tau));
                Set(scene, entity, "sightAngle", Math.Clamp(Round(float.RadiansToDegrees(half) * 2, 1), 1, 360));
                break;
        }
    }

    public void EndDrag()
    {
        _dragged = SightHandleType.None;
    }

    public void Draw(OverlayBuilder overlay, in SightShape shape)
    {
        Vector3 lift = new Vector3(0, Lift, 0);
        Vector4 edge = Line;
        edge.W = EdgeAlpha;
        if (shape.FocusAngle > 0)
        {
            DrawWedge(overlay, in shape, shape.FocusAngle);
        }

        if (shape.NearRange > 0)
        {
            overlay.AddCircle(shape.Place + lift, Vector3.UnitY, shape.NearRange, Line, OverlayLines.Thin);
        }

        if (shape.HearingRange > 0)
        {
            overlay.AddCircle(shape.Place + lift, Vector3.UnitY, shape.HearingRange, Hearing, OverlayLines.Thin, true);
        }

        DrawArc(overlay, in shape, shape.SightRange, shape.SightAngle, Line, OverlayLines.Bold);
        if (shape.SightAngle < 360)
        {
            Vector3 left = shape.At(shape.SightRange, shape.SightAngle / 2) + lift;
            Vector3 right = shape.At(shape.SightRange, -shape.SightAngle / 2) + lift;
            overlay.AddLine(shape.Place + lift, left, Line, OverlayLines.Bold);
            overlay.AddLine(shape.Place + lift, right, Line, OverlayLines.Bold);
        }

        overlay.AddLine(shape.Place + lift, shape.Eyes, edge, OverlayLines.Thin);
        overlay.AddDot(shape.Eyes, 3, Line);
        for (SightHandleType type = SightHandleType.Range; type <= SightHandleType.Hearing; type++)
        {
            Vector4 color = Line;
            if (type == SightHandleType.Hearing)
            {
                color = Hearing;
            }

            Vector4 fill = Fill;
            if (type == Hovered)
            {
                color = Lit;
                fill = Lit;
            }

            overlay.AddHandle(GetPlace(in shape, type), HandlePixels, fill, color);
        }
    }

    /// <summary>Where a handle is taken: the middle of the arc, the arc's right end, and the hearing ring behind the back.</summary>
    public static Vector3 GetPlace(in SightShape shape, SightHandleType type)
    {
        Vector3 place = shape.At(shape.SightRange, 0);
        if (type == SightHandleType.Angle)
        {
            place = shape.At(shape.SightRange, -shape.SightAngle / 2);
        }
        else if (type == SightHandleType.Hearing)
        {
            place = shape.At(shape.HearingRange, 180);
        }

        return place + new Vector3(0, Lift, 0);
    }

    /// <summary>What a handle drags is called in an undo step.</summary>
    public string GetStepName(string entity)
    {
        switch (_dragged)
        {
            case SightHandleType.Angle:
                return "Change sight angle of " + entity;
            case SightHandleType.Hearing:
                return "Change hearing of " + entity;
            default:
                return "Change sight of " + entity;
        }
    }

    private static void DrawWedge(OverlayBuilder overlay, in SightShape shape, float angle)
    {
        Vector4 fill = Line;
        fill.W = FocusFill;
        Vector3 lift = new Vector3(0, Lift, 0);
        int segments = Math.Max((int)(angle / DegreesPerSegment), 1);
        Vector3 before = shape.At(shape.SightRange, -angle / 2) + lift;
        for (int i = 1; i <= segments; i++)
        {
            Vector3 next = shape.At(shape.SightRange, (angle * i / segments) - (angle / 2)) + lift;
            overlay.AddTriangle(shape.Place + lift, before, next, fill);
            before = next;
        }

        Vector4 edge = Line;
        edge.W = EdgeAlpha;
        overlay.AddLine(shape.Place + lift, shape.At(shape.SightRange, angle / 2) + lift, edge, OverlayLines.Thin);
        overlay.AddLine(shape.Place + lift, shape.At(shape.SightRange, -angle / 2) + lift, edge, OverlayLines.Thin);
    }

    private static void DrawArc(OverlayBuilder overlay, in SightShape shape, float range, float angle, Vector4 color, float width)
    {
        Vector3 lift = new Vector3(0, Lift, 0);
        int segments = Math.Max((int)(angle / DegreesPerSegment), 1);
        Vector3 before = shape.At(range, -angle / 2) + lift;
        for (int i = 1; i <= segments; i++)
        {
            Vector3 next = shape.At(range, (angle * i / segments) - (angle / 2)) + lift;
            overlay.AddLine(before, next, color, width);
            before = next;
        }
    }

    private static float Round(float value, float steps)
    {
        return MathF.Round(value * steps) / steps;
    }

    private static void Set(EditorScene scene, SceneEntity entity, string key, float value)
    {
        JsonObject? held = scene.GetComponent(entity, SightShape.PerceiverKind) as JsonObject;
        if (held is null)
        {
            return;
        }

        JsonObject row = (JsonObject)held.DeepClone();
        double rounded = Math.Round(value, 3);
        row[key] = rounded;
        scene.SetComponent(entity, SightShape.PerceiverKind, row);
    }
}
