using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Nodes;

namespace Straylight.Editor.Game;

/// <summary>One entity of a scene file as the editor edits it: its entry in the file, read and written in place.</summary>
public sealed class SceneEntity
{
    public const string IdKey = "id";
    public const string NameKey = "name";
    public const string ParentKey = "parent";
    public const string TemplateKey = "template";
    public const string TransformKey = "transform";
    public const string PositionKey = "position";
    public const string RotationKey = "rotation";
    public const string ScaleKey = "scale";

    public readonly JsonObject Entry;

    public SceneEntity(JsonObject entry)
    {
        Entry = entry;
    }

    public string Id
    {
        get { return ReadText(IdKey); }
    }

    /// <summary>The entity's name, or its id when it has none.</summary>
    public string Name
    {
        get
        {
            string name = ReadText(NameKey);
            if (name.Length == 0)
            {
                return Id;
            }

            return name;
        }
    }

    /// <summary>The id of the entity it hangs under, empty for a root.</summary>
    public string ParentId
    {
        get { return ReadText(ParentKey); }
    }

    /// <summary>The names of its components, as they stand in the file.</summary>
    public List<string> GetComponents()
    {
        List<string> components = new List<string>();
        foreach (KeyValuePair<string, JsonNode?> property in Entry)
        {
            if (IsComponent(property.Key))
            {
                components.Add(property.Key);
            }
        }

        return components;
    }

    public static bool IsComponent(string key)
    {
        if (key.Length > 0 && key[0] == '$')
        {
            return false;
        }

        return !string.Equals(key, IdKey, StringComparison.Ordinal)
            && !string.Equals(key, TemplateKey, StringComparison.Ordinal)
            && !string.Equals(key, NameKey, StringComparison.Ordinal)
            && !string.Equals(key, ParentKey, StringComparison.Ordinal);
    }

    /// <summary>The local place in an entry's transform, zero when it has none.</summary>
    public static Vector3 ReadPosition(JsonObject entry)
    {
        Span<float> numbers = stackalloc float[3];
        numbers.Clear();
        ReadNumbers(entry, PositionKey, numbers);
        return new Vector3(numbers[0], numbers[1], numbers[2]);
    }

    public static Quaternion ReadRotation(JsonObject entry)
    {
        Span<float> numbers = stackalloc float[4];
        numbers.Clear();
        numbers[3] = 1;
        ReadNumbers(entry, RotationKey, numbers);
        Quaternion rotation = new Quaternion(numbers[0], numbers[1], numbers[2], numbers[3]);
        if (rotation.LengthSquared() < 1e-12f)
        {
            return Quaternion.Identity;
        }

        return Quaternion.Normalize(rotation);
    }

    /// <summary>The local scale, one number standing for all three axes.</summary>
    public static Vector3 ReadScale(JsonObject entry)
    {
        JsonObject? transform = entry[TransformKey] as JsonObject;
        if (transform is not null)
        {
            float uniform;
            if (TryReadNumber(transform[ScaleKey], out uniform))
            {
                return new Vector3(uniform, uniform, uniform);
            }
        }

        Span<float> numbers = stackalloc float[3];
        numbers.Fill(1);
        ReadNumbers(entry, ScaleKey, numbers);
        return new Vector3(numbers[0], numbers[1], numbers[2]);
    }

    private static void ReadNumbers(JsonObject entry, string key, Span<float> numbers)
    {
        JsonObject? transform = entry[TransformKey] as JsonObject;
        if (transform is null)
        {
            return;
        }

        JsonArray? array = transform[key] as JsonArray;
        if (array is null || array.Count < numbers.Length)
        {
            return;
        }

        for (int index = 0; index < numbers.Length; index++)
        {
            float number;
            if (TryReadNumber(array[index], out number))
            {
                numbers[index] = number;
            }
        }
    }

    private static bool TryReadNumber(JsonNode? node, out float number)
    {
        number = 0;
        JsonValue? value = node as JsonValue;
        double read;
        if (value is null || !value.TryGetValue(out read))
        {
            return false;
        }

        number = (float)read;
        return true;
    }

    private string ReadText(string key)
    {
        JsonNode? node = Entry[key];
        if (node is null)
        {
            return string.Empty;
        }

        JsonValue? value = node as JsonValue;
        string? text;
        if (value is null || !value.TryGetValue(out text) || text is null)
        {
            return string.Empty;
        }

        return text;
    }
}
