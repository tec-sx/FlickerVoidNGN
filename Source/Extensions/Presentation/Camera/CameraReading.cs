using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Presentation.Camera;

/// <summary>Reading the camera's files: numbers, texts, ids and colours, each with what stands when it is left out.</summary>
internal static class CameraReading
{
    public static float ReadNumber(JsonElement data, ReadOnlySpan<byte> name, float fallback, float least, float most)
    {
        JsonElement value;
        if (!data.TryGetProperty(name, out value) || value.ValueKind != JsonValueKind.Number)
        {
            return fallback;
        }

        return Math.Clamp(value.GetSingle(), least, most);
    }

    public static bool ReadSwitch(JsonElement data, ReadOnlySpan<byte> name, bool fallback)
    {
        JsonElement value;
        if (!data.TryGetProperty(name, out value))
        {
            return fallback;
        }

        if (value.ValueKind == JsonValueKind.True)
        {
            return true;
        }

        if (value.ValueKind == JsonValueKind.False)
        {
            return false;
        }

        return fallback;
    }

    public static string ReadText(JsonElement data, ReadOnlySpan<byte> name, string fallback)
    {
        JsonElement value;
        if (!data.TryGetProperty(name, out value) || value.ValueKind != JsonValueKind.String)
        {
            return fallback;
        }

        string? text = value.GetString();
        if (text is null)
        {
            return fallback;
        }

        return text;
    }

    /// <summary>An entity's id written as its sixteen hex digits; none when left out or not an id.</summary>
    public static EntityId ReadId(JsonElement data, ReadOnlySpan<byte> name)
    {
        string text = ReadText(data, name, "");
        EntityId id;
        if (text.Length > 0 && EntityId.TryParse(text, out id))
        {
            return id;
        }

        return EntityId.None;
    }

    public static Vector3 ReadVector(JsonElement data, ReadOnlySpan<byte> name, Vector3 fallback)
    {
        JsonElement value;
        if (!data.TryGetProperty(name, out value) || value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != 3)
        {
            return fallback;
        }

        Vector3 vector = Vector3.Zero;
        int index = 0;
        foreach (JsonElement item in value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Number)
            {
                return fallback;
            }

            vector[index] = item.GetSingle();
            index++;
        }

        return vector;
    }

    public static void WriteVector(Utf8JsonWriter writer, string name, Vector3 vector)
    {
        writer.WriteStartArray(name);
        writer.WriteNumberValue(vector.X);
        writer.WriteNumberValue(vector.Y);
        writer.WriteNumberValue(vector.Z);
        writer.WriteEndArray();
    }

    public static CameraSwitchType ReadSwitchType(JsonElement data, out string? problem)
    {
        problem = null;
        string text = ReadText(data, "switch"u8, "switch");
        switch (text)
        {
            case "switch":
                return CameraSwitchType.Switch;
            case "push":
                return CameraSwitchType.Push;
            case "pop":
                return CameraSwitchType.Pop;
            default:
                problem = "its switch \"" + text + "\" is none of switch, push and pop.";
                return CameraSwitchType.Switch;
        }
    }

    public static string GetName(CameraSwitchType type)
    {
        switch (type)
        {
            case CameraSwitchType.Push:
                return "push";
            case CameraSwitchType.Pop:
                return "pop";
            default:
                return "switch";
        }
    }
}
