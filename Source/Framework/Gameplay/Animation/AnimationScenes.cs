using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Gameplay.Animation;

/// <summary>Reading and writing the parts of the animation kinds' scene entries, each with its default when left out.</summary>
internal static class AnimationScenes
{
    public static float ReadNumber(JsonElement row, ReadOnlySpan<byte> name, float fallback)
    {
        JsonElement value;
        if (row.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.Number)
        {
            return value.GetSingle();
        }

        return fallback;
    }

    public static bool ReadSwitch(JsonElement row, ReadOnlySpan<byte> name, bool fallback)
    {
        JsonElement value;
        if (row.TryGetProperty(name, out value) && (value.ValueKind == JsonValueKind.True || value.ValueKind == JsonValueKind.False))
        {
            return value.GetBoolean();
        }

        return fallback;
    }

    public static string ReadText(JsonElement row, ReadOnlySpan<byte> name, string fallback)
    {
        JsonElement value;
        if (row.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.String)
        {
            return value.GetString()!;
        }

        return fallback;
    }

    /// <summary>The id the entry names, <see cref="EntityId.None"/> when it names none or no id.</summary>
    public static EntityId ReadId(JsonElement row, ReadOnlySpan<byte> name)
    {
        JsonElement value;
        EntityId id;
        if (row.TryGetProperty(name, out value) && value.ValueKind == JsonValueKind.String && EntityId.TryParse(value.GetString()!, out id))
        {
            return id;
        }

        return EntityId.None;
    }

    public static Vector3 ReadVector(JsonElement row, ReadOnlySpan<byte> name, Vector3 fallback)
    {
        JsonElement value;
        Span<float> numbers = stackalloc float[3];
        if (row.TryGetProperty(name, out value) && ReadNumbers(value, numbers))
        {
            return new Vector3(numbers[0], numbers[1], numbers[2]);
        }

        return fallback;
    }

    /// <summary>A rotation as <c>[x, y, z, w]</c>, made whole.</summary>
    public static Quaternion ReadRotation(JsonElement row, ReadOnlySpan<byte> name)
    {
        JsonElement value;
        Span<float> numbers = stackalloc float[4];
        if (row.TryGetProperty(name, out value) && ReadNumbers(value, numbers))
        {
            Quaternion rotation = new Quaternion(numbers[0], numbers[1], numbers[2], numbers[3]);
            if (rotation.LengthSquared() > 0)
            {
                return Quaternion.Normalize(rotation);
            }
        }

        return Quaternion.Identity;
    }

    public static void WriteVector(Utf8JsonWriter writer, string name, Vector3 value)
    {
        writer.WriteStartArray(name);
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteNumberValue(value.Z);
        writer.WriteEndArray();
    }

    public static void WriteRotation(Utf8JsonWriter writer, string name, Quaternion value)
    {
        writer.WriteStartArray(name);
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteNumberValue(value.Z);
        writer.WriteNumberValue(value.W);
        writer.WriteEndArray();
    }

    private static bool ReadNumbers(JsonElement array, Span<float> numbers)
    {
        if (array.ValueKind != JsonValueKind.Array || array.GetArrayLength() != numbers.Length)
        {
            return false;
        }

        int i = 0;
        foreach (JsonElement number in array.EnumerateArray())
        {
            if (number.ValueKind != JsonValueKind.Number)
            {
                return false;
            }

            numbers[i] = number.GetSingle();
            i++;
        }

        return true;
    }
}
