using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;

namespace Straylight.Extensions.Architect.Plans;

/// <summary>
/// Reads and writes what joins and covers a plan's storeys, for <see cref="PlanJson"/>. In a storey: <c>"stairs": [ { "id": 31, "kind": "u", "turn":
/// "left", "x": 5.2, "z": 0.4, "heading": 0, "width": 1.2, "firstRun": 2.24, "landing": 1.2, "gap": 0.1, "rise": 0.18, "tread": 0.28,
/// "below": "open", "railing": "both", "margin": 0.1, "headroom": 2.1, "holeRailing": true } ], "holes": [ { "id": 40, "points":
/// [[1, 3], [4, 3], [4, 5]], "railing": true } ]</c>. In the building: <c>"site": { "flatten": true, "margin": 0.5, "bank": 2,
/// "step": 0.2, "layer": "Grass" }, "elevators": [ { "id": 50, "kind": "cab", "x": 7, "z": 5, "heading": 180, "width": 1.6, "depth":
/// 1.6, "from": 2, "to": 1, "skips": [], "speed": 1.5, "rests": 0, "buttons": [ "&lt;id&gt;" ] } ], "roofs": [ { "id": 60, "storey": 1,
/// "kind": "hip", "over": "", "pitch": 35, "overhang": 0.3, "thickness": 0.2, "gables": [6], "eave": 0, "parapet": 0.4,
/// "material": "" } ]</c>. What is left out takes its default and is not written.
/// </summary>
public static class PlanPieceJson
{
    public static readonly string[] StairsKinds = new string[] { "straight", "l", "u", "spiral" };
    public static readonly string[] Turns = new string[] { "left", "right" };
    public static readonly string[] StairsCorners = new string[] { "landing", "winders" };
    public static readonly string[] Belows = new string[] { "closed", "open" };
    public static readonly string[] Railings = new string[] { "none", "left", "right", "both" };
    public static readonly string[] ElevatorKinds = new string[] { "cab", "platform" };
    public static readonly string[] RoofKinds = new string[] { "flat", "shed", "gable", "hip" };

    /// <summary>The stairs and the holes one storey has at most.</summary>
    public const int MostStairs = 16;

    /// <summary>The lifts one building has at most.</summary>
    public const int MostElevators = 8;

    /// <summary>The roofs one building has at most.</summary>
    public const int MostRoofs = 16;

    internal static void ReadSite(FieldReader row, PlanSite site)
    {
        FieldReader fields = row.Inside("site"u8);
        if (!fields.IsObject)
        {
            return;
        }

        site.Flatten = fields.Switch("flatten"u8, false);
        site.Margin = fields.Number("margin"u8, site.Margin, 0, 10);
        site.Bank = fields.Number("bank"u8, site.Bank, 0, 20);
        site.Step = fields.Number("step"u8, site.Step, 0.02f, 0.35f);
        site.Layer = fields.Text("layer"u8, string.Empty);
    }

    internal static void WriteSite(Utf8JsonWriter writer, PlanSite site)
    {
        bool plain = site.Margin == PlanSite.DefaultMargin && site.Bank == PlanSite.DefaultBank && site.Step == PlanSite.DefaultStep;
        if (!site.Flatten && plain && site.Layer.Length == 0)
        {
            return;
        }

        writer.WriteStartObject("site");
        writer.WriteBoolean("flatten", site.Flatten);
        writer.WriteNumber("margin", site.Margin);
        writer.WriteNumber("bank", site.Bank);
        writer.WriteNumber("step", site.Step);
        if (site.Layer.Length > 0)
        {
            writer.WriteString("layer", site.Layer);
        }

        writer.WriteEndObject();
    }

    internal static void ReadStorey(FieldReader fields, PlanStorey storey)
    {
        JsonElement list;
        if (fields.TryGetList("stairs"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                FieldReader stairs = fields.Over(item, "building's stairs");
                if (!stairs.IsObject)
                {
                    continue;
                }

                if (storey.Stairs.Count == MostStairs)
                {
                    fields.Tell("stairs"u8, "are more than 16, so 16 are made.");
                    break;
                }

                PlanStairs read = ReadStairs(stairs);
                storey.Stairs.Add(read);
            }
        }

        if (fields.TryGetList("holes"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                FieldReader hole = fields.Over(item, "building's hole");
                if (!hole.IsObject)
                {
                    continue;
                }

                if (storey.Holes.Count == MostStairs)
                {
                    fields.Tell("holes"u8, "are more than 16, so 16 are made.");
                    break;
                }

                ReadHole(hole, storey);
            }
        }
    }

    internal static void WriteStorey(Utf8JsonWriter writer, PlanStorey storey)
    {
        if (storey.Stairs.Count > 0)
        {
            writer.WriteStartArray("stairs");
            for (int i = 0; i < storey.Stairs.Count; i++)
            {
                WriteStairs(writer, storey.Stairs[i]);
            }

            writer.WriteEndArray();
        }

        if (storey.Holes.Count == 0)
        {
            return;
        }

        writer.WriteStartArray("holes");
        for (int i = 0; i < storey.Holes.Count; i++)
        {
            PlanHole hole = storey.Holes[i];
            writer.WriteStartObject();
            writer.WriteNumber("id", hole.Id);
            writer.WriteStartArray("points");
            for (int p = 0; p < hole.Points.Length; p++)
            {
                writer.WriteStartArray();
                writer.WriteNumberValue(hole.Points[p].X);
                writer.WriteNumberValue(hole.Points[p].Y);
                writer.WriteEndArray();
            }

            writer.WriteEndArray();
            if (!hole.Railing)
            {
                writer.WriteBoolean("railing", false);
            }

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    internal static void ReadPieces(FieldReader row, BuildingPlan plan)
    {
        JsonElement list;
        if (row.TryGetList("elevators"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                FieldReader fields = row.Over(item, "building's elevator");
                if (!fields.IsObject)
                {
                    continue;
                }

                if (plan.Elevators.Count == MostElevators)
                {
                    row.Tell("elevators"u8, "are more than 8, so 8 are made.");
                    break;
                }

                PlanElevator elevator = ReadElevator(fields);
                plan.Elevators.Add(elevator);
            }
        }

        if (row.TryGetList("roofs"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                FieldReader fields = row.Over(item, "building's roof");
                if (!fields.IsObject)
                {
                    continue;
                }

                if (plan.Roofs.Count == MostRoofs)
                {
                    row.Tell("roofs"u8, "are more than 16, so 16 are made.");
                    break;
                }

                PlanRoof roof = ReadRoof(fields, plan);
                plan.Roofs.Add(roof);
            }
        }
    }

    internal static void WritePieces(Utf8JsonWriter writer, BuildingPlan plan)
    {
        if (plan.Elevators.Count > 0)
        {
            writer.WriteStartArray("elevators");
            for (int i = 0; i < plan.Elevators.Count; i++)
            {
                WriteElevator(writer, plan.Elevators[i]);
            }

            writer.WriteEndArray();
        }

        if (plan.Roofs.Count > 0)
        {
            writer.WriteStartArray("roofs");
            for (int i = 0; i < plan.Roofs.Count; i++)
            {
                WriteRoof(writer, plan.Roofs[i]);
            }

            writer.WriteEndArray();
        }
    }

    private static float ReadPlace(FieldReader fields, ReadOnlySpan<byte> name)
    {
        return fields.Number(name, 0, -PlanJson.MostLength, PlanJson.MostLength);
    }

    private static PlanStairs ReadStairs(FieldReader fields)
    {
        int id = fields.Int("id"u8, 0);
        float x = ReadPlace(fields, "x"u8);
        float z = ReadPlace(fields, "z"u8);
        PlanStairs stairs = new PlanStairs(id, x, z);
        stairs.Kind = (StairsKindType)fields.Word("kind"u8, StairsKinds, 0);
        stairs.TurnsRight = fields.Word("turn"u8, Turns, 0) == 1;
        stairs.Winders = fields.Word("corner"u8, StairsCorners, 0) == 1;
        stairs.Heading = fields.Number("heading"u8, 0, -360, 360);
        stairs.Width = fields.Number("width"u8, stairs.Width, 0.6f, 4);
        stairs.FirstRun = fields.Number("firstRun"u8, 0, 0, 30);
        stairs.Landing = fields.Number("landing"u8, 0, 0, 6);
        stairs.Gap = fields.Number("gap"u8, stairs.Gap, 0, 3);
        stairs.Rise = fields.Number("rise"u8, stairs.Rise, 0.1f, 0.3f);
        stairs.Tread = fields.Number("tread"u8, stairs.Tread, 0.18f, 0.6f);
        stairs.Open = fields.Word("below"u8, Belows, 0) == 1;
        stairs.Railing = (RailSideType)fields.Word("railing"u8, Railings, (int)RailSideType.Both);
        stairs.Margin = fields.Number("margin"u8, stairs.Margin, 0, 0.5f);
        stairs.Headroom = fields.Number("headroom"u8, stairs.Headroom, 1.8f, 3);
        stairs.HoleRailing = fields.Switch("holeRailing"u8, true);
        return stairs;
    }

    private static void WriteStairs(Utf8JsonWriter writer, PlanStairs stairs)
    {
        writer.WriteStartObject();
        writer.WriteNumber("id", stairs.Id);
        writer.WriteString("kind", StairsKinds[(int)stairs.Kind]);
        if (stairs.TurnsRight)
        {
            writer.WriteString("turn", Turns[1]);
        }

        if (stairs.Winders)
        {
            writer.WriteString("corner", StairsCorners[1]);
        }

        writer.WriteNumber("x", stairs.X);
        writer.WriteNumber("z", stairs.Z);
        writer.WriteNumber("heading", stairs.Heading);
        writer.WriteNumber("width", stairs.Width);
        WriteUnless(writer, "firstRun", stairs.FirstRun, 0);
        WriteUnless(writer, "landing", stairs.Landing, 0);
        WriteUnless(writer, "gap", stairs.Gap, PlanStairs.DefaultGap);
        WriteUnless(writer, "rise", stairs.Rise, PlanStairs.DefaultRise);
        WriteUnless(writer, "tread", stairs.Tread, PlanStairs.DefaultTread);
        if (stairs.Open)
        {
            writer.WriteString("below", Belows[1]);
        }

        if (stairs.Railing != RailSideType.Both)
        {
            writer.WriteString("railing", Railings[(int)stairs.Railing]);
        }

        WriteUnless(writer, "margin", stairs.Margin, PlanStairs.DefaultMargin);
        WriteUnless(writer, "headroom", stairs.Headroom, PlanStairs.DefaultHeadroom);
        if (!stairs.HoleRailing)
        {
            writer.WriteBoolean("holeRailing", false);
        }

        writer.WriteEndObject();
    }

    private static void WriteUnless(Utf8JsonWriter writer, string name, float value, float usual)
    {
        if (value != usual)
        {
            writer.WriteNumber(name, value);
        }
    }

    private static void ReadHole(FieldReader fields, PlanStorey storey)
    {
        int id = fields.Int("id"u8, 0);
        PlanHole hole = new PlanHole(id);
        hole.Railing = fields.Switch("railing"u8, true);
        List<Vector2> points = new List<Vector2>();
        JsonElement list;
        if (fields.TryGetList("points"u8, out list))
        {
            Span<float> pair = stackalloc float[2];
            foreach (JsonElement item in list.EnumerateArray())
            {
                if (FieldReader.TryReadNumbers(item, pair) && MathF.Abs(pair[0]) <= PlanJson.MostLength && MathF.Abs(pair[1]) <= PlanJson.MostLength)
                {
                    points.Add(new Vector2(pair[0], pair[1]));
                }
            }
        }

        if (points.Count < PlanHole.LeastPoints || points.Count > PlanHole.MostPoints)
        {
            fields.Tell("points"u8, "are not 3 to 32 pairs, so the hole is left out.");
            return;
        }

        hole.Points = points.ToArray();
        storey.Holes.Add(hole);
    }

    private static PlanElevator ReadElevator(FieldReader fields)
    {
        int id = fields.Int("id"u8, 0);
        float x = ReadPlace(fields, "x"u8);
        float z = ReadPlace(fields, "z"u8);
        PlanElevator elevator = new PlanElevator(id, x, z);
        elevator.Platform = fields.Word("kind"u8, ElevatorKinds, 0) == 1;
        elevator.Heading = fields.Number("heading"u8, 0, -360, 360);
        elevator.Width = fields.Number("width"u8, elevator.Width, 1, 6);
        elevator.Depth = fields.Number("depth"u8, elevator.Depth, 1, 6);
        elevator.From = fields.Int("from"u8, 0);
        elevator.To = fields.Int("to"u8, 0);
        elevator.Speed = fields.Number("speed"u8, elevator.Speed, 0.2f, 6);
        elevator.Rests = fields.Int("rests"u8, elevator.From);
        JsonElement list;
        if (fields.TryGetList("skips"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                int storey;
                if (item.ValueKind == JsonValueKind.Number && item.TryGetInt32(out storey))
                {
                    elevator.Skips.Add(storey);
                }
            }
        }

        if (fields.TryGetList("buttons"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                EntityId button = EntityId.None;
                string? text = null;
                if (item.ValueKind == JsonValueKind.String)
                {
                    text = item.GetString();
                }

                if (!string.IsNullOrEmpty(text) && !EntityId.TryParse(text, out button))
                {
                    fields.Tell("buttons"u8, "have '" + text + "', which is no entity's id.");
                }

                elevator.Buttons.Add(button);
            }
        }

        return elevator;
    }

    private static void WriteElevator(Utf8JsonWriter writer, PlanElevator elevator)
    {
        writer.WriteStartObject();
        writer.WriteNumber("id", elevator.Id);
        int kind = 0;
        if (elevator.Platform)
        {
            kind = 1;
        }

        writer.WriteString("kind", ElevatorKinds[kind]);
        writer.WriteNumber("x", elevator.X);
        writer.WriteNumber("z", elevator.Z);
        writer.WriteNumber("heading", elevator.Heading);
        writer.WriteNumber("width", elevator.Width);
        writer.WriteNumber("depth", elevator.Depth);
        writer.WriteNumber("from", elevator.From);
        writer.WriteNumber("to", elevator.To);
        if (elevator.Skips.Count > 0)
        {
            WriteNumbers(writer, "skips", elevator.Skips);
        }

        WriteUnless(writer, "speed", elevator.Speed, PlanElevator.DefaultSpeed);
        writer.WriteNumber("rests", elevator.Rests);
        if (elevator.Buttons.Count > 0)
        {
            writer.WriteStartArray("buttons");
            for (int i = 0; i < elevator.Buttons.Count; i++)
            {
                string id = string.Empty;
                if (!elevator.Buttons[i].IsNone)
                {
                    id = elevator.Buttons[i].ToString();
                }

                writer.WriteStringValue(id);
            }

            writer.WriteEndArray();
        }

        writer.WriteEndObject();
    }

    private static void WriteNumbers(Utf8JsonWriter writer, string name, List<int> numbers)
    {
        writer.WriteStartArray(name);
        for (int i = 0; i < numbers.Count; i++)
        {
            writer.WriteNumberValue(numbers[i]);
        }

        writer.WriteEndArray();
    }

    private static PlanRoof ReadRoof(FieldReader fields, BuildingPlan plan)
    {
        int top = 0;
        if (plan.Storeys.Count > 0)
        {
            top = plan.Storeys[plan.Storeys.Count - 1].Id;
        }

        int id = fields.Int("id"u8, 0);
        int storey = fields.Int("storey"u8, top);
        PlanRoof roof = new PlanRoof(id, storey);
        roof.Kind = (RoofKindType)fields.Word("kind"u8, RoofKinds, (int)RoofKindType.Hip);
        roof.Over = fields.Text("over"u8, string.Empty);
        roof.Pitch = fields.Number("pitch"u8, roof.Pitch, 5, 70);
        roof.Overhang = fields.Number("overhang"u8, roof.Overhang, 0, 2);
        roof.Thickness = fields.Number("thickness"u8, roof.Thickness, 0.05f, 1);
        roof.Eave = fields.Int("eave"u8, 0);
        roof.Parapet = fields.Number("parapet"u8, roof.Parapet, 0, 2);
        roof.Material = fields.Text("material"u8, string.Empty);
        JsonElement list;
        if (fields.TryGetList("gables"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                int wall;
                if (item.ValueKind == JsonValueKind.Number && item.TryGetInt32(out wall))
                {
                    roof.Gables.Add(wall);
                }
            }
        }

        return roof;
    }

    internal static void WriteRoof(Utf8JsonWriter writer, PlanRoof roof)
    {
        writer.WriteStartObject();
        writer.WriteNumber("id", roof.Id);
        writer.WriteNumber("storey", roof.Storey);
        writer.WriteString("kind", RoofKinds[(int)roof.Kind]);
        if (roof.Over.Length > 0)
        {
            writer.WriteString("over", roof.Over);
        }

        writer.WriteNumber("pitch", roof.Pitch);
        writer.WriteNumber("overhang", roof.Overhang);
        writer.WriteNumber("thickness", roof.Thickness);
        if (roof.Gables.Count > 0)
        {
            WriteNumbers(writer, "gables", roof.Gables);
        }

        if (roof.Eave != 0)
        {
            writer.WriteNumber("eave", roof.Eave);
        }

        WriteUnless(writer, "parapet", roof.Parapet, PlanRoof.DefaultParapet);
        if (roof.Material.Length > 0)
        {
            writer.WriteString("material", roof.Material);
        }

        writer.WriteEndObject();
    }
}
