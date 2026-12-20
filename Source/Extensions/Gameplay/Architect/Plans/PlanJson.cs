using System;
using System.Text.Json;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Gameplay.Architect.Plans;

/// <summary>
/// Reads and writes a building's plan as its scene row: <c>{ "wall": 0.3, "floor": 0.2, "material": "Materials/Plaster.slmat", "storeys": [ { "level": 0, "height": 3,
/// "ceiling": false, "corners": [ { "id": 1, "x": 0, "z": 0 } ], "walls": [ { "id": 5, "from": 1, "to": 2, "outside": true,
/// "thickness": 0.15, "height": 1.2, "bulge": 0.8, "segments": 10 } ], "openings": [ { "id": 11, "wall": 5, "along": 2.1, "width": 1, "height": 2.1, "anchor":
/// "bottom", "lift": 0, "corners": [1, 1, 0, 0], "fitting": "&lt;id&gt;" } ], "rooms": [ { "name": "Hall", "x": 3, "z": 2.5,
/// "ambient": 0.2, "outsideMuted": 0.8 } ], "pillars": [ { "id": 20, "x": 1, "z": 2, "size": 0.4, "round": true } ], "cornerPillars":
/// true, "cornerPillarSize": 0.5 } ] }</c>. A corner is a plain number (a round corner of that size) or <c>{ "size":
/// [across, up], "profile": "pointed", "amount": 1 }</c>. What is left out takes its default.
/// </summary>
public static class PlanJson
{
    public static readonly string[] Anchors = new string[] { "bottom", "top", "free" };
    public static readonly string[] Profiles = new string[] { "round", "pointed", "straight", "scooped" };
    public static readonly string[] Motions = new string[] { "swing", "slide" };
    public static readonly string[] Hinges = new string[] { "left", "right", "top" };
    public static readonly string[] Slides = new string[] { "left", "right", "up" };
    public static readonly string[] Opens = new string[] { "out", "in" };

    private static readonly JsonElement EmptyList = MakeEmptyList();

    /// <summary>The plan in the row, or false with what is wrong.</summary>
    public static bool TryRead(JsonElement row, out BuildingPlan plan, out string problem)
    {
        plan = new BuildingPlan();
        problem = string.Empty;
        if (row.ValueKind != JsonValueKind.Object)
        {
            problem = "its building is not an object.";
            return false;
        }

        plan.Wall = ReadNumber(row, "wall"u8, plan.Wall);
        plan.Floor = ReadNumber(row, "floor"u8, plan.Floor);
        plan.Material = ReadText(row, "material"u8);
        if (plan.Wall <= 0 || plan.Floor <= 0)
        {
            problem = "its building's wall and floor are not thicker than zero.";
            return false;
        }

        JsonElement storeys;
        if (!row.TryGetProperty("storeys"u8, out storeys))
        {
            return true;
        }

        if (storeys.ValueKind != JsonValueKind.Array)
        {
            problem = "its building's storeys are not a list.";
            return false;
        }

        foreach (JsonElement value in storeys.EnumerateArray())
        {
            PlanStorey storey = new PlanStorey();
            if (!TryReadStorey(value, storey, out problem))
            {
                return false;
            }

            plan.Storeys.Add(storey);
        }

        return true;
    }

    public static void Write(Utf8JsonWriter writer, BuildingPlan plan)
    {
        writer.WriteStartObject();
        writer.WriteNumber("wall", plan.Wall);
        writer.WriteNumber("floor", plan.Floor);
        if (plan.Material.Length > 0)
        {
            writer.WriteString("material", plan.Material);
        }
        writer.WriteStartArray("storeys");
        for (int i = 0; i < plan.Storeys.Count; i++)
        {
            WriteStorey(writer, plan.Storeys[i]);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static bool TryReadStorey(JsonElement value, PlanStorey storey, out string problem)
    {
        problem = string.Empty;
        if (value.ValueKind != JsonValueKind.Object)
        {
            problem = "a storey of its building is not an object.";
            return false;
        }

        storey.Level = ReadNumber(value, "level"u8, storey.Level);
        storey.Height = ReadNumber(value, "height"u8, storey.Height);
        storey.Ceiling = ReadBoolean(value, "ceiling"u8, storey.Ceiling);
        storey.CornerPillars = ReadBoolean(value, "cornerPillars"u8, storey.CornerPillars);
        float cornerPillarSize = ReadNumber(value, "cornerPillarSize"u8, storey.CornerPillarSize);
        storey.CornerPillarSize = Math.Max(cornerPillarSize, PlanPillar.MinimumSize);
        if (storey.Height <= 0)
        {
            problem = "a storey of its building is not higher than zero.";
            return false;
        }

        foreach (JsonElement item in ReadList(value, "corners"u8))
        {
            int id = ReadInteger(item, "id"u8);
            float x = ReadNumber(item, "x"u8, 0);
            float z = ReadNumber(item, "z"u8, 0);
            storey.Corners.Add(new PlanCorner(id, x, z));
        }

        foreach (JsonElement item in ReadList(value, "walls"u8))
        {
            int id = ReadInteger(item, "id"u8);
            int from = ReadInteger(item, "from"u8);
            int to = ReadInteger(item, "to"u8);
            bool outside = ReadBoolean(item, "outside"u8, false);
            PlanWall wall = new PlanWall(id, from, to, outside);
            wall.Thickness = ReadNumber(item, "thickness"u8, 0);
            wall.Height = ReadNumber(item, "height"u8, 0);
            wall.Bulge = ReadNumber(item, "bulge"u8, 0);
            int segments = ReadInteger(item, "segments"u8);
            if (segments == 0)
            {
                segments = PlanWall.DefaultSegments;
            }

            wall.Segments = Math.Clamp(segments, PlanWall.MinimumSegments, PlanWall.MaximumSegments);
            if (storey.FindCorner(from) is null || storey.FindCorner(to) is null || from == to)
            {
                problem = "its building's wall " + id + " does not run between two of its corners.";
                return false;
            }

            storey.Walls.Add(wall);
        }

        foreach (JsonElement item in ReadList(value, "openings"u8))
        {
            PlanOpening? opening;
            if (!TryReadOpening(item, storey, out opening, out problem))
            {
                return false;
            }

            storey.Openings.Add(opening!);
        }

        foreach (JsonElement item in ReadList(value, "rooms"u8))
        {
            string name = ReadText(item, "name"u8);
            float x = ReadNumber(item, "x"u8, 0);
            float z = ReadNumber(item, "z"u8, 0);
            PlanRoom room = new PlanRoom(name, x, z);
            room.Ambient = ReadNumber(item, "ambient"u8, room.Ambient);
            room.OutsideMuted = ReadNumber(item, "outsideMuted"u8, room.OutsideMuted);
            storey.Rooms.Add(room);
        }

        foreach (JsonElement item in ReadList(value, "pillars"u8))
        {
            int id = ReadInteger(item, "id"u8);
            float x = ReadNumber(item, "x"u8, 0);
            float z = ReadNumber(item, "z"u8, 0);
            PlanPillar pillar = new PlanPillar(id, x, z);
            float size = ReadNumber(item, "size"u8, pillar.Size);
            pillar.Size = Math.Max(size, PlanPillar.MinimumSize);
            pillar.Round = ReadBoolean(item, "round"u8, false);
            storey.Pillars.Add(pillar);
        }

        return true;
    }

    private static bool TryReadOpening(JsonElement item, PlanStorey storey, out PlanOpening? opening, out string problem)
    {
        opening = null;
        problem = string.Empty;
        int id = ReadInteger(item, "id"u8);
        int wall = ReadInteger(item, "wall"u8);
        float along = ReadNumber(item, "along"u8, 0);
        if (storey.FindWall(wall) is null)
        {
            problem = "its building's opening " + id + " is in no wall of its storey.";
            return false;
        }

        PlanOpening made = new PlanOpening(id, wall, along);
        if (!TryReadLook(item, made, out problem))
        {
            problem = "its building's opening " + id + problem;
            return false;
        }

        string fitting = ReadText(item, "fitting"u8);
        EntityId fittingId;
        if (fitting.Length > 0)
        {
            if (!EntityId.TryParse(fitting, out fittingId))
            {
                problem = "its building's opening " + id + " names the fitting " + fitting + ", which is not an id.";
                return false;
            }

            made.Fitting = fittingId;
        }

        opening = made;
        return true;
    }

    /// <summary>
    /// An opening's size, anchor, lift, corners, frame, glass and door, as a plan's opening and a fitting's row write them; the problem,
    /// without the opening's name, when they can't be read.
    /// </summary>
    public static bool TryReadLook(JsonElement row, PlanOpening into, out string problem)
    {
        problem = string.Empty;
        into.Width = ReadNumber(row, "width"u8, into.Width);
        into.Height = ReadNumber(row, "height"u8, into.Height);
        into.Lift = Math.Max(ReadNumber(row, "lift"u8, 0), 0);
        if (into.Width <= 0 || into.Height <= 0)
        {
            problem = " is not wider and higher than zero.";
            return false;
        }

        string anchor = ReadText(row, "anchor"u8);
        if (anchor.Length > 0)
        {
            int found = Find(Anchors, anchor);
            if (found < 0)
            {
                problem = " has the anchor " + anchor + ", not bottom, top or free.";
                return false;
            }

            into.Anchor = (OpeningAnchorType)found;
        }

        JsonElement corners;
        if (row.TryGetProperty("corners"u8, out corners) && !TryReadCorners(corners, into.Corners, out problem))
        {
            return false;
        }

        into.Frame = Math.Max(ReadNumber(row, "frame"u8, 0), 0);
        into.Glass = ReadBoolean(row, "glass"u8, false);
        into.Window = ReadBoolean(row, "window"u8, into.Glass);
        JsonElement door;
        into.HasLook = row.TryGetProperty("frame"u8, out door) || row.TryGetProperty("glass"u8, out door);
        into.Door = null;
        if (row.TryGetProperty("door"u8, out door))
        {
            into.HasLook = true;
            PlanDoor made;
            if (!TryReadDoor(door, out made, out problem))
            {
                return false;
            }

            into.Door = made;
        }

        return true;
    }

    /// <summary>The look <see cref="TryReadLook"/> reads; the frame, glass and door only when the opening has a look of its own.</summary>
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

    private static bool TryReadDoor(JsonElement row, out PlanDoor door, out string problem)
    {
        door = new PlanDoor();
        problem = string.Empty;
        if (row.ValueKind != JsonValueKind.Object)
        {
            problem = "'s door is not an object.";
            return false;
        }

        float leaves = ReadNumber(row, "leaves"u8, 1);
        door.Double = leaves > 1.5f;
        int motion = ReadWord(row, "motion"u8, Motions, 0);
        int hinge = ReadWord(row, "hinge"u8, Hinges, (int)DoorHingeType.Right);
        int slide = ReadWord(row, "slide"u8, Slides, 0);
        int opens = ReadWord(row, "opens"u8, Opens, 0);
        if (motion < 0 || hinge < 0 || slide < 0 || opens < 0)
        {
            problem = "'s door has a motion other than swing or slide, a hinge other than left, right or top, a slide other than left, right or up, or opens other than out or in.";
            return false;
        }

        door.Motion = (DoorMotionType)motion;
        door.Hinge = (DoorHingeType)hinge;
        door.Slide = (DoorSlideType)slide;
        door.Outward = opens == 0;
        door.Angle = Math.Clamp(ReadNumber(row, "angle"u8, door.Angle), 1, 179);
        door.Thickness = Math.Max(ReadNumber(row, "thickness"u8, door.Thickness), 0.01f);
        door.Margin = Math.Max(ReadNumber(row, "margin"u8, door.Margin), 0);
        door.HandleHeight = Math.Max(ReadNumber(row, "handleHeight"u8, door.HandleHeight), 0);
        door.HandleInset = Math.Max(ReadNumber(row, "handleInset"u8, door.HandleInset), 0);
        door.WindowWidth = Math.Max(ReadNumber(row, "windowWidth"u8, 0), 0);
        door.WindowHeight = Math.Max(ReadNumber(row, "windowHeight"u8, door.WindowHeight), 0.01f);
        door.WindowFrom = Math.Max(ReadNumber(row, "windowFrom"u8, door.WindowFrom), 0);
        door.Glass = ReadBoolean(row, "windowGlass"u8, true);
        return true;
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

    // The word's place in the list, the fallback when the row has none, or -1 for a word not in it.
    private static int ReadWord(JsonElement row, ReadOnlySpan<byte> name, string[] words, int fallback)
    {
        string word = ReadText(row, name);
        if (word.Length == 0)
        {
            return fallback;
        }

        return Find(words, word);
    }

    /// <summary>An opening's corners; the problem, without the opening's name, when they can't be read.</summary>
    public static bool TryReadCorners(JsonElement corners, OpeningCorner[] into, out string problem)
    {
        problem = string.Empty;
        if (corners.ValueKind != JsonValueKind.Array || corners.GetArrayLength() != PlanOpening.CornerCount)
        {
            problem = "'s corners are not a list of four.";
            return false;
        }

        int index = 0;
        foreach (JsonElement corner in corners.EnumerateArray())
        {
            if (corner.ValueKind == JsonValueKind.Number)
            {
                into[index] = OpeningCorner.Round(corner.GetSingle());
            }
            else if (corner.ValueKind == JsonValueKind.Object)
            {
                OpeningCorner read = new OpeningCorner(0, 0, CornerProfileType.Round, 0);
                JsonElement size;
                if (corner.TryGetProperty("size"u8, out size) && size.ValueKind == JsonValueKind.Array && size.GetArrayLength() == 2)
                {
                    read.Across = size[0].GetSingle();
                    read.Up = size[1].GetSingle();
                }

                string profile = ReadText(corner, "profile"u8);
                if (profile.Length > 0)
                {
                    int found = Find(Profiles, profile);
                    if (found < 0)
                    {
                        problem = "'s corner has the profile " + profile + ", not round, pointed, straight or scooped.";
                        return false;
                    }

                    read.Profile = (CornerProfileType)found;
                }

                read.Amount = ReadNumber(corner, "amount"u8, 0);
                into[index] = read;
            }
            else
            {
                problem = "'s corner is neither a number nor an object.";
                return false;
            }

            index++;
        }

        return true;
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

    private static void WriteStorey(Utf8JsonWriter writer, PlanStorey storey)
    {
        writer.WriteStartObject();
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

    private static JsonElement.ArrayEnumerator ReadList(JsonElement value, ReadOnlySpan<byte> name)
    {
        JsonElement list;
        if (value.TryGetProperty(name, out list) && list.ValueKind == JsonValueKind.Array)
        {
            return list.EnumerateArray();
        }

        return EmptyList.EnumerateArray();
    }

    private static JsonElement MakeEmptyList()
    {
        using JsonDocument document = JsonDocument.Parse("[]");
        return document.RootElement.Clone();
    }

    public static float ReadNumber(JsonElement value, ReadOnlySpan<byte> name, float fallback)
    {
        JsonElement found;
        if (value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out found) && found.ValueKind == JsonValueKind.Number)
        {
            return found.GetSingle();
        }

        return fallback;
    }

    private static int ReadInteger(JsonElement value, ReadOnlySpan<byte> name)
    {
        JsonElement found;
        int number;
        if (value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out found) && found.ValueKind == JsonValueKind.Number &&
            found.TryGetInt32(out number))
        {
            return number;
        }

        return 0;
    }

    public static bool ReadBoolean(JsonElement value, ReadOnlySpan<byte> name, bool fallback)
    {
        JsonElement found;
        if (value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out found) &&
            (found.ValueKind == JsonValueKind.True || found.ValueKind == JsonValueKind.False))
        {
            return found.GetBoolean();
        }

        return fallback;
    }

    public static string ReadText(JsonElement value, ReadOnlySpan<byte> name)
    {
        JsonElement found;
        if (value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out found) && found.ValueKind == JsonValueKind.String)
        {
            return found.GetString()!;
        }

        return string.Empty;
    }

    public static int Find(string[] words, string word)
    {
        for (int i = 0; i < words.Length; i++)
        {
            if (string.Equals(words[i], word, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }
}
