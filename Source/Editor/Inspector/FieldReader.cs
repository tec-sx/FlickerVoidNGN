using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;

using Straylight.Editor.Scenes;

namespace Straylight.Editor.Inspector;

/// <summary>Makes the inspector's fields from a component's JSON by the kind of each value, so no component needs editor code of its own.</summary>
public static class FieldReader
{
    public static List<FieldItem> Read(JsonObject owner, SceneDocument document)
    {
        List<FieldItem> fields = new List<FieldItem>();
        foreach (KeyValuePair<string, JsonNode?> property in owner)
        {
            FieldItem field = ReadOne(owner, property.Key, property.Value, document);
            fields.Add(field);
        }

        return fields;
    }

    private static FieldItem ReadOne(JsonObject owner, string key, JsonNode? node, SceneDocument document)
    {
        JsonObject? obj = node as JsonObject;
        if (obj is not null)
        {
            List<FieldItem> children = Read(obj, document);
            return new GroupField(owner, key, document, children);
        }

        JsonArray? array = node as JsonArray;
        if (array is not null)
        {
            double[]? numbers = ReadNumbers(array);
            if (numbers is not null)
            {
                return new VectorField(owner, key, document, numbers);
            }
        }

        JsonValue? value = node as JsonValue;
        if (value is not null)
        {
            JsonValueKind kind = value.GetValueKind();
            if (kind == JsonValueKind.Number)
            {
                double number = value.GetValue<double>();
                return new NumberField(owner, key, document, number);
            }

            if (kind == JsonValueKind.True || kind == JsonValueKind.False)
            {
                bool flag = kind == JsonValueKind.True;
                return new BoolField(owner, key, document, flag);
            }

            if (kind == JsonValueKind.String)
            {
                string text = value.GetValue<string>();
                return new TextField(owner, key, document, text);
            }
        }

        string json = "null";
        if (node is not null)
        {
            json = node.ToJsonString();
        }

        return new JsonField(owner, key, document, json);
    }

    private static double[]? ReadNumbers(JsonArray array)
    {
        if (array.Count < 2 || array.Count > VectorField.MostValues)
        {
            return null;
        }

        double[] numbers = new double[array.Count];
        for (int index = 0; index < array.Count; index++)
        {
            JsonValue? value = array[index] as JsonValue;
            if (value is null || value.GetValueKind() != JsonValueKind.Number)
            {
                return null;
            }

            numbers[index] = value.GetValue<double>();
        }

        return numbers;
    }
}
