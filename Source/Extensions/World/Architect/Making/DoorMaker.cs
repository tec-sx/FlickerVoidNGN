using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Architect.Plans;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Extensions.Architect.Making;

/// <summary>
/// Makes what stands in an opening, with no Booleans: a door's leaves (each in the space of its
/// pivot, the window in it left open by building the leaf round it, a pane of glass in that window), the frame round the hole (a band
/// along each edge but the foot, standing a little out of both faces), and a window's sash, sill and pane. Everything is in the opening's space, as
/// <see cref="DoorLeaf"/> tells.
/// </summary>
public sealed class DoorMaker
{
    /// <summary>How far a frame stands out of each face of its wall.</summary>
    public const float FrameStandOut = 0.03f;

    /// <summary>How far a frame reaches into the hole, so that it covers the wall's cut and no face of the two is in one place.</summary>
    public const float FrameLip = 0.01f;

    /// <summary>How thick a pane of glass is.</summary>
    public const float GlassThickness = 0.01f;

    /// <summary>The leaf kept round a window in it.</summary>
    public const float LeafRim = 0.06f;

    /// <summary>The gap between a sliding leaf and the face it slides over.</summary>
    public const float SlideGap = 0.005f;

    private const float PaneSize = 0.8f;
    private const float SashWidth = 0.05f;
    private const float SashDepth = 0.05f;
    private const float BarWidth = 0.035f;
    private const float SillThickness = 0.05f;
    private const float SillEar = 0.03f;
    private const float Degrees = MathF.PI / 180;
    private const float Smallest = 0.02f;

    private readonly ShellBuilder _shells = new ShellBuilder();
    private readonly List<Vector2> _outline = new List<Vector2>();
    private readonly List<Vector2> _piece = new List<Vector2>();
    private readonly List<Vector2> _spare = new List<Vector2>();
    private readonly List<Vector2> _grown = new List<Vector2>();
    private readonly List<Vector2> _inner = new List<Vector2>();
    private readonly Vector3[] _loop = new Vector3[4 * (CornerOutline.Segments + 2)];

    /// <summary>The leaves of the door in the opening, one or two; how many were written.</summary>
    public static int GetLeaves(in OpeningShape shape, float wallThickness, PlanDoor door, Span<DoorLeaf> leaves)
    {
        float height = shape.Top - shape.Bottom;
        float margin = Math.Clamp(door.Margin, 0, Math.Min(shape.Width, height) / 4);
        float thickness = Math.Clamp(door.Thickness, 0.01f, Math.Max(wallThickness, 0.01f));
        float face = wallThickness / 2;
        float foot = margin;
        if (shape.Bottom <= 0.001f)
        {
            foot = Math.Min(margin, 0.01f);
        }

        if (door.Motion == DoorMotionType.Slide)
        {
            return GetSlidingLeaves(shape, door, face, thickness, margin, foot, height, leaves);
        }

        float near = face - thickness;
        float far = face;
        Vector3 swing = Out();
        if (!door.Outward)
        {
            swing = -Out();
            near = -face;
            far = -face + thickness;
        }

        float swingFace = near;
        if (door.Outward)
        {
            swingFace = far;
        }

        float half = (shape.Width / 2) - margin;
        float top = height - margin;
        if (door.Hinge == DoorHingeType.Top)
        {
            DoorLeaf hung = new DoorLeaf();
            hung.Pivot = At(0, top, swingFace);
            Vector3 reach = new Vector3(0, foot - top, 0);
            hung.Axis = TurnToward(Vector3.UnitX, reach, swing);
            hung.Open = door.Angle * Degrees;
            hung.Low = -half;
            hung.High = half;
            hung.Bottom = foot;
            hung.Top = top;
            hung.Near = near;
            hung.Far = far;
            float up = foot + Math.Clamp(door.HandleInset, 0, top - foot);
            hung.Handle = At(0, up, (near + far) / 2);
            hung.Free = At(0, foot, swingFace);
            FindWindow(door, ref hung);
            leaves[0] = hung;
            return 1;
        }

        // Facing the door from the side it swings to, the hinge is on that person's left or right.
        Vector3 right = Vector3.Normalize(Vector3.Cross(-swing, Vector3.UnitY));
        Vector3 hingeSide = right;
        if (door.Hinge == DoorHingeType.Left)
        {
            hingeSide = -right;
        }

        float side = 1;
        if (hingeSide.X < 0)
        {
            side = -1;
        }

        if (!door.HasTwoLeaves)
        {
            leaves[0] = MakeSwinging(door, side * half, -side * half, foot, top, near, far, swingFace, swing);
            return 1;
        }

        float meet = margin / 2;
        leaves[0] = MakeSwinging(door, side * half, side * meet, foot, top, near, far, swingFace, swing);
        leaves[1] = MakeSwinging(door, -side * half, -side * meet, foot, top, near, far, swingFace, swing);
        return 2;
    }

    /// <summary>The way out of the wall's outer side, in the opening's space.</summary>
    public static Vector3 Out()
    {
        return -Vector3.UnitZ;
    }

    /// <summary>A point of the opening's space: along the wall, up from the foot, and out of the wall's centre line.</summary>
    public static Vector3 At(float along, float up, float outward)
    {
        return new Vector3(along, up, -outward);
    }

    /// <summary>The leaf's solid in the space of its pivot, open where its window is; null when it is too small to make.</summary>
    public Solid? MakeLeaf(in OpeningShape shape, PlanDoor door, in DoorLeaf leaf)
    {
        _shells.Clear();
        WriteLeafOutline(in shape, door, in leaf);
        if (!leaf.HasWindow)
        {
            AddPiece(leaf.Low, leaf.High, leaf.Bottom, leaf.Top, leaf.Near, leaf.Far, leaf.Pivot);
            return _shells.Build();
        }

        AddPiece(leaf.Low, leaf.High, leaf.Bottom, leaf.WindowBottom, leaf.Near, leaf.Far, leaf.Pivot);
        AddPiece(leaf.Low, leaf.WindowLow, leaf.WindowBottom, leaf.WindowTop, leaf.Near, leaf.Far, leaf.Pivot);
        AddPiece(leaf.WindowHigh, leaf.High, leaf.WindowBottom, leaf.WindowTop, leaf.Near, leaf.Far, leaf.Pivot);
        AddPiece(leaf.Low, leaf.High, leaf.WindowTop, leaf.Top, leaf.Near, leaf.Far, leaf.Pivot);
        return _shells.Build();
    }

    /// <summary>The pane of glass in the leaf's window, in the space of its pivot; null when it has no window or no glass.</summary>
    public Solid? MakeLeafGlass(PlanDoor door, in DoorLeaf leaf)
    {
        if (!leaf.HasWindow || !door.Glass)
        {
            return null;
        }

        _shells.Clear();
        float middle = (leaf.Near + leaf.Far) / 2;
        _outline.Clear();
        _outline.Add(new Vector2(leaf.WindowLow, leaf.WindowBottom));
        _outline.Add(new Vector2(leaf.WindowHigh, leaf.WindowBottom));
        _outline.Add(new Vector2(leaf.WindowHigh, leaf.WindowTop));
        _outline.Add(new Vector2(leaf.WindowLow, leaf.WindowTop));
        AddPrism(_outline, middle - (GlassThickness / 2), middle + (GlassThickness / 2), leaf.Pivot);
        return _shells.Build();
    }

    /// <summary>The frame round the hole, in the opening's space: a band of the width along each edge but those of a foot on the floor.</summary>
    public Solid? MakeFrame(in OpeningShape shape, float width, float wallThickness, bool window)
    {
        if (width <= 0.001f)
        {
            return null;
        }

        _shells.Clear();
        OpeningOutline.Write(in shape, _outline);
        OpeningOutline.Grow(_outline, width, _grown);
        OpeningOutline.Grow(_outline, -FrameLip, _inner);
        float reach = (wallThickness / 2) + FrameStandOut;
        bool onFloor = shape.Bottom <= 0.001f;
        AddBands(_inner, _grown, -reach, reach, onFloor);
        if (window)
        {
            AddSash(shape.Width, shape.Top - shape.Bottom);
            if (!onFloor)
            {
                AddSill((shape.Width / 2) + width, reach);
            }
        }

        return _shells.Build();
    }

    /// <summary>A window's pane of glass, in the middle of its wall, in the opening's space.</summary>
    public Solid? MakePane(in OpeningShape shape)
    {
        _shells.Clear();
        OpeningOutline.Write(in shape, _outline);
        AddPrism(_outline, -GlassThickness / 2, GlassThickness / 2, Vector3.Zero);
        return _shells.Build();
    }

    private static int GetSlidingLeaves(in OpeningShape shape, PlanDoor door, float face, float thickness, float margin, float foot, float height, Span<DoorLeaf> leaves)
    {
        // A sliding leaf lies over the face it slides on, a little larger than the hole.
        float near = face + SlideGap;
        float far = near + thickness;
        Vector3 onSide = Out();
        if (!door.Outward)
        {
            far = -face - SlideGap;
            near = far - thickness;
            onSide = -Out();
        }

        float half = (shape.Width / 2) + margin;
        float top = height + margin;
        float middle = (near + far) / 2;
        if (door.Slide == DoorSlideType.Up)
        {
            DoorLeaf lifted = new DoorLeaf();
            lifted.Slides = true;
            lifted.Pivot = At(0, foot, middle);
            lifted.Axis = Vector3.UnitY;
            lifted.Open = top - foot;
            lifted.Low = -half;
            lifted.High = half;
            lifted.Bottom = foot;
            lifted.Top = top;
            lifted.Near = near;
            lifted.Far = far;
            float up = foot + Math.Clamp(door.HandleInset, 0, top - foot);
            lifted.Handle = At(0, up, middle);
            lifted.Free = At(0, foot, middle);
            FindWindow(door, ref lifted);
            leaves[0] = lifted;
            return 1;
        }

        // Facing the leaf from the side it slides on, it goes to that person's left or right.
        Vector3 right = Vector3.Normalize(Vector3.Cross(-onSide, Vector3.UnitY));
        Vector3 way = right;
        if (door.Slide == DoorSlideType.Left)
        {
            way = -right;
        }

        float sign = 1;
        if (way.X < 0)
        {
            sign = -1;
        }

        if (!door.HasTwoLeaves)
        {
            leaves[0] = MakeSliding(door, -half, half, sign, foot, top, near, far);
            return 1;
        }

        leaves[0] = MakeSliding(door, -half, 0, -1, foot, top, near, far);
        leaves[1] = MakeSliding(door, 0, half, 1, foot, top, near, far);
        return 2;
    }

    private static DoorLeaf MakeSliding(PlanDoor door, float low, float high, float sign, float foot, float top, float near, float far)
    {
        DoorLeaf leaf = new DoorLeaf();
        leaf.Slides = true;
        float middle = (near + far) / 2;
        leaf.Pivot = At((low + high) / 2, foot, middle);
        leaf.Axis = new Vector3(sign, 0, 0);
        leaf.Open = high - low;
        leaf.Low = low;
        leaf.High = high;
        leaf.Bottom = foot;
        leaf.Top = top;
        leaf.Near = near;
        leaf.Far = far;

        // The handle is in from the edge that trails as it opens, where a hand pulls it back.
        float trailing = low;
        if (sign < 0)
        {
            trailing = high;
        }

        float inward = -sign;
        float inset = Math.Clamp(door.HandleInset, 0, high - low);
        float along = trailing - (inward * inset);
        float up = Math.Clamp(door.HandleHeight, foot, top);
        leaf.Handle = At(along, up, middle);
        leaf.Free = At(trailing, foot, middle);
        FindWindow(door, ref leaf);
        return leaf;
    }

    private static DoorLeaf MakeSwinging(PlanDoor door, float hinge, float free, float foot, float top, float near, float far, float swingFace, Vector3 swing)
    {
        DoorLeaf leaf = new DoorLeaf();
        leaf.Pivot = At(hinge, 0, swingFace);
        Vector3 reach = new Vector3(free - hinge, 0, 0);
        leaf.Axis = TurnToward(Vector3.UnitY, reach, swing);
        leaf.Open = door.Angle * Degrees;
        leaf.Low = Math.Min(hinge, free);
        leaf.High = Math.Max(hinge, free);
        leaf.Bottom = foot;
        leaf.Top = top;
        leaf.Near = near;
        leaf.Far = far;
        float inward = MathF.Sign(hinge - free);
        float inset = Math.Clamp(door.HandleInset, 0, MathF.Abs(free - hinge));
        float along = free + (inward * inset);
        float up = Math.Clamp(door.HandleHeight, foot, top);
        leaf.Handle = At(along, up, (near + far) / 2);
        leaf.Free = At(free, foot, swingFace);
        FindWindow(door, ref leaf);
        return leaf;
    }

    // The axis, this way or the other, about which a positive turn moves the leaf's free edge toward the side it swings to.
    private static Vector3 TurnToward(Vector3 axis, Vector3 reach, Vector3 swing)
    {
        Vector3 turn = Vector3.Cross(axis, reach);
        if (Vector3.Dot(turn, swing) >= 0)
        {
            return axis;
        }

        return -axis;
    }

    // The window in a leaf: centred across it, held inside it with a rim of the leaf round it; none when the leaf is too small.
    private static void FindWindow(PlanDoor door, ref DoorLeaf leaf)
    {
        leaf.HasWindow = false;
        if (door.WindowWidth <= 0)
        {
            return;
        }

        float width = Math.Min(door.WindowWidth, leaf.High - leaf.Low - (2 * LeafRim));
        float bottom = Math.Max(door.WindowFrom, leaf.Bottom + LeafRim);
        float top = Math.Min(door.WindowFrom + door.WindowHeight, leaf.Top - LeafRim);
        if (width < Smallest || top - bottom < Smallest)
        {
            return;
        }

        float middle = (leaf.Low + leaf.High) / 2;
        leaf.HasWindow = true;
        leaf.WindowLow = middle - (width / 2);
        leaf.WindowHigh = middle + (width / 2);
        leaf.WindowBottom = bottom;
        leaf.WindowTop = top;
    }

    // The outline a leaf is cut from: a swinging leaf follows the hole's corners, a margin inside it; a sliding one is its box.
    private void WriteLeafOutline(in OpeningShape shape, PlanDoor door, in DoorLeaf leaf)
    {
        if (door.Motion == DoorMotionType.Slide)
        {
            OpeningShape square = new OpeningShape();
            OpeningOutline.Write(leaf.Low, leaf.High, leaf.Bottom, leaf.Top, in square, _outline);
            return;
        }

        float margin = (shape.Width / 2) - Math.Max(MathF.Abs(leaf.Low), MathF.Abs(leaf.High));
        OpeningShape inset = shape;
        for (int i = 0; i < PlanOpening.CornerCount; i++)
        {
            OpeningCorner corner = inset.GetCorner(i);
            corner.Across = Math.Max(corner.Across - margin, 0);
            corner.Up = Math.Max(corner.Up - margin, 0);
            inset.SetCorner(i, corner);
        }

        float half = (shape.Width / 2) - margin;
        OpeningOutline.Write(-half, half, leaf.Bottom, leaf.Top, in inset, _outline);
    }

    // The part of the leaf's outline inside a box, made across the leaf's depth.
    private void AddPiece(float left, float right, float bottom, float top, float near, float far, Vector3 pivot)
    {
        if (right - left < 1e-4f || top - bottom < 1e-4f)
        {
            return;
        }

        OpeningOutline.Clip(_outline, left, right, bottom, top, _piece, _spare);
        AddPrism(_piece, near, far, pivot);
    }

    // The polygon across the wall made from one depth out of its centre line to another, moved so the pivot is at the origin.
    private void AddPrism(List<Vector2> polygon, float near, float far, Vector3 pivot)
    {
        int count = polygon.Count;
        if (count < 3 || count > _loop.Length || MathF.Abs(OpeningOutline.GetArea(polygon)) < 1e-6f)
        {
            return;
        }

        for (int i = 0; i < count; i++)
        {
            Vector2 point = polygon[i];
            _loop[i] = At(point.X, point.Y, near) - pivot;
        }

        ReadOnlySpan<Vector3> loop = new ReadOnlySpan<Vector3>(_loop, 0, count);
        Vector3 depth = At(0, 0, far) - At(0, 0, near);
        _shells.AddPrism(loop, depth);
    }

    // A frame's band at a foot on the floor stops at the floor.
    // A band between two outlines of as many points, edge by edge, without the edges of one that stands on the floor.
    private void AddBands(List<Vector2> inner, List<Vector2> outer, float near, float far, bool onFloor)
    {
        for (int i = 0; i < inner.Count; i++)
        {
            int next = (i + 1) % inner.Count;
            if (onFloor && _outline[i].Y <= 0.001f && _outline[next].Y <= 0.001f)
            {
                continue;
            }

            _piece.Clear();
            _piece.Add(inner[i]);
            _piece.Add(inner[next]);
            _piece.Add(outer[next]);
            _piece.Add(outer[i]);
            if (onFloor)
            {
                ClampToFloor(_piece);
            }

            AddPrism(_piece, near, far, Vector3.Zero);
        }
    }

    // The rim a window's glass sits in, and the bars that part it so that no pane is wider or taller than one is made.
    private void AddSash(float width, float height)
    {
        OpeningOutline.Grow(_outline, -SashWidth, _grown);
        AddBands(_outline, _grown, -SashDepth / 2, SashDepth / 2, false);
        int across = (int)MathF.Ceiling(width / PaneSize);
        int up = (int)MathF.Ceiling(height / PaneSize);
        float half = BarWidth / 2;
        for (int i = 1; i < across; i++)
        {
            float at = (width * i / across) - (width / 2);
            AddBlock(at - half, at + half, 0, height, -half, half);
        }

        for (int i = 1; i < up; i++)
        {
            float at = height * i / up;
            AddBlock(-width / 2, width / 2, at - half, at + half, -half, half);
        }
    }

    // The board under a window, a little out of both faces, the outer side's further.
    private void AddSill(float half, float reach)
    {
        float side = half + SillEar;
        AddBlock(-side, side, -SillThickness, FrameLip * 2, -reach - SillEar, reach + (SillEar * 2));
    }

    private void AddBlock(float left, float right, float bottom, float top, float near, float far)
    {
        _piece.Clear();
        _piece.Add(new Vector2(left, bottom));
        _piece.Add(new Vector2(right, bottom));
        _piece.Add(new Vector2(right, top));
        _piece.Add(new Vector2(left, top));
        AddPrism(_piece, near, far, Vector3.Zero);
    }

    private static void ClampToFloor(List<Vector2> piece)
    {
        for (int i = 0; i < piece.Count; i++)
        {
            Vector2 point = piece[i];
            if (point.Y < FrameLip * 1.5f)
            {
                piece[i] = new Vector2(point.X, 0);
            }
        }
    }
}
