using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Props.Files;
using Straylight.Framework.Graphics.Solids;

namespace Straylight.Editor.Core.Props;

/// <summary>
/// What is done to a prop's parts while it is made: they are added, sized, moved with all that is on them, copied, mirrored and taken
/// out, a full box is hollowed, and doors, lids and drawers are fitted with their knobs, their hinges and their slides.
/// </summary>
public static class PropCarpenter
{
    /// <summary>The least a part measures.</summary>
    public const float Least = 0.004f;

    /// <summary>The least a box measures to be hollowed.</summary>
    public const float LeastHollow = 0.06f;

    /// <summary>The sides of a cylinder that is drawn.</summary>
    public const int RoundSides = 20;

    private const string Brass = "Engine/Rendering/Materials/Brass.slmat";
    private const string Pine = "Extensions/Props/Materials/Pine.slmat";
    private const float DoorThickness = 0.02f;

    // Kept free between what moves and what stands, so that nothing rubs.
    private const float Gap = 0.002f;
    private const float DrawerGap = 0.005f;
    private const float DrawerWall = 0.01f;
    private const float DrawerInset = 0.012f;
    private const float DoorOpens = 105;
    private const float BoardBevel = 0.003f;

    // A drawer comes out so much of its depth.
    private const float DrawerShare = 0.8f;
    private const float TwoKnobs = 0.6f;

    private static readonly Vector2[] Knob = new Vector2[]
    {
        new Vector2(0.008f, 0), new Vector2(0.009f, 0.012f), new Vector2(0.018f, 0.018f), new Vector2(0.016f, 0.028f),
    };

    /// <summary>The box round a part, in the prop's space.</summary>
    public static Bounds GetBox(PropFile file, int part)
    {
        Solid placed = file.Parts[part].Shape.Transform(in file.Parts[part].Place);
        return placed.GetBounds();
    }

    /// <summary>The box round a part and all that is on it.</summary>
    public static Bounds GetBoxWithAll(PropFile file, int part)
    {
        Bounds box = Bounds.Empty;
        for (int i = 0; i < file.Parts.Length; i++)
        {
            if (IsOn(file, i, part))
            {
                Bounds one = GetBox(file, i);
                box = box.Include(one);
            }
        }

        return box;
    }

    /// <summary>The box round the whole prop, shut.</summary>
    public static Bounds GetBox(PropFile file)
    {
        Bounds box = Bounds.Empty;
        for (int i = 0; i < file.Parts.Length; i++)
        {
            Bounds one = GetBox(file, i);
            box = box.Include(one);
        }

        return box;
    }

    /// <summary>Whether a part is the other or on it, however far up.</summary>
    public static bool IsOn(PropFile file, int part, int other)
    {
        int at = part;
        while (at >= 0 && at != other)
        {
            at = file.Parts[at].Parent;
        }

        return at >= 0;
    }

    /// <summary>
    /// Adds a part standing with its foot at the place: a box and a wedge by width, height and depth, a cylinder by its radius and its
    /// height. Its number.
    /// </summary>
    public static int Add(PropFile file, PropShapeType type, string name, Vector3 foot, Quaternion turn, Vector3 size, int look, int parent)
    {
        PropPart part = new PropPart();
        part.Id = FindId(file);
        part.Name = name;
        if (name.Length == 0)
        {
            part.Name = "Part." + part.Id;
        }

        part.ShapeType = type;
        part.Size = Vector3.Max(size, new Vector3(Least));
        part.Sides = RoundSides;
        part.Lathe = Array.Empty<Vector2>();
        part.Shape = MakeShape(in part);
        part.Place = Matrix4x4.CreateFromQuaternion(turn);
        part.Place.Translation = Round(foot);
        part.Look = Math.Clamp(look, 0, file.Looks.Length - 1);
        part.Matter = -1;
        part.Parent = parent;
        part.IsSolid = true;
        part.Joint.Leader = -1;
        Array.Resize(ref file.Parts, file.Parts.Length + 1);
        file.Parts[file.Parts.Length - 1] = part;
        return file.Parts.Length - 1;
    }

    /// <summary>Adds a box that fills the space.</summary>
    public static int AddBox(PropFile file, string name, in Bounds space, int look, int parent)
    {
        Vector3 size = space.Max - space.Min;
        Vector3 foot = new Vector3((space.Min.X + space.Max.X) / 2, space.Min.Y, (space.Min.Z + space.Max.Z) / 2);
        return Add(file, PropShapeType.Box, name, foot, Quaternion.Identity, size, look, parent);
    }

    /// <summary>
    /// Makes a part measure so much along one of its own axes, the side opposite to the one that was taken staying where it is: 1 for the
    /// side the axis points to, -1 for the other, 0 for both.
    /// </summary>
    public static void Resize(PropFile file, int part, int axis, int side, float length)
    {
        ref PropPart changed = ref file.Parts[part];
        length = MathF.Round(length, 4);
        length = MathF.Max(length, Least);
        Bounds before = changed.Shape.GetBounds();
        float was = before.Max[axis] - before.Min[axis];
        bool isRound = changed.ShapeType == PropShapeType.Cylinder || changed.ShapeType == PropShapeType.Lathe;
        if (changed.ShapeType == PropShapeType.Lathe)
        {
            ResizeLathe(ref changed, axis, length / was);
        }
        else if (changed.ShapeType == PropShapeType.Cylinder)
        {
            if (axis == 1)
            {
                changed.Size.Y = length;
            }
            else
            {
                changed.Size.X = length / 2;
            }
        }
        else if (changed.ShapeType == PropShapeType.Free)
        {
            Vector3 share = Vector3.One;
            share[axis] = length / was;
            Matrix4x4 grown = Matrix4x4.CreateScale(share);
            changed.Shape = changed.Shape.Transform(in grown);
        }
        else
        {
            changed.Size[axis] = length;
        }

        changed.Shape = MakeShape(in changed);
        if (isRound && axis != 1)
        {
            return;
        }

        // A part stands on its foot, so growing up moves it only when its foot was taken.
        float moves = side * 0.5f;
        if (axis == 1)
        {
            moves = MathF.Min(side, 0);
        }

        Vector3 way = Vector3.Zero;
        way[axis] = (length - was) * moves;
        way = Vector3.TransformNormal(way, changed.Place);
        changed.Place.Translation = Round(changed.Place.Translation + way);
    }

    /// <summary>Moves or turns a part with all that is on it, their joints, and the lights and places that ride them.</summary>
    public static void Move(PropFile file, int part, in Matrix4x4 way)
    {
        for (int i = 0; i < file.Parts.Length; i++)
        {
            if (!IsOn(file, i, part))
            {
                continue;
            }

            ref PropPart moved = ref file.Parts[i];
            moved.Place = moved.Place * way;
            moved.Place.Translation = Round(moved.Place.Translation);
            Vector3 point = Vector3.Transform(moved.Joint.Point, way);
            moved.Joint.Point = Round(point);
            Vector3 axis = Vector3.TransformNormal(moved.Joint.Axis, way);
            if (moved.Joint.Type != PropJointType.None)
            {
                moved.Joint.Axis = Vector3.Normalize(axis);
            }
        }

        Quaternion turn = Quaternion.CreateFromRotationMatrix(way);
        for (int i = 0; i < file.Helpers.Length; i++)
        {
            ref PropHelper rides = ref file.Helpers[i];
            if (rides.Part >= 0 && IsOn(file, rides.Part, part))
            {
                Vector3 position = Vector3.Transform(rides.Position, way);
                rides.Position = Round(position);
                rides.Rotation = Quaternion.Normalize(turn * rides.Rotation);
            }
        }
    }

    /// <summary>
    /// A copy of a part and all that is on it, beside it, or on the other side of the prop as in a mirror; a door mirrored opens with the
    /// first. The number of the copy.
    /// </summary>
    public static int Copy(PropFile file, int part, bool mirrored)
    {
        int count = file.Parts.Length;
        int[] copies = new int[count];
        Array.Fill(copies, -1);
        Bounds box = GetBoxWithAll(file, part);
        Matrix4x4 beside = Matrix4x4.CreateTranslation(box.Max.X - box.Min.X + 0.01f, 0, 0);
        float middle = GetBox(file).Center.X;
        for (int i = 0; i < count; i++)
        {
            if (!IsOn(file, i, part))
            {
                continue;
            }

            PropPart copy = file.Parts[i];
            bool isNamed = copy.Name != "Part." + copy.Id;
            copy.Id = FindId(file);
            copy.Name = "Part." + copy.Id;
            if (isNamed)
            {
                string name = StripNumber(file.Parts[i].Name);
                copy.Name = FindName(file, name);
            }

            if (i != part)
            {
                copy.Parent = copies[copy.Parent];
            }

            if (copy.Joint.Leader >= 0 && copies[copy.Joint.Leader] >= 0)
            {
                copy.Joint.Leader = copies[copy.Joint.Leader];
            }

            if (mirrored)
            {
                Mirror(ref copy, middle);
                if (i == part && copy.Joint.Type != PropJointType.None && copy.Joint.Drive == PropDriveType.Toggle)
                {
                    copy.Joint.Drive = PropDriveType.Follows;
                    copy.Joint.Leader = part;
                }
            }
            else
            {
                copy.Place = copy.Place * beside;
                copy.Joint.Point += beside.Translation;
            }

            copies[i] = file.Parts.Length;
            Array.Resize(ref file.Parts, file.Parts.Length + 1);
            file.Parts[copies[i]] = copy;
        }

        return copies[part];
    }

    /// <summary>Takes a part out with all that is on it; what followed it opens by itself, and a light that rode it stays on the prop.</summary>
    public static void Remove(PropFile file, int part)
    {
        int[] places = new int[file.Parts.Length];
        List<PropPart> kept = new List<PropPart>();
        for (int i = 0; i < places.Length; i++)
        {
            places[i] = -1;
            if (!IsOn(file, i, part))
            {
                places[i] = kept.Count;
                kept.Add(file.Parts[i]);
            }
        }

        PropPart[] parts = kept.ToArray();
        for (int i = 0; i < parts.Length; i++)
        {
            parts[i].Parent = Find(places, parts[i].Parent);
            if (parts[i].Joint.Leader < 0)
            {
                continue;
            }

            parts[i].Joint.Leader = Find(places, parts[i].Joint.Leader);
            if (parts[i].Joint.Leader < 0 && parts[i].Joint.Drive == PropDriveType.Follows)
            {
                parts[i].Joint.Drive = PropDriveType.Toggle;
            }
        }

        for (int i = 0; i < file.Helpers.Length; i++)
        {
            file.Helpers[i].Part = Find(places, file.Helpers[i].Part);
        }

        if (file.Break is not null)
        {
            List<int> breaks = new List<int>();
            for (int i = 0; i < file.Break.Parts.Length; i++)
            {
                int at = places[file.Break.Parts[i]];
                if (at >= 0)
                {
                    breaks.Add(at);
                }
            }

            file.Break.Parts = breaks.ToArray();
        }

        file.Parts = parts;
    }

    /// <summary>
    /// Makes five boards of a full box, open towards the way; the board across from the opening is the box itself, so what was on it
    /// stays there. False for a part that is no box or too thin for it.
    /// </summary>
    public static bool Hollow(PropFile file, int part, Vector3 way)
    {
        PropPart whole = file.Parts[part];
        Vector3 size = whole.Size;
        if (whole.ShapeType != PropShapeType.Box || size.X < LeastHollow || size.Y < LeastHollow || size.Z < LeastHollow)
        {
            return false;
        }

        Matrix4x4 back;
        Matrix4x4.Invert(whole.Place, out back);
        Vector3 opens = Vector3.TransformNormal(way, back);
        PropFace face = PropFace.Of(opens, 0);
        float narrow = MathF.Min(size.X, size.Y);
        float board = Math.Clamp(narrow * 0.05f, 0.012f, 0.03f);
        board = MathF.Round(board, 3);
        Vector3 half = size / 2;
        Bounds space = new Bounds(new Vector3(-half.X, 0, -half.Z), new Vector3(half.X, size.Y, half.Z));
        Vector3 in1 = Vector3.Abs(face.Across) * board;
        Vector3 in2 = Vector3.Abs(face.Up) * board;
        string[] names = new string[] { "Left side", "Right side", "Top", "Bottom" };
        if (face.Normal.Y != 0)
        {
            names[2] = "Back";
            names[3] = "Front";
        }

        AddBoard(file, in whole, names[0], in space, -face.Across, board, part);
        AddBoard(file, in whole, names[1], in space, face.Across, board, part);
        Bounds between = new Bounds(space.Min + in1, space.Max - in1);
        AddBoard(file, in whole, names[2], in between, face.Up, board, part);
        AddBoard(file, in whole, names[3], in between, -face.Up, board, part);
        Bounds inside = new Bounds(between.Min + in2, between.Max - in2);
        Bounds end = Cut(in inside, -face.Normal, board);
        ref PropPart last = ref file.Parts[part];
        last.Size = end.Max - end.Min;
        last.Bevel = BoardBevel;
        if (last.Name == "Part." + last.Id)
        {
            string named = "Rear";
            if (face.Normal.Y != 0)
            {
                named = "Floor";
            }

            last.Name = FindName(file, named);
        }

        last.Shape = MakeShape(in last);
        Vector3 foot = new Vector3(end.Center.X, end.Min.Y, end.Center.Z);
        foot = Vector3.Transform(foot, whole.Place);
        last.Place.Translation = Round(foot);
        return true;
    }

    /// <summary>
    /// Fits a door on a side of the prop, or a lid on its top, over the place drawn: it hangs by the edge nearest the prop's own, and
    /// has a knob at the other.
    /// </summary>
    public static int AddDoor(PropFile file, in PropFace face, Vector2 low, Vector2 high)
    {
        Open(file, in face, low, high);
        bool isLid = face.Normal.Y != 0;
        string name = "Door";
        float thickness = DoorThickness;
        if (isLid)
        {
            name = "Lid";
            thickness *= 1.5f;
        }

        Bounds space = GetSpace(in face, low + new Vector2(0.001f), high - new Vector2(0.001f), Gap, Gap + thickness);
        Bounds whole = GetBox(file);
        int look = FindFrontLook(file, in face);
        name = FindName(file, name);
        int door = AddBox(file, name, in space, look, -1);
        file.Parts[door].Bevel = 0.003f;
        PropEdgeType edge = PropEdgeType.Top;
        if (!isLid)
        {
            edge = PropEdgeType.Left;
            if (Vector3.Dot(space.Center - whole.Center, face.Across) > 0.01f)
            {
                edge = PropEdgeType.Right;
            }
        }

        Hang(file, door, edge, DoorOpens);
        Vector2 middle = (low + high) / 2;
        Vector2 at = middle;
        float inset = MathF.Min(0.045f, (high.X - low.X) / 4);
        if (isLid)
        {
            // A lid is taken by its front edge.
            return door;
        }

        at.X = high.X - inset;
        if (edge == PropEdgeType.Right)
        {
            at.X = low.X + inset;
        }

        AddKnob(file, in face, at, Gap + thickness, door);
        return door;
    }

    /// <summary>Fits a drawer into a side of the prop: its front over the place drawn, its box as deep and as wide as there is room.</summary>
    public static int AddDrawer(PropFile file, in PropFace face, Vector2 low, Vector2 high)
    {
        Open(file, in face, low, high);
        Bounds whole = GetBox(file);
        Vector3 deep = Vector3.Abs(face.Normal);
        float depth = Vector3.Dot(whole.Max - whole.Min, deep);
        Bounds room = GetSpace(in face, low + new Vector2(DrawerInset), high - new Vector2(DrawerInset), Gap - depth, Gap);
        for (int i = 0; i < file.Parts.Length; i++)
        {
            if (file.Parts[i].IsSolid && file.FindMoving(i) < 0)
            {
                Bounds other = GetBox(file, i);
                room = Fit(in room, in other, face.Normal);
            }
        }

        int look = FindFrontLook(file, in face);
        Bounds front = GetSpace(in face, low + new Vector2(0.001f), high - new Vector2(0.001f), Gap, Gap + DoorThickness);
        string name = FindName(file, "Drawer");
        int drawer = AddBox(file, name, in front, look, -1);
        file.Parts[drawer].Bevel = 0.003f;
        int inner = FindLook(file, "Pine", Pine);
        PropFace inside = face;
        inside.Level = 0;
        Vector2 from = inside.ToFlat(room.Min);
        Vector2 to = inside.ToFlat(room.Max);
        Vector2 least = Vector2.Min(from, to);
        Vector2 most = Vector2.Max(from, to);
        most.Y -= (most.Y - least.Y) * 0.2f;
        float first = Vector3.Dot(room.Min, face.Normal);
        float last = Vector3.Dot(room.Max, face.Normal);
        float near = MathF.Max(first, last);
        float far = MathF.Min(first, last);
        Vector2 wall = new Vector2(DrawerWall, 0);
        AddWall(file, name + " floor", in inside, least, new Vector2(most.X, least.Y + DrawerWall), far, near, inner, drawer, true);
        AddWall(file, name + " left", in inside, least, new Vector2(least.X + DrawerWall, most.Y), far, near, inner, drawer, false);
        AddWall(file, name + " right", in inside, new Vector2(most.X - DrawerWall, least.Y), most, far, near, inner, drawer, false);
        AddWall(file, name + " back", in inside, least + wall, most - wall, far, far + DrawerWall, inner, drawer, false);
        Slide(file, drawer, face.Normal, (near - far) * DrawerShare);
        Vector2 middle = (low + high) / 2;
        float width = high.X - low.X;
        if (width < TwoKnobs)
        {
            AddKnob(file, in face, middle, Gap + DoorThickness, drawer);
            return drawer;
        }

        Vector2 apart = new Vector2(width / 4, 0);
        AddKnob(file, in face, middle - apart, Gap + DoorThickness, drawer);
        AddKnob(file, in face, middle + apart, Gap + DoorThickness, drawer);
        return drawer;
    }

    /// <summary>Hangs a part by an edge, as a door that opens so many degrees outward.</summary>
    public static void Hang(PropFile file, int part, PropEdgeType edge, float degrees)
    {
        PropFace face = FindFront(file, part);
        Bounds box = GetBox(file, part);
        Vector3 half = box.Extents;
        Vector3 way = GetWay(in face, edge);
        Vector3 toEdge = half * way;
        Vector3 behind = half * face.Normal;
        ref PropJoint joint = ref file.Parts[part].Joint;
        bool isNew = joint.Type != PropJointType.Hinge;
        joint.Type = PropJointType.Hinge;
        joint.Point = Round(box.Center + toEdge - behind);
        joint.Axis = Vector3.Cross(-way, face.Normal);
        joint.Min = 0;
        joint.Max = float.DegreesToRadians(degrees);
        joint.Open = joint.Max;
        if (isNew)
        {
            joint.Speed = float.DegreesToRadians(120);
            Loosen(ref joint);
        }
    }

    /// <summary>Has a part slide so far along the way.</summary>
    public static void Slide(PropFile file, int part, Vector3 way, float metres)
    {
        ref PropJoint joint = ref file.Parts[part].Joint;
        bool isNew = joint.Type != PropJointType.Slider;
        joint.Type = PropJointType.Slider;
        joint.Axis = way;
        joint.Point = Vector3.Zero;
        joint.Min = 0;
        metres = MathF.Round(metres, 2);
        joint.Max = MathF.Max(metres, 0.01f);
        joint.Open = joint.Max;
        if (isNew)
        {
            joint.Speed = 0.7f;
            Loosen(ref joint);
        }
    }

    /// <summary>Makes a part one again with what it is on.</summary>
    public static void Fix(PropFile file, int part)
    {
        file.Parts[part].Joint = new PropJoint();
        file.Parts[part].Joint.Leader = -1;
        for (int i = 0; i < file.Parts.Length; i++)
        {
            ref PropJoint other = ref file.Parts[i].Joint;
            if (other.Leader == part)
            {
                other.Leader = -1;
                other.Drive = PropDriveType.Toggle;
            }
        }
    }

    /// <summary>The side a part shows outward: across its thinnest measure, away from the prop's middle, else to the front or up.</summary>
    public static PropFace FindFront(PropFile file, int part)
    {
        Bounds box = GetBox(file, part);
        Vector3 size = box.Extents;
        Vector3 normal = Vector3.UnitZ;
        float thinnest = size.Z;
        if (size.X < thinnest * 0.99f)
        {
            thinnest = size.X;
            normal = Vector3.UnitX;
        }

        if (size.Y < thinnest * 0.99f)
        {
            normal = Vector3.UnitY;
        }

        Vector3 away = box.Center - GetBox(file).Center;
        if (Vector3.Dot(away, normal) < -0.001f)
        {
            normal = -normal;
        }

        float thick = Vector3.Dot(size, normal);
        float level = Vector3.Dot(box.Center, normal) + MathF.Abs(thick);
        return PropFace.Of(normal, level);
    }

    /// <summary>The edge a hung part turns about.</summary>
    public static PropEdgeType FindEdge(PropFile file, int part)
    {
        PropFace face = FindFront(file, part);
        Bounds box = GetBox(file, part);
        Vector2 middle = face.ToFlat(box.Center);
        Vector2 way = face.ToFlat(file.Parts[part].Joint.Point) - middle;
        if (MathF.Abs(way.X) >= MathF.Abs(way.Y))
        {
            if (way.X < 0)
            {
                return PropEdgeType.Left;
            }

            return PropEdgeType.Right;
        }

        if (way.Y < 0)
        {
            return PropEdgeType.Bottom;
        }

        return PropEdgeType.Top;
    }

    /// <summary>
    /// What is left of a space beside another box, cut off at the side that costs the least; never at the side it is open to. The space
    /// itself where the two don't meet.
    /// </summary>
    public static Bounds Fit(in Bounds space, in Bounds other, Vector3 open)
    {
        if (!space.Intersects(in other))
        {
            return space;
        }

        float least = float.MaxValue;
        Bounds fitted = space;
        for (int axis = 0; axis < 3; axis++)
        {
            float below = other.Max[axis] + DrawerGap - space.Min[axis];
            float above = space.Max[axis] - other.Min[axis] + DrawerGap;
            if (below < least && open[axis] >= 0)
            {
                least = below;
                Vector3 min = space.Min;
                min[axis] += below;
                fitted = new Bounds(min, space.Max);
            }

            if (above < least && open[axis] <= 0)
            {
                least = above;
                Vector3 max = space.Max;
                max[axis] -= above;
                fitted = new Bounds(space.Min, max);
            }
        }

        return fitted;
    }

    /// <summary>The number of the look with the material, added when the prop has none of it.</summary>
    public static int FindLook(PropFile file, string name, string material)
    {
        for (int i = 0; i < file.Looks.Length; i++)
        {
            if (string.Equals(file.Looks[i].File, material, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        if (file.Looks.Length == PropFile.MostLooks)
        {
            return 0;
        }

        PropLook look = new PropLook();
        look.Name = name;
        for (int number = 2; file.FindLook(look.Name) >= 0; number++)
        {
            look.Name = name + " " + number;
        }

        look.File = material;
        look.Worn = string.Empty;
        look.Burnt = string.Empty;
        Array.Resize(ref file.Looks, file.Looks.Length + 1);
        file.Looks[file.Looks.Length - 1] = look;
        for (int i = 0; i < file.Variants.Length; i++)
        {
            Array.Resize(ref file.Variants[i].Files, file.Looks.Length);
            file.Variants[i].Files[file.Looks.Length - 1] = string.Empty;
        }

        return file.Looks.Length - 1;
    }

    /// <summary>Leaves out the looks that no part wears and no light makes glow.</summary>
    public static void DropLooks(PropFile file)
    {
        int[] places = new int[file.Looks.Length];
        Array.Fill(places, -1);
        for (int i = 0; i < file.Parts.Length; i++)
        {
            places[file.Parts[i].Look] = 0;
        }

        for (int i = 0; i < file.Helpers.Length; i++)
        {
            if (file.Helpers[i].GlowLook >= 0)
            {
                places[file.Helpers[i].GlowLook] = 0;
            }
        }

        List<PropLook> kept = new List<PropLook>();
        for (int i = 0; i < places.Length; i++)
        {
            if (places[i] == 0)
            {
                places[i] = kept.Count;
                kept.Add(file.Looks[i]);
            }
        }

        if (kept.Count == places.Length)
        {
            return;
        }

        file.Looks = kept.ToArray();
        for (int i = 0; i < file.Parts.Length; i++)
        {
            file.Parts[i].Look = places[file.Parts[i].Look];
        }

        for (int i = 0; i < file.Helpers.Length; i++)
        {
            file.Helpers[i].GlowLook = Find(places, file.Helpers[i].GlowLook);
        }

        for (int i = 0; i < file.Variants.Length; i++)
        {
            string[] files = new string[kept.Count];
            for (int look = 0; look < places.Length; look++)
            {
                if (places[look] >= 0)
                {
                    files[places[look]] = file.Variants[i].Files[look];
                }
            }

            file.Variants[i].Files = files;
        }
    }

    /// <summary>A name no part has: itself, or with the next number.</summary>
    public static string FindName(PropFile file, string name)
    {
        string found = name;
        for (int number = 2; file.FindPart(found) >= 0; number++)
        {
            found = name + "." + number;
        }

        return found;
    }

    private static int FindId(PropFile file)
    {
        int id = 0;
        for (int i = 0; i < file.Parts.Length; i++)
        {
            id = Math.Max(id, file.Parts[i].Id);
        }

        return id + 1;
    }

    private static string StripNumber(string name)
    {
        int dot = name.LastIndexOf('.');
        ReadOnlySpan<char> end = name.AsSpan(dot + 1);
        int number;
        if (dot > 0 && int.TryParse(end, out number))
        {
            return name.Substring(0, dot);
        }

        return name;
    }

    private static int Find(int[] places, int part)
    {
        if (part < 0)
        {
            return -1;
        }

        return places[part];
    }

    private static Solid MakeShape(in PropPart part)
    {
        if (part.ShapeType == PropShapeType.Box)
        {
            return Solid.Box(part.Size);
        }

        if (part.ShapeType == PropShapeType.Wedge)
        {
            return Solid.Wedge(part.Size);
        }

        if (part.ShapeType == PropShapeType.Cylinder)
        {
            return Solid.Cylinder(part.Size.X, part.Size.Y, part.Sides);
        }

        // The file's reader turns a lathe's outline into its shape; until then it is as round as its widest.
        if (part.ShapeType == PropShapeType.Lathe)
        {
            float widest = 0;
            for (int i = 0; i < part.Lathe.Length; i++)
            {
                widest = MathF.Max(widest, part.Lathe[i].X);
            }

            return Solid.Cylinder(widest, part.Lathe[part.Lathe.Length - 1].Y, part.Sides);
        }

        return part.Shape;
    }

    private static void ResizeLathe(ref PropPart part, int axis, float share)
    {
        Vector2 grown = new Vector2(share, 1);
        if (axis == 1)
        {
            grown = new Vector2(1, share);
        }

        Vector2[] outline = new Vector2[part.Lathe.Length];
        for (int i = 0; i < outline.Length; i++)
        {
            outline[i] = part.Lathe[i] * grown;
        }

        part.Lathe = outline;
    }

    private static void Mirror(ref PropPart part, float middle)
    {
        Quaternion turn = Quaternion.CreateFromRotationMatrix(part.Place);
        Vector3 at = part.Place.Translation;
        turn = new Quaternion(turn.X, -turn.Y, -turn.Z, turn.W);
        part.Place = Matrix4x4.CreateFromQuaternion(turn);
        part.Place.Translation = Round(new Vector3((2 * middle) - at.X, at.Y, at.Z));
        Vector3 axis = part.Joint.Axis;
        part.Joint.Point.X = (2 * middle) - part.Joint.Point.X;
        part.Joint.Axis = new Vector3(axis.X, -axis.Y, -axis.Z);
        if (part.Joint.Type == PropJointType.Slider)
        {
            part.Joint.Axis = new Vector3(-axis.X, axis.Y, axis.Z);
        }
    }

    // The slice of a space at the side the way points to.
    private static Bounds Cut(in Bounds space, Vector3 way, float thickness)
    {
        Vector3 min = space.Min;
        Vector3 max = space.Max;
        for (int axis = 0; axis < 3; axis++)
        {
            if (way[axis] > 0.5f)
            {
                min[axis] = max[axis] - thickness;
            }
            else if (way[axis] < -0.5f)
            {
                max[axis] = min[axis] + thickness;
            }
        }

        return new Bounds(min, max);
    }

    // A board of a hollowed box, turned as that was.
    // A board of the space's side the way points to.
    private static void AddBoard(PropFile file, in PropPart whole, string name, in Bounds space, Vector3 way, float thickness, int part)
    {
        Bounds slice = Cut(in space, way, thickness);
        name = FindName(file, name);
        int board = AddBox(file, name, in slice, whole.Look, whole.Parent);
        file.Parts[board].Place = file.Parts[board].Place * whole.Place;
        file.Parts[board].Place.Translation = Round(file.Parts[board].Place.Translation);
        file.Parts[board].Matter = whole.Matter;
        file.Parts[board].Bevel = BoardBevel;
        if (whole.Joint.Type != PropJointType.None)
        {
            file.Parts[board].Parent = part;
        }
    }

    private static void AddWall(PropFile file, string name, in PropFace face, Vector2 low, Vector2 high, float far, float near, int look, int parent, bool isSolid)
    {
        Bounds space = GetSpace(in face, low, high, far, near);
        name = FindName(file, name);
        int wall = AddBox(file, name, in space, look, parent);
        file.Parts[wall].IsSolid = isSolid;
    }

    private static void AddKnob(PropFile file, in PropFace face, Vector2 at, float over, int parent)
    {
        int look = FindLook(file, "Brass", Brass);
        Vector3 foot = face.ToPoint(at, over);
        Quaternion turn = GetTurn(face.Normal);
        string name = FindName(file, "Knob");
        int knob = Add(file, PropShapeType.Cylinder, name, foot, turn, Vector3.One, look, parent);
        ref PropPart round = ref file.Parts[knob];
        round.ShapeType = PropShapeType.Lathe;
        round.Lathe = Knob;
        round.Sides = 12;
        round.Shape = MakeShape(in round);
        round.IsSolid = false;
    }

    /// <summary>The turn that stands a part on a side, its top along the normal.</summary>
    public static Quaternion GetTurn(Vector3 normal)
    {
        if (normal.Y > 0.5f)
        {
            return Quaternion.Identity;
        }

        if (normal.Y < -0.5f)
        {
            return Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI);
        }

        Vector3 axis = Vector3.Cross(Vector3.UnitY, normal);
        axis = Vector3.Normalize(axis);
        return Quaternion.CreateFromAxisAngle(axis, MathF.PI / 2);
    }

    /// <summary>The space over a place of a side, from so far to so far out of it.</summary>
    public static Bounds GetSpace(in PropFace face, Vector2 low, Vector2 high, float from, float to)
    {
        Vector3 one = face.ToPoint(low, from);
        Vector3 other = face.ToPoint(high, to);
        Vector3 min = Vector3.Min(one, other);
        Vector3 max = Vector3.Max(one, other);
        return new Bounds(min, max);
    }

    // A full box behind the place is hollowed, as there is nothing to open otherwise.
    private static void Open(PropFile file, in PropFace face, Vector2 low, Vector2 high)
    {
        Vector2 middle = (low + high) / 2;
        Vector3 inside = face.ToPoint(middle, -0.02f);
        Vector3 deep = Vector3.Abs(face.Normal);
        for (int i = 0; i < file.Parts.Length; i++)
        {
            Bounds box = GetBox(file, i);
            bool isAround = Vector3.Clamp(inside, box.Min, box.Max) == inside;
            float depth = Vector3.Dot(box.Max - box.Min, deep);
            if (isAround && depth > 0.1f && file.FindMoving(i) < 0 && Hollow(file, i, face.Normal))
            {
                return;
            }
        }
    }

    // A front is painted as the doors and drawers there are, else as what it closes.
    private static int FindFrontLook(PropFile file, in PropFace face)
    {
        for (int i = 0; i < file.Parts.Length; i++)
        {
            if (file.Parts[i].Joint.Type != PropJointType.None)
            {
                return file.Parts[i].Look;
            }
        }

        int look = 0;
        float largest = 0;
        for (int i = 0; i < file.Parts.Length; i++)
        {
            Vector3 size = GetBox(file, i).Extents;
            float room = size.X * size.Y * size.Z;
            if (room > largest)
            {
                largest = room;
                look = file.Parts[i].Look;
            }
        }

        return look;
    }

    private static Vector3 GetWay(in PropFace face, PropEdgeType edge)
    {
        if (edge == PropEdgeType.Left)
        {
            return -face.Across;
        }

        if (edge == PropEdgeType.Right)
        {
            return face.Across;
        }

        if (edge == PropEdgeType.Top)
        {
            return face.Up;
        }

        return -face.Up;
    }

    private static void Loosen(ref PropJoint joint)
    {
        joint.Friction = -1;
        joint.Spring = 0;
        joint.Drive = PropDriveType.Toggle;
        joint.Leader = -1;
    }

    // To a tenth of a millimetre.
    private static Vector3 Round(Vector3 place)
    {
        return Vector3.Round(place * 10000) / 10000;
    }
}
