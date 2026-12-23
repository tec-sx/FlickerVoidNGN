using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using Straylight.Framework.Reading;

namespace Straylight.Extensions.Architect.Plans;

/// <summary>
/// Reads and writes a building's plan as its scene row: <c>{ "wall": 0.3, "floor": 0.2, "material": "Materials/Plaster.slmat", "storeys": [ { "level": 0, "height": 3,
/// "ceiling": false, "corners": [ { "id": 1, "x": 0, "z": 0 } ], "walls": [ { "id": 5, "from": 1, "to": 2, "outside": true,
/// "thickness": 0.15, "height": 1.2, "bulge": 0.8, "segments": 10 } ], "openings": [ { "id": 11, "wall": 5, "along": 2.1, "width": 1, "height": 2.1, "anchor":
/// "bottom", "lift": 0, "corners": [1, 1, 0, 0], "fitting": "&lt;id&gt;" } ], "rooms": [ { "name": "Hall", "x": 3, "z": 2.5,
/// "ambient": 0.2, "outsideMuted": 0.8 } ], "pillars": [ { "id": 20, "x": 1, "z": 2, "size": 0.4, "round": true } ], "cornerPillars":
/// true, "cornerPillarSize": 0.5 } ] }</c>, its stairs, holes, lifts, roofs and site as <see cref="PlanPieceJson"/> has them. Storeys
/// are put in order from the lowest and stand on each other; a level that says otherwise is told. A corner is a plain number (a round corner of that size) or <c>{ "size":
/// [across, up], "profile": "pointed", "amount": 1 }</c>. What is left out takes its default, and a part that can't be read is told and left out.
/// </summary>
public static class PlanJson
{
    public static readonly string[] Anchors = new string[] { "bottom", "top", "free" };
    public static readonly string[] Profiles = new string[] { "round", "pointed", "straight", "scooped" };
    public static readonly string[] Motions = new string[] { "swing", "slide" };
    public static readonly string[] Hinges = new string[] { "left", "right", "top" };
    public static readonly string[] Slides = new string[] { "left", "right", "up" };
    public static readonly string[] Opens = new string[] { "out", "in" };

    /// <summary>The longest a wall, opening or part is, and the farthest a corner lies from the building's middle, in metres.</summary>
    public const float MostLength = 1000;

    /// <summary>The storeys one building has at most.</summary>
    public const int MostStoreys = 16;

    private const float Thinnest = 0.01f;
    private const int MostId = 65535;

    /// <summary>The whole plan in the value for tools that write it again, or false with the first thing wrong in it.</summary>
    public static bool TryRead(JsonElement value, out BuildingPlan plan, out string problem)
    {
        List<string> problems = new List<string>();
        FieldReader row = FieldReader.ForFile(value, "its building", problems);
        plan = Read(row);
        return IsWhole(value, "its building is not an object.", problems, out problem);
    }

    /// <summary>The whole look in the value, as <see cref="TryRead"/> reads a plan.</summary>
    public static bool TryReadLook(JsonElement value, PlanOpening into, out string problem)
    {
        List<string> problems = new List<string>();
        FieldReader row = FieldReader.ForFile(value, "its fitting", problems);
        ReadLook(row, into);
        return IsWhole(value, "its fitting is not an object.", problems, out problem);
    }

    private static bool IsWhole(JsonElement value, string notAnObject, List<string> problems, out string problem)
    {
        problem = string.Empty;
        if (value.ValueKind != JsonValueKind.Object)
        {
            problem = notAnObject;
            return false;
        }

        if (problems.Count > 0)
        {
            problem = problems[0];
            return false;
        }

        return true;
    }

    /// <summary>The plan in the row; what is wrong in it is told, and a storey, wall or opening that can't stand is left out.</summary>
    public static BuildingPlan Read(FieldReader row)
    {
        BuildingPlan plan = new BuildingPlan();
        plan.Wall = row.Number("wall"u8, plan.Wall, Thinnest, MostLength);
        plan.Floor = row.Number("floor"u8, plan.Floor, Thinnest, MostLength);
        plan.Material = row.Text("material"u8, string.Empty);
        plan.InsideMaterial = row.Text("insideMaterial"u8, string.Empty);
        plan.FloorMaterial = row.Text("floorMaterial"u8, string.Empty);
        plan.TrimMaterial = row.Text("trimMaterial"u8, string.Empty);
        PlanPieceJson.ReadSite(row, plan.Site);
        JsonElement storeys;
        if (!row.TryGetList("storeys"u8, out storeys))
        {
            return plan;
        }

        foreach (JsonElement value in storeys.EnumerateArray())
        {
            FieldReader fields = row.Over(value, "building's storey");
            if (fields.IsObject)
            {
                PlanStorey storey = ReadStorey(fields);
                int id = fields.Int("id"u8, plan.Storeys.Count, 0, MostId);
                AddStorey(row, plan, storey, id);
            }
        }

        Stack(row, plan);
        PlanPieceJson.ReadPieces(row, plan);
        return plan;
    }

    // Puts the storey in its place by its level, its id its own; one more than a building has is told and left out.
    private static void AddStorey(FieldReader row, BuildingPlan plan, PlanStorey storey, int id)
    {
        int count = plan.Storeys.Count;
        if (count == MostStoreys)
        {
            row.Tell("storeys"u8, "are more than 16, so 16 are made.");
            return;
        }

        storey.Id = id;
        while (plan.IndexOf(storey.Id) >= 0)
        {
            storey.Id++;
        }

        if (storey.Id != id)
        {
            row.Tell("storeys"u8, "have the id " + id + " twice; the second takes " + storey.Id + ".");
        }

        int at = count;
        while (at > 0 && plan.Storeys[at - 1].Level > storey.Level)
        {
            at--;
        }

        plan.Storeys.Insert(at, storey);
    }

    private static void Stack(FieldReader row, BuildingPlan plan)
    {
        for (int i = 1; i < plan.Storeys.Count; i++)
        {
            float level = plan.Storeys[i].Level;
            float stacked = plan.GetStacked(i);
            if (MathF.Abs(level - stacked) > 0.001f)
            {
                string stands = level.ToString("0.###", CultureInfo.InvariantCulture);
                string ends = stacked.ToString("0.###", CultureInfo.InvariantCulture);
                row.Tell("storeys"u8, "have " + plan.GetName(i) + " at " + stands + " m, but the storey under it ends at " + ends + " m; it is set on it.");
            }

            plan.Storeys[i].Level = stacked;
        }
    }

    private static void WriteMaterial(Utf8JsonWriter writer, string key, string path)
    {
        if (path.Length > 0)
        {
            writer.WriteString(key, path);
        }
    }

    public static void Write(Utf8JsonWriter writer, BuildingPlan plan)
    {
        writer.WriteStartObject();
        writer.WriteNumber("wall", plan.Wall);
        writer.WriteNumber("floor", plan.Floor);
        WriteMaterial(writer, "material", plan.Material);
        WriteMaterial(writer, "insideMaterial", plan.InsideMaterial);
        WriteMaterial(writer, "floorMaterial", plan.FloorMaterial);
        WriteMaterial(writer, "trimMaterial", plan.TrimMaterial);

        PlanPieceJson.WriteSite(writer, plan.Site);
        writer.WriteStartArray("storeys");
        for (int i = 0; i < plan.Storeys.Count; i++)
        {
            WriteStorey(writer, plan.Storeys[i], i);
        }

        writer.WriteEndArray();
        PlanPieceJson.WritePieces(writer, plan);
        writer.WriteEndObject();
    }

    private static PlanStorey ReadStorey(FieldReader fields)
    {
        PlanStorey storey = new PlanStorey();
        storey.Name = fields.Text("name"u8, string.Empty);
        storey.Level = fields.Number("level"u8, storey.Level, -MostLength, MostLength);
        storey.Height = fields.Number("height"u8, storey.Height, Thinnest, MostLength);
        storey.Ceiling = fields.Switch("ceiling"u8, storey.Ceiling);
        storey.CornerPillars = fields.Switch("cornerPillars"u8, storey.CornerPillars);
        storey.CornerPillarSize = fields.Number("cornerPillarSize"u8, storey.CornerPillarSize, PlanPillar.MinimumSize, MostLength);
        JsonElement list;
        if (fields.TryGetList("corners"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                FieldReader corner = fields.Over(item, "building's corner");
                if (corner.IsObject)
                {
                    int id = corner.Int("id"u8, 0);
                    float x = ReadPlace(corner, "x"u8);
                    float z = ReadPlace(corner, "z"u8);
                    storey.Corners.Add(new PlanCorner(id, x, z));
                }
            }
        }

        if (fields.TryGetList("walls"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                FieldReader wall = fields.Over(item, "building's wall");
                ReadWall(wall, storey);
            }
        }

        if (fields.TryGetList("openings"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                FieldReader opening = fields.Over(item, "building's opening");
                ReadOpening(opening, storey);
            }
        }

        if (fields.TryGetList("rooms"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                FieldReader read = fields.Over(item, "building's room");
                if (read.IsObject)
                {
                    string name = read.Text("name"u8, string.Empty);
                    float x = ReadPlace(read, "x"u8);
                    float z = ReadPlace(read, "z"u8);
                    PlanRoom room = new PlanRoom(name, x, z);
                    room.Ambient = read.Number("ambient"u8, room.Ambient, 0, 1);
                    room.OutsideMuted = read.Number("outsideMuted"u8, room.OutsideMuted, 0, 1);
                    room.Reverb = read.Number("reverb"u8, room.Reverb, 0, 1);
                    storey.Rooms.Add(room);
                }
            }
        }

        if (fields.TryGetList("pillars"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                FieldReader read = fields.Over(item, "building's pillar");
                if (read.IsObject)
                {
                    int id = read.Int("id"u8, 0);
                    float x = ReadPlace(read, "x"u8);
                    float z = ReadPlace(read, "z"u8);
                    PlanPillar pillar = new PlanPillar(id, x, z);
                    pillar.Size = read.Number("size"u8, pillar.Size, PlanPillar.MinimumSize, MostLength);
                    pillar.Round = read.Switch("round"u8, false);
                    storey.Pillars.Add(pillar);
                }
            }
        }

        PlanPieceJson.ReadStorey(fields, storey);
        return storey;
    }

    private static float ReadPlace(FieldReader fields, ReadOnlySpan<byte> name)
    {
        return fields.Number(name, 0, -MostLength, MostLength);
    }

    private static void ReadWall(FieldReader fields, PlanStorey storey)
    {
        if (!fields.IsObject)
        {
            return;
        }

        int id = fields.Int("id"u8, 0);
        int from = fields.Int("from"u8, 0);
        int to = fields.Int("to"u8, 0);
        bool outside = fields.Switch("outside"u8, false);
        PlanWall wall = new PlanWall(id, from, to, outside);
        wall.Thickness = fields.Number("thickness"u8, 0, 0, MostLength);
        wall.Height = fields.Number("height"u8, 0, 0, MostLength);
        wall.Bulge = fields.Number("bulge"u8, 0, -MostLength, MostLength);
        wall.Segments = fields.Int("segments"u8, PlanWall.DefaultSegments, PlanWall.MinimumSegments, PlanWall.MaximumSegments);
        if (storey.FindCorner(from) is null || storey.FindCorner(to) is null || from == to)
        {
            fields.Tell("id"u8, id + " does not run between two of its storey's corners, so the wall is left out.");
            return;
        }

        storey.Walls.Add(wall);
    }

    private static void ReadOpening(FieldReader fields, PlanStorey storey)
    {
        if (!fields.IsObject)
        {
            return;
        }

        int id = fields.Int("id"u8, 0);
        int wall = fields.Int("wall"u8, 0);
        float along = ReadPlace(fields, "along"u8);
        PlanOpening opening = new PlanOpening(id, wall, along);
        ReadLook(fields, opening);
        opening.Fitting = fields.Id("fitting"u8);
        if (storey.FindWall(wall) is null)
        {
            fields.Tell("id"u8, id + " is in no wall of its storey, so the opening is left out.");
            return;
        }

        storey.Openings.Add(opening);
    }

    /// <summary>An opening's size, anchor, lift, corners, frame, glass and door, as a plan's opening and a fitting's row write them.</summary>
    public static void ReadLook(FieldReader fields, PlanOpening into)
    {
        into.Width = fields.Number("width"u8, into.Width, Thinnest, MostLength);
        into.Height = fields.Number("height"u8, into.Height, Thinnest, MostLength);
        into.Lift = fields.Number("lift"u8, 0, 0, MostLength);
        into.Anchor = (OpeningAnchorType)fields.Word("anchor"u8, Anchors, (int)into.Anchor);
        ReadCorners(fields, into.Corners);
        into.Frame = fields.Number("frame"u8, 0, 0, MostLength);
        into.Glass = fields.Switch("glass"u8, false);
        into.Window = fields.Switch("window"u8, into.Glass);
        JsonElement value;
        into.HasLook = fields.TryGet("frame"u8, out value) || fields.TryGet("glass"u8, out value);
        into.Door = null;
        FieldReader door = fields.Inside("door"u8);
        if (door.IsObject)
        {
            into.HasLook = true;
            into.Door = ReadDoor(door);
        }
    }

    /// <summary>The look <see cref="ReadLook"/> reads; the frame, glass and door only when the opening has a look of its own.</summary>
    public static void WriteLook(Utf8JsonWriter writer, PlanOpening opening)
    {
        writer.WriteNumber("width", opening.Width);
        writer.WriteNumber("height", opening.Height);
        writer.WriteString("anchor", Anchors[(int)opening.Anchor]);
        if (opening.Anchor == OpeningAnchorType.Free)
        {
            writer.WriteNumber("lift", opening.Lift);
        }

        WriteCorners(writer, opening.Corners);
        if (!opening.HasLook)
        {
            return;
        }

        writer.WriteNumber("frame", opening.Frame);
        writer.WriteBoolean("window", opening.Window);
        writer.WriteBoolean("glass", opening.Glass);
        if (opening.Door is not null)
        {
            WriteDoor(writer, opening.Door);
        }
    }

    private static PlanDoor ReadDoor(FieldReader fields)
    {
        PlanDoor door = new PlanDoor();
        door.Double = fields.Int("leaves"u8, 1, 1, 2) == 2;
        door.Motion = (DoorMotionType)fields.Word("motion"u8, Motions, 0);
        door.Hinge = (DoorHingeType)fields.Word("hinge"u8, Hinges, (int)DoorHingeType.Right);
        door.Slide = (DoorSlideType)fields.Word("slide"u8, Slides, 0);
        door.Outward = fields.Word("opens"u8, Opens, 0) == 0;
        door.Angle = fields.Number("angle"u8, door.Angle, 1, 179);
        door.Thickness = fields.Number("thickness"u8, door.Thickness, Thinnest, MostLength);
        door.Margin = fields.Number("margin"u8, door.Margin, 0, MostLength);
        door.HandleHeight = fields.Number("handleHeight"u8, door.HandleHeight, 0, MostLength);
        door.HandleInset = fields.Number("handleInset"u8, door.HandleInset, 0, MostLength);
        door.WindowWidth = fields.Number("windowWidth"u8, 0, 0, MostLength);
        door.WindowHeight = fields.Number("windowHeight"u8, door.WindowHeight, Thinnest, MostLength);
        door.WindowFrom = fields.Number("windowFrom"u8, door.WindowFrom, 0, MostLength);
        door.Glass = fields.Switch("windowGlass"u8, true);
        return door;
    }

    private static void WriteDoor(Utf8JsonWriter writer, PlanDoor door)
    {
        writer.WriteStartObject("door");
        int leaves = 1;
        if (door.Double)
        {
            leaves = 2;
        }

        writer.WriteNumber("leaves", leaves);
        writer.WriteString("motion", Motions[(int)door.Motion]);
        writer.WriteString("hinge", Hinges[(int)door.Hinge]);
        writer.WriteString("slide", Slides[(int)door.Slide]);
        string opens = Opens[1];
        if (door.Outward)
        {
            opens = Opens[0];
        }

        writer.WriteString("opens", opens);
        writer.WriteNumber("angle", door.Angle);
        writer.WriteNumber("thickness", door.Thickness);
        writer.WriteNumber("margin", door.Margin);
        writer.WriteNumber("handleHeight", door.HandleHeight);
        writer.WriteNumber("handleInset", door.HandleInset);
        writer.WriteNumber("windowWidth", door.WindowWidth);
        writer.WriteNumber("windowHeight", door.WindowHeight);
        writer.WriteNumber("windowFrom", door.WindowFrom);
        writer.WriteBoolean("windowGlass", door.Glass);
        writer.WriteEndObject();
    }

    // Four corners, each a number (round, of that size) or an object; one that can't be read stays square.
    private static void ReadCorners(FieldReader fields, OpeningCorner[] into)
    {
        JsonElement corners;
        if (!fields.TryGetList("corners"u8, out corners))
        {
            return;
        }

        if (corners.GetArrayLength() != PlanOpening.CornerCount)
        {
            fields.Tell("corners"u8, "are not a list of four, so they are left out.");
            return;
        }

        int index = 0;
        foreach (JsonElement corner in corners.EnumerateArray())
        {
            into[index] = ReadCorner(fields, corner);
            index++;
        }
    }

    private static OpeningCorner ReadCorner(FieldReader fields, JsonElement corner)
    {
        OpeningCorner read = new OpeningCorner(0, 0, CornerProfileType.Round, 0);
        if (corner.ValueKind == JsonValueKind.Number)
        {
            float size;
            if (!FieldReader.TryReadNumber(corner, out size) || size < 0 || size > MostLength)
            {
                fields.Tell("corners"u8, "have a size that is not from 0 to 1000, so that corner is square.");
                return read;
            }

            return OpeningCorner.Round(size);
        }

        FieldReader part = fields.Over(corner, "opening's corner");
        Span<float> sizes = stackalloc float[2];
        if (part.Numbers("size"u8, sizes))
        {
            read.Across = Math.Clamp(sizes[0], 0, MostLength);
            read.Up = Math.Clamp(sizes[1], 0, MostLength);
        }

        read.Profile = (CornerProfileType)part.Word("profile"u8, Profiles, 0);
        read.Amount = part.Number("amount"u8, 0, 0, MostLength);
        return read;
    }

    public static void WriteCorners(Utf8JsonWriter writer, OpeningCorner[] corners)
    {
        writer.WriteStartArray("corners");
        for (int i = 0; i < corners.Length; i++)
        {
            OpeningCorner corner = corners[i];
            if (corner.IsPlain)
            {
                writer.WriteNumberValue(corner.Across);
                continue;
            }

            writer.WriteStartObject();
            writer.WriteStartArray("size");
            writer.WriteNumberValue(corner.Across);
            writer.WriteNumberValue(corner.Up);
            writer.WriteEndArray();
            writer.WriteString("profile", Profiles[(int)corner.Profile]);
            if (corner.Profile == CornerProfileType.Pointed)
            {
                writer.WriteNumber("amount", corner.Amount);
            }

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    // A storey's id is written when it is not its place in the list, which is what it takes without one.
    internal static void WriteStorey(Utf8JsonWriter writer, PlanStorey storey, int index)
    {
        writer.WriteStartObject();
        if (storey.Id != index)
        {
            writer.WriteNumber("id", storey.Id);
        }

        if (storey.Name.Length > 0)
        {
            writer.WriteString("name", storey.Name);
        }

        writer.WriteNumber("level", storey.Level);
        writer.WriteNumber("height", storey.Height);
        if (storey.Ceiling)
        {
            writer.WriteBoolean("ceiling", true);
        }

        if (storey.CornerPillars)
        {
            writer.WriteBoolean("cornerPillars", true);
        }

        if (storey.CornerPillarSize != PlanStorey.DefaultCornerPillarSize)
        {
            writer.WriteNumber("cornerPillarSize", storey.CornerPillarSize);
        }

        writer.WriteStartArray("corners");
        for (int i = 0; i < storey.Corners.Count; i++)
        {
            PlanCorner corner = storey.Corners[i];
            writer.WriteStartObject();
            writer.WriteNumber("id", corner.Id);
            writer.WriteNumber("x", corner.X);
            writer.WriteNumber("z", corner.Z);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteStartArray("walls");
        for (int i = 0; i < storey.Walls.Count; i++)
        {
            PlanWall wall = storey.Walls[i];
            writer.WriteStartObject();
            writer.WriteNumber("id", wall.Id);
            writer.WriteNumber("from", wall.From);
            writer.WriteNumber("to", wall.To);
            if (wall.Outside)
            {
                writer.WriteBoolean("outside", true);
            }

            if (wall.Thickness > 0)
            {
                writer.WriteNumber("thickness", wall.Thickness);
            }

            if (wall.Height > 0)
            {
                writer.WriteNumber("height", wall.Height);
            }

            if (wall.IsArc)
            {
                writer.WriteNumber("bulge", wall.Bulge);
            }

            if (wall.Segments != PlanWall.DefaultSegments)
            {
                writer.WriteNumber("segments", wall.Segments);
            }

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteStartArray("openings");
        for (int i = 0; i < storey.Openings.Count; i++)
        {
            WriteOpening(writer, storey.Openings[i]);
        }

        writer.WriteEndArray();
        writer.WriteStartArray("rooms");
        for (int i = 0; i < storey.Rooms.Count; i++)
        {
            PlanRoom room = storey.Rooms[i];
            writer.WriteStartObject();
            writer.WriteString("name", room.Name);
            writer.WriteNumber("x", room.X);
            writer.WriteNumber("z", room.Z);
            if (room.Ambient != PlanRoom.DefaultAmbient)
            {
                writer.WriteNumber("ambient", room.Ambient);
            }

            if (room.OutsideMuted != PlanRoom.DefaultOutsideMuted)
            {
                writer.WriteNumber("outsideMuted", room.OutsideMuted);
            }

            if (room.Reverb != PlanRoom.DefaultReverb)
            {
                writer.WriteNumber("reverb", room.Reverb);
            }

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        if (storey.Pillars.Count > 0)
        {
            writer.WriteStartArray("pillars");
            for (int i = 0; i < storey.Pillars.Count; i++)
            {
                PlanPillar pillar = storey.Pillars[i];
                writer.WriteStartObject();
                writer.WriteNumber("id", pillar.Id);
                writer.WriteNumber("x", pillar.X);
                writer.WriteNumber("z", pillar.Z);
                if (pillar.Size != PlanPillar.DefaultSize)
                {
                    writer.WriteNumber("size", pillar.Size);
                }

                if (pillar.Round)
                {
                    writer.WriteBoolean("round", true);
                }

                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        PlanPieceJson.WriteStorey(writer, storey);
        writer.WriteEndObject();
    }

    private static void WriteOpening(Utf8JsonWriter writer, PlanOpening opening)
    {
        writer.WriteStartObject();
        writer.WriteNumber("id", opening.Id);
        writer.WriteNumber("wall", opening.Wall);
        writer.WriteNumber("along", opening.Along);
        WriteLook(writer, opening);
        if (!opening.Fitting.IsNone)
        {
            string id = opening.Fitting.ToString();
            writer.WriteString("fitting", id);
        }

        writer.WriteEndObject();
    }
}
