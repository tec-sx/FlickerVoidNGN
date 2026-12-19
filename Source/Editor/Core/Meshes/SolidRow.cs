using System;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Tools;
using Straylight.Framework.Presentation.Solids;

namespace Straylight.Editor.Core.Meshes;

/// <summary>A scene entity's <c>solid</c> row as the mesh editor reads and writes it: its shape as a working copy, and the row with a new shape.</summary>
public static class SolidRow
{
    public const string BoxKey = "box";
    public const string PointsKey = "points";
    public const string FacesKey = "faces";
    public const string FileKey = "file";

    /// <summary>The row's shape: its box, or its points and faces; null, with the reason, for a shape read from a file or one that can't be read.</summary>
    public static SolidMesh? Read(JsonNode? row, out string problem)
    {
        problem = string.Empty;
        JsonObject? values = row as JsonObject;
        if (values is null)
        {
            problem = "The entity has no solid.";
            return null;
        }

        if (values[FileKey] is not null)
        {
            problem = "The solid is read from a file; its mesh is edited in the file.";
            return null;
        }

        JsonArray? box = values[BoxKey] as JsonArray;
        if (box is not null)
        {
            Vector3 size;
            if (!TryReadSize(box, out size))
            {
                problem = "The solid's box is not three sizes above zero.";
                return null;
            }

            return SolidMesh.Box(size);
        }

        string text = values.ToJsonString();
        using JsonDocument document = JsonDocument.Parse(text);
        Solid? solid;
        if (!SolidJson.TryRead(document.RootElement, out solid, out problem) || solid is null)
        {
            return null;
        }

        return new SolidMesh(solid);
    }

    /// <summary>The row with the shape in place of its box or points and faces, its material, body and the rest kept.</summary>
    public static JsonObject Write(JsonNode? row, SolidMesh mesh)
    {
        JsonObject written = new JsonObject();
        string shape = GreyboxTools.WriteSolid(mesh.Solid);
        JsonNode? parsed = JsonNode.Parse(shape);
        JsonObject shapeValues = (JsonObject)parsed!;
        JsonNode? points = shapeValues[PointsKey];
        JsonNode? faces = shapeValues[FacesKey];
        shapeValues.Remove(PointsKey);
        shapeValues.Remove(FacesKey);
        written[PointsKey] = points;
        written[FacesKey] = faces;
        JsonObject? values = row as JsonObject;
        if (values is null)
        {
            return written;
        }

        foreach (System.Collections.Generic.KeyValuePair<string, JsonNode?> property in values)
        {
            bool shapeKey = property.Key == BoxKey || property.Key == PointsKey || property.Key == FacesKey || property.Key == FileKey;
            if (shapeKey)
            {
                continue;
            }

            JsonNode? value = null;
            if (property.Value is not null)
            {
                value = property.Value.DeepClone();
            }

            written[property.Key] = value;
        }

        return written;
    }

    private static bool TryReadSize(JsonArray box, out Vector3 size)
    {
        size = Vector3.Zero;
        if (box.Count != 3)
        {
            return false;
        }

        float[] values = new float[3];
        for (int index = 0; index < 3; index++)
        {
            JsonValue? value = box[index] as JsonValue;
            float number;
            if (value is null || !value.TryGetValue(out number) || !(number > 0))
            {
                return false;
            }

            values[index] = number;
        }

        size = new Vector3(values[0], values[1], values[2]);
        return true;
    }
}
