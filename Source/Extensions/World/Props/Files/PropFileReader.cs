using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using Straylight.Extensions.Props.Making;
using Straylight.Extensions.Props.Matter;
using Straylight.Framework.Graphics.Solids;
using Straylight.Framework.Reading;

namespace Straylight.Extensions.Props.Files;

/// <summary>
/// Reads a <c>.slprop</c>. A wrong value is told and its default used, a number out of its range is held at the edge, and a list's
/// item that is nothing is left out; a file without a part makes no prop.
/// </summary>
internal static class PropFileReader
{
    private const float LeastSize = 0.002f;
    internal const float MostSize = 20;
    private const int MostRings = 24;
    private const int MostSides = 48;

    internal static readonly string[] BodyNames = new string[] { "still", "loose" };
    internal static readonly string[] HandleNames = new string[] { "auto", "none", "carry", "drag" };
    internal static readonly string[] JointNames = new string[] { "", "hinge", "slider" };
    internal static readonly string[] DriveNames = new string[] { "toggle", "free", "follows" };
    internal const string SeatParameter = "Seated";
    internal static readonly string[] HelperNames = new string[] { "light", "sound", "grip", "place", "seat" };
    internal static readonly string[] WhileNames = new string[] { "always", "on" };
    internal static readonly string[] BreakNames = new string[] { "cells", "parts" };

    public static PropFile? Read(JsonElement root, string path, PropMatterTable matter, List<string> problems)
    {
        PropFile file = new PropFile(path);
        FieldReader fields = FieldReader.ForFile(root, path, problems);
        file.Matter = Math.Max(ReadMatter(fields, matter, 0), 0);
        file.Mass = fields.Number("mass"u8, 0, 0, 2000);
        file.Body = (PropBodyType)fields.Word("body"u8, BodyNames, 0);
        file.Loosens = fields.Number("loosens"u8, 0, 0, 50);
        file.Handle = (PropHandleType)fields.Word("handle"u8, HandleNames, 0);
        file.IsObstacle = fields.Switch("obstacle"u8, true);
        file.Burns = fields.Switch("burns"u8, true);
        file.Marks = fields.Switch("marks"u8, true);
        file.Looks = ReadLooks(fields);
        file.Variants = ReadVariants(fields, file);
        file.Parts = ReadParts(fields, file, matter);
        file.Helpers = ReadHelpers(fields, file);
        file.Break = ReadBreak(fields, file);
        fields.TellUnread();
        if (file.Parts.Length == 0)
        {
            fields.TellWhole("has no parts, so there is nothing of it and it is left out.");
            return null;
        }

        return file;
    }

    private static int ReadMatter(FieldReader fields, PropMatterTable matter, int fallback)
    {
        string name = fields.Text("matter"u8, string.Empty);
        if (name.Length == 0)
        {
            return fallback;
        }

        int found = matter.Find(name);
        if (found < 0)
        {
            fields.Tell("matter"u8, "names no matter of the matter table.");
            return fallback;
        }

        return found;
    }

    private static PropLook[] ReadLooks(FieldReader fields)
    {
        List<PropLook> looks = new List<PropLook>();
        JsonElement list;
        if (fields.TryGetList("looks"u8, out list))
        {
            foreach (JsonElement data in list.EnumerateArray())
            {
                FieldReader item = fields.Over(data, fields.Where + "'s look " + looks.Count);
                if (!item.IsObject)
                {
                    continue;
                }

                if (looks.Count == PropFile.MostLooks)
                {
                    fields.Tell("looks"u8, "takes " + PropFile.MostLooks + " looks, so the rest are left out.");
                    break;
                }

                PropLook look = new PropLook();
                look.Name = item.Text("name"u8, string.Empty);
                look.File = item.Text("file"u8, string.Empty);
                look.Worn = item.Text("worn"u8, string.Empty);
                look.Burnt = item.Text("burnt"u8, string.Empty);
                looks.Add(look);
            }
        }

        if (looks.Count == 0)
        {
            PropLook plain = new PropLook();
            plain.Name = string.Empty;
            plain.File = string.Empty;
            plain.Worn = string.Empty;
            plain.Burnt = string.Empty;
            looks.Add(plain);
        }

        return looks.ToArray();
    }

    private static PropVariant[] ReadVariants(FieldReader fields, PropFile file)
    {
        List<PropVariant> variants = new List<PropVariant>();
        JsonElement list;
        if (!fields.TryGetList("variants"u8, out list))
        {
            return Array.Empty<PropVariant>();
        }

        foreach (JsonElement data in list.EnumerateArray())
        {
            FieldReader item = fields.Over(data, fields.Where + "'s variant " + variants.Count);
            if (!item.IsObject)
            {
                continue;
            }

            if (variants.Count == PropFile.MostVariants)
            {
                fields.Tell("variants"u8, "takes " + PropFile.MostVariants + " variants, so the rest are left out.");
                break;
            }

            PropVariant variant = new PropVariant();
            variant.Name = item.Text("name"u8, string.Empty);
            variant.Files = new string[file.Looks.Length];
            Array.Fill(variant.Files, string.Empty);
            FieldReader looks = item.Inside("looks"u8);
            if (looks.IsObject)
            {
                foreach (JsonProperty property in looks.Data.EnumerateObject())
                {
                    int look = file.FindLook(property.Name);
                    string? material = null;
                    if (property.Value.ValueKind == JsonValueKind.String)
                    {
                        material = property.Value.GetString();
                    }

                    if (look < 0 || material is null)
                    {
                        looks.TellWhole("name a look '" + property.Name + "' the file has not, or no material for it.");
                        continue;
                    }

                    variant.Files[look] = material;
                }
            }

            variants.Add(variant);
        }

        return variants.ToArray();
    }

    private static PropPart[] ReadParts(FieldReader fields, PropFile file, PropMatterTable matter)
    {
        JsonElement list;
        if (!fields.TryGetList("parts"u8, out list))
        {
            return Array.Empty<PropPart>();
        }

        List<PropPart> parts = new List<PropPart>();
        List<int> parents = new List<int>();
        List<int> leaders = new List<int>();
        PropShapes shapes = new PropShapes();
        int number = 0;
        foreach (JsonElement data in list.EnumerateArray())
        {
            FieldReader item = fields.Over(data, fields.Where + "'s part " + number);
            number++;
            PropPart part;
            if (!item.IsObject || !TryReadShape(item, shapes, out part))
            {
                continue;
            }

            if (parts.Count == PropFile.MostParts)
            {
                fields.Tell("parts"u8, "takes " + PropFile.MostParts + " parts, so the rest are left out.");
                break;
            }

            part.Id = item.Int("id"u8, number, 1, 1000);
            if (FindId(parts, part.Id) >= 0)
            {
                item.Tell("id"u8, "is another part's too, so the part is left out.");
                continue;
            }

            part.Name = item.Text("name"u8, "Part." + part.Id);
            ReadPlace(item, ref part);
            string look = item.Text("look"u8, file.Looks[0].Name);
            part.Look = file.FindLook(look);
            if (part.Look < 0)
            {
                item.Tell("look"u8, "names no look of the file, so it takes the first.");
                part.Look = 0;
            }

            part.Matter = ReadMatter(item, matter, -1);
            part.IsSolid = item.Switch("solid"u8, true);
            int leader;
            part.Joint = ReadJoint(item, out leader);
            parents.Add(item.Int("parent"u8, 0, 0, 1000));
            leaders.Add(leader);
            parts.Add(part);
        }

        PropPart[] read = parts.ToArray();
        for (int i = 0; i < read.Length; i++)
        {
            read[i].Parent = FindId(parts, parents[i]);
            read[i].Joint.Leader = FindId(parts, leaders[i]);
            bool isLost = parents[i] != 0 && read[i].Parent < 0;
            if (isLost || read[i].Parent >= i)
            {
                fields.Tell("parts"u8, "have a part '" + read[i].Name + "' on no part before it, so it is on the prop itself.");
                read[i].Parent = -1;
            }

            if (read[i].Joint.Drive == PropDriveType.Follows && read[i].Joint.Leader < 0)
            {
                fields.Tell("parts"u8, "have a part '" + read[i].Name + "' that follows no part there is, so it opens by itself.");
                read[i].Joint.Drive = PropDriveType.Toggle;
            }
        }

        return read;
    }

    private static int FindId(List<PropPart> parts, int id)
    {
        for (int i = 0; i < parts.Count; i++)
        {
            if (parts[i].Id == id)
            {
                return i;
            }
        }

        return -1;
    }

    private static bool TryReadShape(FieldReader fields, PropShapes shapes, out PropPart part)
    {
        part = new PropPart();
        part.Lathe = Array.Empty<Vector2>();
        Span<float> size = stackalloc float[3];
        JsonElement value;
        if (fields.TryGet("box"u8, out value))
        {
            if (!fields.Numbers("box"u8, size) || !IsWithin(size))
            {
                fields.Tell("box"u8, "takes a width, a height and a depth of 2 mm to 20 m, so the part is left out.");
                return false;
            }

            part.ShapeType = PropShapeType.Box;
            part.Size = new Vector3(size);
            part.Bevel = fields.Number("bevel"u8, 0, 0, 1);
            part.Shape = shapes.MakeBox(part.Size, part.Bevel);
            return true;
        }

        if (fields.TryGet("wedge"u8, out value))
        {
            if (!fields.Numbers("wedge"u8, size) || !IsWithin(size))
            {
                fields.Tell("wedge"u8, "takes a width, a height and a depth of 2 mm to 20 m, so the part is left out.");
                return false;
            }

            part.ShapeType = PropShapeType.Wedge;
            part.Size = new Vector3(size);
            part.Shape = Solid.Wedge(part.Size);
            return true;
        }

        if (fields.TryGet("cylinder"u8, out value))
        {
            if (!fields.Numbers("cylinder"u8, size) || !IsWithin(size.Slice(0, 2)) || !(size[2] >= 3) || !(size[2] <= MostSides))
            {
                fields.Tell("cylinder"u8, "takes a radius and a height of 2 mm to 20 m and 3 to 48 sides, so the part is left out.");
                return false;
            }

            part.ShapeType = PropShapeType.Cylinder;
            part.Size = new Vector3(size[0], size[1], 0);
            part.Sides = (int)size[2];
            part.Shape = Solid.Cylinder(size[0], size[1], part.Sides);
            return true;
        }

        if (fields.TryGetList("lathe"u8, out value))
        {
            return TryReadLathe(fields, value, shapes, ref part);
        }

        fields.Skip("points"u8);
        fields.Skip("faces"u8);
        Solid? solid;
        string problem;
        if (!SolidJson.TryRead(fields.Data, out solid, out problem) || !solid!.IsClosed)
        {
            fields.TellWhole("has no box, wedge, cylinder or lathe and no closed points and faces, so it is left out.");
            return false;
        }

        part.Shape = solid;
        return true;
    }

    private static bool TryReadLathe(FieldReader fields, JsonElement list, PropShapes shapes, ref PropPart part)
    {
        List<Vector2> outline = new List<Vector2>();
        Span<float> pair = stackalloc float[2];
        bool isWhole = true;
        foreach (JsonElement data in list.EnumerateArray())
        {
            isWhole &= FieldReader.TryReadNumbers(data, pair) && pair[0] >= 0 && pair[0] <= MostSize;
            bool rises = outline.Count == 0 || pair[1] >= outline[outline.Count - 1].Y;
            isWhole &= rises;
            outline.Add(new Vector2(MathF.Max(pair[0], 0.001f), pair[1]));
        }

        if (!isWhole || outline.Count < 2 || outline.Count > MostRings)
        {
            fields.Tell("lathe"u8, "takes 2 to 24 points of a radius and a height, from its foot up, so the part is left out.");
            return false;
        }

        part.ShapeType = PropShapeType.Lathe;
        part.Lathe = outline.ToArray();
        part.Sides = fields.Int("sides"u8, 16, 3, MostSides);
        part.Wall = fields.Number("wall"u8, 0, 0, 0.2f);
        part.Shape = shapes.MakeLathe(part.Lathe, part.Sides, part.Wall);
        return true;
    }

    private static bool IsWithin(ReadOnlySpan<float> numbers)
    {
        for (int i = 0; i < numbers.Length; i++)
        {
            if (!(numbers[i] >= LeastSize) || !(numbers[i] <= MostSize))
            {
                return false;
            }
        }

        return true;
    }

    private static void ReadPlace(FieldReader fields, ref PropPart part)
    {
        Vector3 position = fields.Vector("position"u8, Vector3.Zero);
        Quaternion rotation = fields.Rotation("rotation"u8, Quaternion.Identity);
        part.Place = Matrix4x4.CreateFromQuaternion(rotation);
        part.Place.Translation = position;
    }

    // Angles are written in degrees and kept in radians.
    private static PropJoint ReadJoint(FieldReader part, out int leader)
    {
        PropJoint joint = new PropJoint();
        joint.Leader = -1;
        leader = 0;
        FieldReader fields = part.Inside("joint"u8);
        if (!fields.IsObject)
        {
            return joint;
        }

        joint.Type = (PropJointType)fields.Word("type"u8, JointNames, (int)PropJointType.Hinge);
        joint.Drive = (PropDriveType)fields.Word("drive"u8, DriveNames, 0);
        joint.Axis = fields.Vector("axis"u8, Vector3.UnitY);
        joint.Friction = fields.Number("friction"u8, -1, -1, 100000);
        joint.Spring = fields.Number("spring"u8, 0, 0, 10);
        leader = fields.Int("leader"u8, 0, 0, 1000);
        float length = joint.Axis.Length();
        if (length < 1e-6f)
        {
            fields.Tell("axis"u8, "has no length, so it is upright.");
            joint.Axis = Vector3.UnitY;
            length = 1;
        }

        joint.Axis /= length;
        float unit = 1;
        float most = MostSize;
        float speed = 0.5f;
        if (joint.Type == PropJointType.Hinge)
        {
            joint.Point = fields.Vector("point"u8, Vector3.Zero);
            unit = MathF.PI / 180;
            most = 180;
            speed = 90;
        }

        float least = fields.Number("min"u8, 0, -most, 0);
        float farthest = fields.Number("max"u8, 0, 0, most);
        if (least == 0 && farthest == 0)
        {
            least = -most;
            farthest = most;
        }

        float open = farthest;
        if (farthest == 0)
        {
            open = least;
        }

        joint.Min = least * unit;
        joint.Max = farthest * unit;
        joint.Open = fields.Number("open"u8, open, least, farthest) * unit;
        joint.Speed = fields.Number("speed"u8, speed, 0.01f, 2000) * unit;
        return joint;
    }

    private static PropHelper[] ReadHelpers(FieldReader fields, PropFile file)
    {
        JsonElement list;
        if (!fields.TryGetList("helpers"u8, out list))
        {
            return Array.Empty<PropHelper>();
        }

        List<PropHelper> helpers = new List<PropHelper>();
        foreach (JsonElement data in list.EnumerateArray())
        {
            FieldReader item = fields.Over(data, fields.Where + "'s helper " + helpers.Count);
            if (!item.IsObject)
            {
                continue;
            }

            if (helpers.Count == PropFile.MostHelpers)
            {
                fields.Tell("helpers"u8, "takes " + PropFile.MostHelpers + " helpers, so the rest are left out.");
                break;
            }

            PropHelper helper = ReadHelper(item, file);
            helpers.Add(helper);
        }

        return helpers.ToArray();
    }

    private static PropHelper ReadHelper(FieldReader fields, PropFile file)
    {
        PropHelper helper = new PropHelper();
        helper.Name = fields.Text("name"u8, string.Empty);
        helper.Type = (PropHelperType)fields.Word("type"u8, HelperNames, (int)PropHelperType.Place);
        helper.Position = fields.Vector("position"u8, Vector3.Zero);
        helper.Rotation = fields.Rotation("rotation"u8, Quaternion.Identity);
        helper.Part = -1;
        helper.GlowLook = -1;
        helper.GlowFile = string.Empty;
        helper.Sound = string.Empty;
        helper.Parameter = string.Empty;
        string part = fields.Text("part"u8, string.Empty);
        if (part.Length > 0)
        {
            helper.Part = file.FindPart(part);
            if (helper.Part < 0)
            {
                fields.Tell("part"u8, "names no part, so it rides on the prop itself.");
            }
        }

        if (helper.Type == PropHelperType.Sound)
        {
            helper.Sound = fields.Text("sound"u8, string.Empty);
            helper.While = (PropWhileType)fields.Word("while"u8, WhileNames, 0);
        }
        else if (helper.Type == PropHelperType.Seat)
        {
            helper.Parameter = fields.Text("parameter"u8, SeatParameter);
        }
        else if (helper.Type == PropHelperType.Light)
        {
            helper.Color = fields.Vector("color"u8, Vector3.One);
            helper.Intensity = fields.Number("intensity"u8, 4, 0, 1000);
            helper.Range = fields.Number("range"u8, 5, 0.1f, 60);
            helper.Cone = fields.Number("cone"u8, 0, 0, 80);
            helper.Shadows = fields.Switch("shadows"u8, false);
            helper.IsOn = fields.Switch("on"u8, true);
            helper.Flicker = fields.Number("flicker"u8, 0, 0, 1);
            FieldReader glow = fields.Inside("glow"u8);
            if (glow.IsObject)
            {
                string look = glow.Text("look"u8, string.Empty);
                helper.GlowLook = file.FindLook(look);
                helper.GlowFile = glow.Text("file"u8, string.Empty);
                if (helper.GlowLook < 0)
                {
                    glow.Tell("look"u8, "names no look of the file, so nothing glows.");
                }
            }
        }

        return helper;
    }

    private static PropBreak? ReadBreak(FieldReader root, PropFile file)
    {
        FieldReader fields = root.Inside("break"u8);
        if (!fields.IsObject)
        {
            return null;
        }

        PropBreak how = new PropBreak();
        how.Type = (PropBreakType)fields.Word("type"u8, BreakNames, 0);
        how.Speed = fields.Number("speed"u8, 0, 0, 50);
        how.Pieces = fields.Int("pieces"u8, 4, 2, 24);
        how.Layers = fields.Int("layers"u8, 2, 1, 4);
        how.Seed = fields.Int("seed"u8, 1, 1, 1000000);
        List<string> names = new List<string>();
        fields.Texts("parts"u8, names);
        List<int> parts = new List<int>();
        for (int i = 0; i < names.Count; i++)
        {
            int part = file.FindPart(names[i]);
            if (part < 0 || file.FindMoving(part) >= 0)
            {
                fields.Tell("parts"u8, "name '" + names[i] + "', which is no part that stands still in the prop.");
                continue;
            }

            parts.Add(part);
        }

        how.Parts = parts.ToArray();
        return how;
    }
}
