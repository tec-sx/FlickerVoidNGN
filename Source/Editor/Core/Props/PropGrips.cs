using System;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Overlays;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Props.Files;

namespace Straylight.Editor.Core.Props;

/// <summary>
/// What of a prop is taken hold of in the view beside the arrows: the sides of the part being sized, the edge a door hangs by and how
/// far it opens, how far a drawer comes out, how far a light reaches. Finds them, moves them and draws them.
/// </summary>
public sealed class PropGrips
{
    private const float Near = 12;
    private const float DotSize = 5;
    private const float Snaps = 8;
    private const int ArcSteps = 24;
    private const int Sides = 6;
    private const float DegreeStep = 5;
    private const float LeastDegrees = 10;
    private const float MostDegrees = 180;

    private static readonly Vector4 Chosen = EditorIcons.SelectedColor;
    private static readonly Vector4 Lit = new Vector4(1, 0.9f, 0.5f, 1);
    private static readonly Vector4 Faint = new Vector4(1, 0.55f, 0.1f, 0.14f);
    private static readonly Vector4 Shape = new Vector4(1, 0.93f, 0.8f, 0.55f);

    private readonly IPropEditing _editing;
    private readonly EditorCamera _camera;
    private PropGripType _held;
    private PropGripType _hovered;
    private int _side;
    private float _grip;

    public PropGrips(IPropEditing editing, EditorCamera camera)
    {
        _editing = editing;
        _camera = camera;
    }

    /// <summary>Whether the sides of the part chosen can be taken.</summary>
    public bool ShowsSides { get; set; }

    public PropGripType Held
    {
        get { return _held; }
    }

    public bool Press(Vector2 pixel, int width, int height)
    {
        Hover(pixel, width, height);
        _held = _hovered;
        if (_held == PropGripType.Side)
        {
            // The side stays under the mouse where it was taken.
            Ray ray = _camera.GetRay(pixel, width, height);
            Vector3 at = GetSide(_side);
            Vector3 way = GetSideWay(_side);
            float along;
            _grip = 0;
            if (ray.ClosestOnLine(at, way, out along))
            {
                _grip = along;
            }
        }

        return _held != PropGripType.None;
    }

    public void Hover(Vector2 pixel, int width, int height)
    {
        _hovered = PropGripType.None;
        float least = Near;
        PropFile file = _editing.File;
        int part = _editing.ChosenPart;
        int helper = _editing.ChosenHelper;
        if (helper >= 0 && file.Helpers[helper].Type == PropHelperType.Light)
        {
            Vector3 reach = GetReach(in file.Helpers[helper]);
            Take(PropGripType.Reach, reach, pixel, width, height, ref least);
        }

        if (part < 0)
        {
            return;
        }

        if (file.Parts[part].Joint.Type != PropJointType.None)
        {
            Vector3 opening = GetOpening(file, part);
            Take(PropGripType.Opening, opening, pixel, width, height, ref least);
        }

        if (file.Parts[part].Joint.Type == PropJointType.Hinge)
        {
            Take(PropGripType.Hinge, file.Parts[part].Joint.Point, pixel, width, height, ref least);
        }

        for (int i = 0; i < Sides && ShowsSides; i++)
        {
            float before = least;
            Vector3 side = GetSide(i);
            Take(PropGripType.Side, side, pixel, width, height, ref least);
            if (least < before)
            {
                _side = i;
            }
        }
    }

    /// <summary>Moves what is held to the mouse; true when the file was changed.</summary>
    public bool Move(Vector2 pixel, int width, int height)
    {
        Ray ray = _camera.GetRay(pixel, width, height);
        PropFile file = _editing.File;
        int part = _editing.ChosenPart;
        if (_held == PropGripType.Reach)
        {
            return MoveReach(ref file.Helpers[_editing.ChosenHelper], in ray);
        }

        if (_held == PropGripType.Side)
        {
            return MoveSide(file, part, in ray, height);
        }

        if (_held == PropGripType.Hinge)
        {
            return MoveHinge(file, part, in ray);
        }

        return _held == PropGripType.Opening && MoveOpening(file, part, in ray);
    }

    public void Release()
    {
        _held = PropGripType.None;
    }

    public void Leave()
    {
        _hovered = PropGripType.None;
    }

    public void Draw(OverlayBuilder overlay)
    {
        PropFile file = _editing.File;
        int helper = _editing.ChosenHelper;
        int part = _editing.ChosenPart;
        for (int i = 0; i < file.Helpers.Length; i++)
        {
            DrawHelper(overlay, in file.Helpers[i], i == helper);
        }

        if (part < 0 || part >= file.Parts.Length)
        {
            return;
        }

        ref readonly PropPart chosen = ref file.Parts[part];
        Bounds box = chosen.Shape.GetBounds();
        overlay.AddBox(box.Min, box.Max, chosen.Place, Chosen, 1.5f);
        for (int i = 0; i < Sides && ShowsSides; i++)
        {
            Vector4 color = Chosen;
            if (_side == i && (_hovered == PropGripType.Side || _held == PropGripType.Side))
            {
                color = Lit;
            }

            Vector3 side = GetSide(i);
            overlay.AddDot(side, DotSize, color);
        }

        if (chosen.Joint.Type == PropJointType.Hinge)
        {
            DrawHinge(overlay, file, part);
        }
        else if (chosen.Joint.Type == PropJointType.Slider)
        {
            DrawSlide(overlay, file, part);
        }
    }

    /// <summary>The middle of the handle that says how far the part opens.</summary>
    public static Vector3 GetOpening(PropFile file, int part)
    {
        ref readonly PropJoint joint = ref file.Parts[part].Joint;
        if (joint.Type == PropJointType.Slider)
        {
            return GetFrontMiddle(file, part) + (joint.Axis * joint.Open);
        }

        Vector3 arm = GetArm(file, part);
        Quaternion turn = Quaternion.CreateFromAxisAngle(joint.Axis, joint.Open);
        return joint.Point + Vector3.Transform(arm, turn);
    }

    /// <summary>The middle of a side of the part chosen: twice the axis, and one more for the side it points to.</summary>
    public Vector3 GetSide(int side)
    {
        ref readonly PropPart part = ref _editing.File.Parts[_editing.ChosenPart];
        Bounds box = part.Shape.GetBounds();
        Vector3 at = box.Center;
        int axis = side / 2;
        at[axis] = box.Min[axis];
        if (side % 2 == 1)
        {
            at[axis] = box.Max[axis];
        }

        return Vector3.Transform(at, part.Place);
    }

    // From the hinge to the far edge of what hangs on it, shut.
    private static Vector3 GetArm(PropFile file, int part)
    {
        ref readonly PropJoint joint = ref file.Parts[part].Joint;
        PropFace face = PropCarpenter.FindFront(file, part);
        Vector3 arm = 2 * (PropCarpenter.GetBox(file, part).Center - joint.Point);
        arm -= joint.Axis * Vector3.Dot(arm, joint.Axis);
        arm -= face.Normal * Vector3.Dot(arm, face.Normal);
        return arm;
    }

    private static Vector3 GetFrontMiddle(PropFile file, int part)
    {
        Bounds box = PropCarpenter.GetBox(file, part);
        Vector3 axis = file.Parts[part].Joint.Axis;
        Vector3 deep = Vector3.Abs(axis);
        return box.Center + (axis * Vector3.Dot(box.Extents, deep));
    }

    private static Vector3 GetReach(in PropHelper light)
    {
        if (light.Cone > 0)
        {
            return light.Position + (GetAim(in light) * light.Range);
        }

        return light.Position + new Vector3(light.Range, 0, 0);
    }

    private static Vector3 GetAim(in PropHelper light)
    {
        return Vector3.Transform(-Vector3.UnitZ, light.Rotation);
    }

    private static bool MoveReach(ref PropHelper light, in Ray ray)
    {
        Vector3 way = Vector3.UnitX;
        if (light.Cone > 0)
        {
            way = GetAim(in light);
        }

        float along;
        if (!ray.ClosestOnLine(light.Position, way, out along))
        {
            return false;
        }

        float range = MathF.Round(along, 1);
        range = Math.Clamp(range, 0.2f, 60);
        if (range == light.Range)
        {
            return false;
        }

        light.Range = range;
        return true;
    }

    private static bool MoveHinge(PropFile file, int part, in Ray ray)
    {
        PropFace face = PropCarpenter.FindFront(file, part);
        Bounds box = PropCarpenter.GetBox(file, part);
        Vector3 hit;
        if (!ray.IntersectPlane(box.Center, face.Normal, out hit))
        {
            return false;
        }

        Vector2 way = face.ToFlat(hit - box.Center);
        Vector2 half = face.ToFlat(box.Extents);
        way /= Vector2.Abs(half);
        PropEdgeType edge = PropEdgeType.Left;
        if (MathF.Abs(way.X) >= MathF.Abs(way.Y))
        {
            if (way.X > 0)
            {
                edge = PropEdgeType.Right;
            }
        }
        else
        {
            edge = PropEdgeType.Top;
            if (way.Y < 0)
            {
                edge = PropEdgeType.Bottom;
            }
        }

        if (edge == PropCarpenter.FindEdge(file, part))
        {
            return false;
        }

        float open = MathF.Abs(file.Parts[part].Joint.Open);
        float degrees = float.RadiansToDegrees(open);
        degrees = MathF.Round(degrees);
        PropCarpenter.Hang(file, part, edge, degrees);
        return true;
    }

    private static bool MoveOpening(PropFile file, int part, in Ray ray)
    {
        ref PropJoint joint = ref file.Parts[part].Joint;
        if (joint.Type == PropJointType.Slider)
        {
            Vector3 front = GetFrontMiddle(file, part);
            float along;
            if (!ray.ClosestOnLine(front, joint.Axis, out along))
            {
                return false;
            }

            float metres = MathF.Round(along, 2);
            metres = Math.Clamp(metres, 0.02f, 5);
            if (metres == joint.Open)
            {
                return false;
            }

            PropCarpenter.Slide(file, part, joint.Axis, metres);
            return true;
        }

        Vector3 hit;
        if (!ray.IntersectPlane(joint.Point, joint.Axis, out hit))
        {
            return false;
        }

        Vector3 arm = GetArm(file, part);
        Vector3 way = hit - joint.Point;
        Vector3 across = Vector3.Cross(arm, way);
        float sine = Vector3.Dot(across, joint.Axis);
        float cosine = Vector3.Dot(arm, way);
        float angle = MathF.Atan2(sine, cosine);
        float turned = float.RadiansToDegrees(angle);
        if (turned < -90)
        {
            turned = MostDegrees;
        }

        float degrees = MathF.Round(turned / DegreeStep) * DegreeStep;
        degrees = Math.Clamp(degrees, LeastDegrees, MostDegrees);
        float open = float.DegreesToRadians(degrees);
        if (MathF.Abs(open - joint.Open) < 1e-4f)
        {
            return false;
        }

        joint.Min = 0;
        joint.Max = open;
        joint.Open = open;
        return true;
    }

    private bool MoveSide(PropFile file, int part, in Ray ray, int height)
    {
        Vector3 at = GetSide(_side);
        Vector3 way = GetSideWay(_side);
        float along;
        if (!ray.ClosestOnLine(at, way, out along))
        {
            return false;
        }

        // On the prop's own axes it comes to rest at the sides of the other parts.
        float moved = along - _grip;
        Vector3 axis = PropFace.GetAxis(way);
        if (Vector3.Dot(axis, way) > 0.999f)
        {
            float reach = _camera.WorldUnitsPerPixel(at, height) * Snaps;
            float wanted = Vector3.Dot(at, axis) + moved;
            moved = PropSight.Snap(file, part, axis, wanted, reach) - Vector3.Dot(at, axis);
        }

        int number = _side / 2;
        int side = -1 + (2 * (_side % 2));
        Bounds box = file.Parts[part].Shape.GetBounds();
        float was = box.Max[number] - box.Min[number];
        PropShapeType type = file.Parts[part].ShapeType;
        bool isRound = number != 1 && (type == PropShapeType.Cylinder || type == PropShapeType.Lathe);
        if (isRound)
        {
            moved *= 2;
        }

        float length = MathF.Max(was + moved, PropCarpenter.Least);
        if (MathF.Abs(length - was) < 0.0005f)
        {
            return false;
        }

        PropCarpenter.Resize(file, part, number, side, length);
        return true;
    }

    private Vector3 GetSideWay(int side)
    {
        Vector3 way = Vector3.Zero;
        way[side / 2] = -1 + (2 * (side % 2));
        return Vector3.TransformNormal(way, _editing.File.Parts[_editing.ChosenPart].Place);
    }

    private void Take(PropGripType type, Vector3 at, Vector2 pixel, int width, int height, ref float least)
    {
        Vector2 shown = _camera.Project(at, width, height);
        float far = Vector2.Distance(shown, pixel);
        if (far < least)
        {
            least = far;
            _hovered = type;
        }
    }

    private Vector4 GetColor(PropGripType type)
    {
        if (_hovered == type || _held == type)
        {
            return Lit;
        }

        return Chosen;
    }

    // The pin it hangs by, the way its far edge goes as a fan, and where it stands open.
    private void DrawHinge(OverlayBuilder overlay, PropFile file, int part)
    {
        ref readonly PropJoint joint = ref file.Parts[part].Joint;
        Bounds box = PropCarpenter.GetBox(file, part);
        Vector3 pin = joint.Axis * Vector3.Dot(box.Extents, joint.Axis);
        Vector3 arm = GetArm(file, part);
        Vector3 before = joint.Point + arm;
        for (int i = 1; i <= ArcSteps; i++)
        {
            Quaternion turn = Quaternion.CreateFromAxisAngle(joint.Axis, joint.Open * i / ArcSteps);
            Vector3 point = joint.Point + Vector3.Transform(arm, turn);
            overlay.AddTriangle(joint.Point, before, point, Faint);
            overlay.AddLine(before, point, Chosen, 1.5f);
            before = point;
        }

        Matrix4x4 open = Matrix4x4.CreateTranslation(-joint.Point);
        open *= Matrix4x4.CreateFromAxisAngle(joint.Axis, joint.Open);
        open *= Matrix4x4.CreateTranslation(joint.Point);
        overlay.AddDashedBox(box.Min, box.Max, in open, Shape, 1);
        Vector4 hinge = GetColor(PropGripType.Hinge);
        Vector4 opening = GetColor(PropGripType.Opening);
        overlay.AddLine(joint.Point - pin, joint.Point + pin, hinge, 4);
        overlay.AddDot(joint.Point, DotSize, hinge);
        overlay.AddDot(before, DotSize + 1, opening);
    }

    private void DrawSlide(OverlayBuilder overlay, PropFile file, int part)
    {
        ref readonly PropJoint joint = ref file.Parts[part].Joint;
        Bounds box = PropCarpenter.GetBox(file, part);
        Vector3 from = GetFrontMiddle(file, part);
        Vector3 to = from + (joint.Axis * joint.Open);
        Matrix4x4 open = Matrix4x4.CreateTranslation(joint.Axis * joint.Open);
        overlay.AddDashedBox(box.Min, box.Max, in open, Shape, 1);
        overlay.AddLine(from, to, Chosen, 2);
        overlay.AddDot(from, 3, Chosen);
        Vector4 opening = GetColor(PropGripType.Opening);
        overlay.AddDot(to, DotSize + 1, opening);
    }

    private void DrawHelper(OverlayBuilder overlay, in PropHelper helper, bool isChosen)
    {
        if (helper.Type != PropHelperType.Light)
        {
            return;
        }

        Vector4 color = new Vector4(helper.Color, 1);
        if (isChosen)
        {
            color = Chosen;
        }

        EditorIcon icon = EditorIcon.PointLight;
        if (helper.Cone > 0)
        {
            icon = EditorIcon.SpotLight;
        }

        overlay.AddIcon(helper.Position, icon, color);
        if (!isChosen)
        {
            return;
        }

        if (helper.Cone > 0)
        {
            Vector3 aim = GetAim(in helper);
            float half = float.DegreesToRadians(helper.Cone);
            float radius = helper.Range * MathF.Tan(half);
            Vector3 end = helper.Position + (aim * helper.Range);
            overlay.AddCircle(end, aim, radius, Shape, 1.5f);
            Vector3 first;
            Vector3 second;
            OverlayBuilder.GetPlaneAxes(aim, out first, out second);
            overlay.AddLine(helper.Position, end + (first * radius), Shape, 1);
            overlay.AddLine(helper.Position, end - (first * radius), Shape, 1);
            overlay.AddLine(helper.Position, end + (second * radius), Shape, 1);
            overlay.AddLine(helper.Position, end - (second * radius), Shape, 1);
        }
        else
        {
            overlay.AddCircle(helper.Position, Vector3.UnitY, helper.Range, Shape, 1.5f);
        }

        Vector3 reach = GetReach(in helper);
        overlay.AddLine(helper.Position, reach, Chosen, 1.5f);
        Vector4 shown = GetColor(PropGripType.Reach);
        overlay.AddDot(reach, DotSize, shown);
    }
}
