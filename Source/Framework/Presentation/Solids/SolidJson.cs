using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Straylight.Framework.Presentation.Solids;

/// <summary>
/// A solid in JSON, as a scene row and a <c>.slsolid</c> file both write it: <c>"points": [[x, y, z], ...], "faces": [[0, 1, 2, 3],
/// ...]</c>, each face's points counter-clockwise seen from outside. What is not a closed solid is refused with the reason.
/// </summary>
public static class SolidJson
{
    /// <summary>The solid of an object's <c>points</c> and <c>faces</c>; false with the problem for anything else.</summary>
    public static bool TryRead(JsonElement row, out Solid? solid, out string problem)
    {
        solid = null;
        JsonElement points;
        JsonElement faces;
        if (row.ValueKind != JsonValueKind.Object || !row.TryGetProperty("points"u8, out points) || !row.TryGetProperty("faces"u8, out faces))
        {
            problem = "A solid needs its points and faces.";
            return false;
        }

        if (points.ValueKind != JsonValueKind.Array || faces.ValueKind != JsonValueKind.Array)
        {
            problem = "A solid's points and faces are lists.";
            return false;
        }

        Vector3[] read = new Vector3[points.GetArrayLength()];
        int index = 0;
        foreach (JsonElement point in points.EnumerateArray())
        {
            if (!TryReadPoint(point, out read[index]))
            {
                problem = "The solid's point " + index + " is not three numbers.";
                return false;
            }

            index++;
        }

        List<int> corners = new List<int>(faces.GetArrayLength() * 4);
        int[] sizes = new int[faces.GetArrayLength()];
        int face = 0;
        foreach (JsonElement item in faces.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Array)
            {
                problem = "The solid's face " + face + " is not a list of points.";
                return false;
            }

            foreach (JsonElement number in item.EnumerateArray())
            {
                int point;
                if (number.ValueKind != JsonValueKind.Number || !number.TryGetInt32(out point))
                {
                    problem = "The solid's face " + face + " names a point by something other than its number.";
                    return false;
                }

                corners.Add(point);
                sizes[face]++;
            }

            face++;
        }

        ReadOnlySpan<int> span = CollectionsMarshal.AsSpan(corners);
        return Solid.TryCreateOpen(read, span, sizes, out solid, out problem);
    }

    /// <summary>Writes the solid's <c>points</c> and <c>faces</c> into the object being written.</summary>
    public static void Write(Utf8JsonWriter writer, Solid solid)
    {
        writer.WriteStartArray("points");
        ReadOnlySpan<Vector3> points = solid.Points;
        for (int i = 0; i < points.Length; i++)
        {
            writer.WriteStartArray();
            writer.WriteNumberValue(points[i].X);
            writer.WriteNumberValue(points[i].Y);
            writer.WriteNumberValue(points[i].Z);
            writer.WriteEndArray();
        }

        writer.WriteEndArray();
        writer.WriteStartArray("faces");
        for (int face = 0; face < solid.FaceCount; face++)
        {
            ReadOnlySpan<int> corners = solid.GetFace(face);
            writer.WriteStartArray();
            for (int i = 0; i < corners.Length; i++)
            {
                writer.WriteNumberValue(corners[i]);
            }

            writer.WriteEndArray();
        }

        writer.WriteEndArray();
    }

    /// <summary>Three numbers, as a point or a size is written.</summary>
    public static bool TryReadPoint(JsonElement value, out Vector3 point)
    {
        point = Vector3.Zero;
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != 3)
        {
            return false;
        }

        Span<float> numbers = stackalloc float[3];
        int i = 0;
        foreach (JsonElement number in value.EnumerateArray())
        {
            if (number.ValueKind != JsonValueKind.Number)
            {
                return false;
            }

            numbers[i] = number.GetSingle();
            i++;
        }

        point = new Vector3(numbers[0], numbers[1], numbers[2]);
        return true;
    }
}
