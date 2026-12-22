using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Overlays;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Presentation.Architect.Making;
using Straylight.Extensions.Presentation.Architect.Plans;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Architect;

/// <summary>
/// An opening drawn on its wall, as the old building creator drew it: its outline on both faces (the face the eye sees filled when
/// picked or under the mouse, a window's glass filled), and a door's leaves as they play: each hinge as a green line with its two
/// hinges on it, the way the free edge swings as a green arc with the leaf standing open at its end (a sliding leaf's open place
/// dashed, with an arrow), the handle as a dot where a hand takes it, which a drag moves, and the window in each leaf.
/// </summary>
public sealed class OpeningOverlay
{
    public const int ArcSegments = 20;
    public const float Lifted = 0.02f;
    public const float HandleStep = 0.05f;

    public static readonly Vector4 DoorColor = new Vector4(0.3f, 0.75f, 0.2f, 1);
    public static readonly Vector4 GlassColor = new Vector4(0.35f, 0.55f, 0.75f, 0.9f);
    public static readonly Vector4 GlassFill = new Vector4(0.3f, 0.5f, 0.7f, 0.22f);
    public static readonly Vector4 PickFill = new Vector4(1, 0.45f, 0.05f, 0.3f);
    public static readonly Vector4 HoverFill = new Vector4(1, 0.5f, 0.1f, 0.08f);
    public static readonly Vector4 HandleRing = new Vector4(1, 1, 1, 1);
    public static readonly Vector4 HandleLine = new Vector4(0.02f, 0.015f, 0.01f, 1);

    private readonly List<Vector2> _outline = new List<Vector2>();
    private readonly List<Vector2> _frameOutline = new List<Vector2>();
    private readonly DoorLeaf[] _leaves = new DoorLeaf[2];
    private Vector3[] _loop = new Vector3[64];
    private Vector3[] _farLoop = new Vector3[64];
    private OpeningShape _shape;
    private Matrix4x4 _toWorld = Matrix4x4.Identity;
    private Matrix4x4 _toOpening = Matrix4x4.Identity;
    private float _thickness;
    private PlanDoor? _door;
    private int _count;
    private bool _glass;
    private float _frame;

    /// <summary>The opening's shape as cut, once begun.</summary>
    public OpeningShape Shape
    {
        get { return _shape; }
    }

    /// <summary>
    /// Takes the opening of the look at the place along its wall, under a building placed in the world by the matrix; false when its
    /// wall is gone or has no length.
    /// </summary>
    public bool Begin(BuildingPlan plan, PlanStorey storey, PlanOpening look, int wallId, float along, in Matrix4x4 buildingToWorld)
    {
        PlanWall? wall = storey.FindWall(wallId);
        if (wall is null)
        {
            return false;
        }

        float wallHeight = BuildingPlan.GetHeight(storey, wall);
        _shape = WallMaker.Resolve(look, look.Width, look.Height, look.Corners, wallHeight);
        _shape.Along = along;
        Transform place;
        if (!PlanGeometry.TryGetOpeningPlace(storey, wall, in _shape, out place))
        {
            return false;
        }

        Matrix4x4 turn = Matrix4x4.CreateFromQuaternion(place.Rotation);
        Matrix4x4 move = Matrix4x4.CreateTranslation(place.Position);
        Matrix4x4 toBuilding = turn * move;
        _toWorld = toBuilding * buildingToWorld;
        Matrix4x4 inverse;
        if (Matrix4x4.Invert(_toWorld, out inverse))
        {
            _toOpening = inverse;
        }

        _thickness = plan.GetThickness(wall);
        _door = look.Door;
        _glass = look.Window && look.Glass && look.Door is null;
        _frame = look.Frame;
        _count = 0;
        if (_door is not null)
        {
            Span<DoorLeaf> leaves = new Span<DoorLeaf>(_leaves);
            _count = DoorMaker.GetLeaves(in _shape, _thickness, _door, leaves);
        }

        return true;
    }

    /// <summary>Draws the opening begun, seen from the eye; picked, it is filled and its door shows its open leaves.</summary>
    public void Draw(OverlayBuilder overlay, Vector3 eye, Vector4 color, float width, bool picked, bool hovered, bool handlePicked)
    {
        Vector3 opening = Vector3.Transform(eye, _toOpening);
        float seen = 1;
        if (opening.Z > 0)
        {
            seen = -1;
        }

        float face = (_thickness / 2) + 0.005f;
        OpeningOutline.Write(in _shape, _outline);
        int count = _outline.Count;
        if (_loop.Length < count)
        {
            _loop = new Vector3[count * 2];
            _farLoop = new Vector3[count * 2];
        }

        for (int i = 0; i < count; i++)
        {
            Vector2 point = _outline[i];
            _loop[i] = ToWorld(DoorMaker.At(point.X, point.Y, seen * face));
            _farLoop[i] = ToWorld(DoorMaker.At(point.X, point.Y, -seen * face));
        }

        ReadOnlySpan<Vector3> near = new ReadOnlySpan<Vector3>(_loop, 0, count);
        ReadOnlySpan<Vector3> far = new ReadOnlySpan<Vector3>(_farLoop, 0, count);
        if (picked)
        {
            overlay.AddFill(near, PickFill);
        }
        else if (hovered)
        {
            overlay.AddFill(near, HoverFill);
        }

        if (_glass)
        {
            overlay.AddFill(near, GlassFill);
        }

        Vector4 farColor = new Vector4(color.X, color.Y, color.Z, color.W * 0.5f);
        overlay.AddLoop(far, farColor, 1);
        overlay.AddLoop(near, color, width);
        DrawFrame(overlay, color, seen);
        if (_door is not null)
        {
            DrawDoor(overlay, _door, seen, picked, handlePicked);
        }
    }

    // The frame's outer edge on the face seen, as the building makes it: the outline grown by the frame's width, its foot on the floor.
    private void DrawFrame(OverlayBuilder overlay, Vector4 color, float seen)
    {
        if (_frame <= 0.001f)
        {
            return;
        }

        OpeningOutline.Grow(_outline, _frame, _frameOutline);
        bool onFloor = _shape.Bottom <= 0.001f;
        float face = (_thickness / 2) + DoorMaker.FrameStandOut;
        int count = _frameOutline.Count;
        if (_farLoop.Length < count)
        {
            _farLoop = new Vector3[count * 2];
        }

        for (int i = 0; i < count; i++)
        {
            Vector2 point = _frameOutline[i];
            float up = point.Y;
            if (onFloor && up < 0)
            {
                up = 0;
            }

            _farLoop[i] = ToWorld(DoorMaker.At(point.X, up, seen * face));
        }

        Vector4 frameColor = new Vector4(color.X, color.Y, color.Z, color.W * 0.8f);
        ReadOnlySpan<Vector3> edge = new ReadOnlySpan<Vector3>(_farLoop, 0, count);
        overlay.AddLoop(edge, frameColor, 1);
    }

    /// <summary>The leaf whose handle is within the reach of the pixel, or -1.</summary>
    public int FindHandle(EditorCamera camera, Vector2 pixel, int width, int height, float reach)
    {
        for (int i = 0; i < _count; i++)
        {
            Vector3 grip = ToWorld(_leaves[i].Handle);
            Vector2 seen = camera.Project(grip, width, height);
            if (Vector2.Distance(seen, pixel) <= reach)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// Moves the door's handle to where the ray meets the opening's wall, as the old creator's drag did: in from the first leaf's free
    /// edge and up from the door's foot (up from the free edge for a leaf hinged at the top or sliding up); false when the ray misses.
    /// </summary>
    public bool DragHandle(PlanDoor door, Ray worldRay, bool snap)
    {
        if (_count == 0)
        {
            return false;
        }

        Vector3 origin = Vector3.Transform(worldRay.Origin, _toOpening);
        Vector3 along = Vector3.TransformNormal(worldRay.Direction, _toOpening);
        if (MathF.Abs(along.Z) < 1e-6f)
        {
            return false;
        }

        float distance = -origin.Z / along.Z;
        if (distance < 0)
        {
            return false;
        }

        Vector3 met = origin + (along * distance);
        DoorLeaf leaf = _leaves[0];
        bool upward = (leaf.Slides && leaf.Axis.Y > 0.5f) || (!leaf.Slides && MathF.Abs(leaf.Axis.X) > 0.5f);
        if (upward)
        {
            float inset = Math.Clamp(met.Y - leaf.Free.Y, 0, leaf.Top - leaf.Bottom);
            door.HandleInset = Snap(inset, snap);
            return true;
        }

        float middle = (leaf.Low + leaf.High) / 2;
        float inward = MathF.Sign(middle - leaf.Free.X);
        float reach = leaf.High - leaf.Low;
        float into = Math.Clamp((met.X - leaf.Free.X) * inward, 0, reach);
        float height = Math.Clamp(met.Y, 0, _shape.Top - _shape.Bottom);
        door.HandleInset = Snap(into, snap);
        door.HandleHeight = Snap(height, snap);
        return true;
    }

    private void DrawDoor(OverlayBuilder overlay, PlanDoor door, float seen, bool picked, bool handlePicked)
    {
        float width = 1.5f;
        Vector4 green = new Vector4(DoorColor.X, DoorColor.Y, DoorColor.Z, 0.6f);
        if (picked)
        {
            width = 2.5f;
            green = DoorColor;
        }

        Vector4 faint = new Vector4(green.X, green.Y, green.Z, 0.5f);
        float height = _shape.Top - _shape.Bottom;
        for (int i = 0; i < _count; i++)
        {
            DoorLeaf leaf = _leaves[i];
            if (leaf.Slides)
            {
                DrawSlide(overlay, in leaf, green, faint, width, picked);
            }
            else
            {
                DrawSwing(overlay, in leaf, height, green, faint, width, picked);
            }

            // The handle is the accent's ball where a hand takes the leaf, ringed white while it is the one picked.
            Vector3 grip = ToWorld(leaf.Handle);
            if (handlePicked)
            {
                overlay.AddDot(grip, 7.5f, HandleRing);
                overlay.AddDot(grip, 5.5f, ArchitectMode.SelectedColor);
            }
            else
            {
                overlay.AddDot(grip, 5.5f, HandleLine);
                overlay.AddDot(grip, 4.5f, ArchitectMode.SelectedColor);
            }

            if (leaf.HasWindow)
            {
                DrawLeafWindow(overlay, in leaf, door, seen, width);
            }
        }
    }

    // A swinging leaf: its hinge line with two hinges on it, the arc its free edge runs and the leaf standing open at its end.
    private void DrawSwing(OverlayBuilder overlay, in DoorLeaf leaf, float height, Vector4 green, Vector4 faint, float width, bool picked)
    {
        bool upright = MathF.Abs(leaf.Axis.Y) > 0.5f;
        Vector3 hingeFrom = leaf.Pivot;
        Vector3 hingeTo = leaf.Pivot + new Vector3(0, height, 0);
        Vector3 lift = new Vector3(0, Lifted, 0);
        if (!upright)
        {
            hingeFrom = new Vector3(leaf.Low, leaf.Pivot.Y, leaf.Pivot.Z);
            hingeTo = new Vector3(leaf.High, leaf.Pivot.Y, leaf.Pivot.Z);
            lift = Vector3.Zero;
        }

        overlay.AddLine(ToWorld(hingeFrom), ToWorld(hingeTo), green, width);
        overlay.AddDot(ToWorld(Vector3.Lerp(hingeFrom, hingeTo, 0.12f)), 2.5f, green);
        overlay.AddDot(ToWorld(Vector3.Lerp(hingeFrom, hingeTo, 0.88f)), 2.5f, green);
        Vector3 reach = leaf.Free - leaf.Pivot;
        Vector3 previous = leaf.Pivot + reach + lift;
        Vector3 open = previous;
        for (int step = 1; step <= ArcSegments; step++)
        {
            float angle = leaf.Open * step / ArcSegments;
            Quaternion turned = Quaternion.CreateFromAxisAngle(leaf.Axis, angle);
            open = leaf.Pivot + Vector3.Transform(reach, turned) + lift;
            overlay.AddLine(ToWorld(previous), ToWorld(open), green, width);
            previous = open;
        }

        overlay.AddDashedLine(ToWorld(leaf.Pivot + lift), ToWorld(open), green, 1);
        if (!picked)
        {
            return;
        }

        Quaternion full = Quaternion.CreateFromAxisAngle(leaf.Axis, leaf.Open);
        if (upright)
        {
            Vector3 up = new Vector3(0, height, 0);
            overlay.AddDashedLine(ToWorld(open), ToWorld(open + up), faint, 1);
            overlay.AddDashedLine(ToWorld(leaf.Pivot + up), ToWorld(open + up), faint, 1);
            return;
        }

        // A leaf hung from its top shows its lower corners swung open.
        Vector3 lowCorner = new Vector3(leaf.Low, leaf.Free.Y, leaf.Free.Z) - leaf.Pivot;
        Vector3 highCorner = new Vector3(leaf.High, leaf.Free.Y, leaf.Free.Z) - leaf.Pivot;
        Vector3 lowOpen = leaf.Pivot + Vector3.Transform(lowCorner, full);
        Vector3 highOpen = leaf.Pivot + Vector3.Transform(highCorner, full);
        overlay.AddDashedLine(ToWorld(lowOpen), ToWorld(highOpen), faint, 1);
        overlay.AddDashedLine(ToWorld(hingeFrom), ToWorld(lowOpen), faint, 1);
        overlay.AddDashedLine(ToWorld(hingeTo), ToWorld(highOpen), faint, 1);
    }

    // A sliding leaf: its outline where it stands open, dashed, and an arrow the way it slides.
    private void DrawSlide(OverlayBuilder overlay, in DoorLeaf leaf, Vector4 green, Vector4 faint, float width, bool picked)
    {
        Vector3 move = leaf.Axis * leaf.Open;
        float face = leaf.Far;
        if (face < 0)
        {
            face = leaf.Near;
        }

        Vector3 a = DoorMaker.At(leaf.Low, leaf.Bottom, face) + move;
        Vector3 b = DoorMaker.At(leaf.High, leaf.Bottom, face) + move;
        Vector3 c = DoorMaker.At(leaf.High, leaf.Top, face) + move;
        Vector3 d = DoorMaker.At(leaf.Low, leaf.Top, face) + move;
        Vector4 outline = faint;
        if (picked)
        {
            outline = green;
        }

        overlay.AddDashedLine(ToWorld(a), ToWorld(b), outline, 1);
        overlay.AddDashedLine(ToWorld(b), ToWorld(c), outline, 1);
        overlay.AddDashedLine(ToWorld(c), ToWorld(d), outline, 1);
        overlay.AddDashedLine(ToWorld(d), ToWorld(a), outline, 1);
        Vector3 from = DoorMaker.At((leaf.Low + leaf.High) / 2, (leaf.Bottom + leaf.Top) / 2, face);
        Vector3 to = from + (move * 0.8f);
        Vector3 neck = Vector3.Lerp(from, to, 0.8f);
        Vector3 worldNeck = ToWorld(neck);
        overlay.AddLine(ToWorld(from), worldNeck, green, width);
        overlay.AddCone(worldNeck, ToWorld(to), 5, green);
    }

    // The window in a leaf, on the face of the leaf the eye sees, its glass filled.
    private void DrawLeafWindow(OverlayBuilder overlay, in DoorLeaf leaf, PlanDoor door, float seen, float width)
    {
        float face = Math.Max(leaf.Near, leaf.Far) + 0.005f;
        if (seen < 0)
        {
            face = Math.Min(leaf.Near, leaf.Far) - 0.005f;
        }

        Span<Vector3> loop = stackalloc Vector3[4];
        loop[0] = ToWorld(DoorMaker.At(leaf.WindowLow, leaf.WindowBottom, face));
        loop[1] = ToWorld(DoorMaker.At(leaf.WindowHigh, leaf.WindowBottom, face));
        loop[2] = ToWorld(DoorMaker.At(leaf.WindowHigh, leaf.WindowTop, face));
        loop[3] = ToWorld(DoorMaker.At(leaf.WindowLow, leaf.WindowTop, face));
        ReadOnlySpan<Vector3> shown = loop;
        if (door.Glass)
        {
            overlay.AddFill(shown, GlassFill);
        }

        overlay.AddLoop(shown, GlassColor, width);
    }

    private Vector3 ToWorld(Vector3 opening)
    {
        return Vector3.Transform(opening, _toWorld);
    }

    private static float Snap(float value, bool snap)
    {
        if (!snap)
        {
            return value;
        }

        return MathF.Round(value / HandleStep) * HandleStep;
    }
}
