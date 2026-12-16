using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;

using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Framework.Gameplay.Animation.Timelines;
using Straylight.Framework.Rules;

namespace Straylight.Editor.Core.Setups.Files;

/// <summary>
/// Writes the Framework's animation data back to the JSON its readers read: each public field by its camel-case name, left out
/// where it holds its default, nodes, conditions and timeline clips named by <c>type</c>, a timeline's blocks under their own
/// names. What the game's rules read (their conditions and effects) is kept as the file had it.
/// </summary>
public sealed class SetupWriter
{
    private readonly SetupKinds _kinds;
    private readonly TagRegistry? _tags;
    private readonly ConditionalWeakTable<object, JsonNode> _originals = new ConditionalWeakTable<object, JsonNode>();
    private readonly Dictionary<Type, object> _defaults = new Dictionary<Type, object>();
    private readonly Dictionary<Type, FieldInfo[]> _fields = new Dictionary<Type, FieldInfo[]>();

    public SetupWriter(SetupKinds kinds, TagRegistry? tags)
    {
        _kinds = kinds;
        _tags = tags;
    }

    /// <summary>Keeps the JSON of the rules' parts of <paramref name="value"/>, read from <paramref name="json"/>, to write them back as they were.</summary>
    public void KeepOriginals(object? value, JsonNode? json)
    {
        if (value is null || json is null)
        {
            return;
        }

        if (IsOpaque(value))
        {
            _originals.AddOrUpdate(value, json.DeepClone());
            return;
        }

        IList? list = value as IList;
        JsonArray? array = json as JsonArray;
        if (list is not null)
        {
            if (array is null || array.Count != list.Count)
            {
                return;
            }

            for (int index = 0; index < list.Count; index++)
            {
                KeepOriginals(list[index], array[index]);
            }

            return;
        }

        JsonObject? obj = json as JsonObject;
        if (obj is null || IsValue(value.GetType()))
        {
            return;
        }

        IDictionary? map = value as IDictionary;
        if (map is not null)
        {
            foreach (DictionaryEntry entry in map)
            {
                string key = (string)entry.Key;
                KeepOriginals(entry.Value, obj[key]);
            }

            return;
        }

        foreach (FieldInfo field in GetFields(value.GetType()))
        {
            KeepOriginals(field.GetValue(value), obj[ToName(field.Name)]);
        }

        TimelineFile? timeline = value as TimelineFile;
        if (timeline is not null)
        {
            foreach (KeyValuePair<string, TimelineBlock> block in timeline.Blocks)
            {
                KeepOriginals(block.Value, obj[block.Key]);
            }
        }
    }

    /// <summary>Lets a copy of a part write the rules' JSON its original was read with.</summary>
    public void CopyOriginals(object from, object to)
    {
        JsonNode? original;
        if (_originals.TryGetValue(from, out original))
        {
            _originals.AddOrUpdate(to, original.DeepClone());
        }
    }

    public JsonNode? Write(object? value)
    {
        if (value is null)
        {
            return null;
        }

        if (IsOpaque(value))
        {
            JsonNode? original;
            if (!_originals.TryGetValue(value, out original))
            {
                throw new InvalidOperationException("A rule's " + value.GetType().Name + " has no JSON to write back.");
            }

            return original.DeepClone();
        }

        Type type = value.GetType();
        if (IsValue(type))
        {
            return WriteValue(value);
        }

        IDictionary? map = value as IDictionary;
        if (map is not null)
        {
            JsonObject written = new JsonObject();
            foreach (DictionaryEntry entry in map)
            {
                string key = (string)entry.Key;
                written[key] = Write(entry.Value);
            }

            return written;
        }

        IList? list = value as IList;
        if (list is not null)
        {
            JsonArray written = new JsonArray();
            foreach (object? item in list)
            {
                written.Add(Write(item));
            }

            return written;
        }

        return WriteObject(value);
    }

    private JsonObject WriteObject(object value)
    {
        Type type = value.GetType();
        JsonObject written = new JsonObject();
        string? kind = _kinds.FindName(type);
        if (kind is not null)
        {
            written["type"] = kind;
        }

        object defaults = GetDefaults(type);
        foreach (FieldInfo field in GetFields(type))
        {
            JsonNode? node = Write(field.GetValue(value));
            JsonNode? fallback = Write(field.GetValue(defaults));
            if (JsonNode.DeepEquals(node, fallback))
            {
                continue;
            }

            written[ToName(field.Name)] = node;
        }

        TimelineFile? timeline = value as TimelineFile;
        if (timeline is not null)
        {
            foreach (KeyValuePair<string, TimelineBlock> block in timeline.Blocks)
            {
                written[block.Key] = Write(block.Value);
            }
        }

        return written;
    }

    private JsonNode? WriteValue(object value)
    {
        if (value is string)
        {
            string text = (string)value;
            return JsonValue.Create(text);
        }

        if (value is bool)
        {
            bool truth = (bool)value;
            return JsonValue.Create(truth);
        }

        if (value is int)
        {
            int number = (int)value;
            return JsonValue.Create(number);
        }

        if (value is float)
        {
            float single = (float)value;
            return JsonValue.Create(single);
        }

        if (value is double)
        {
            double real = (double)value;
            return JsonValue.Create(real);
        }

        if (value is Enum)
        {
            string name = value.ToString()!;
            return JsonValue.Create(ToName(name));
        }

        if (value is Tag)
        {
            Tag tag = (Tag)value;
            if (tag.IsNone || _tags is null)
            {
                return JsonValue.Create("");
            }

            return JsonValue.Create(_tags.GetName(tag));
        }

        if (value is Vector2)
        {
            Vector2 two = (Vector2)value;
            return Numbers(two.X, two.Y);
        }

        if (value is Vector3)
        {
            Vector3 three = (Vector3)value;
            return Numbers(three.X, three.Y, three.Z);
        }

        if (value is Vector4)
        {
            Vector4 four = (Vector4)value;
            return Numbers(four.X, four.Y, four.Z, four.W);
        }

        if (value is Quaternion)
        {
            Quaternion rotation = (Quaternion)value;
            return Numbers(rotation.X, rotation.Y, rotation.Z, rotation.W);
        }

        string written = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
        return JsonValue.Create(written);
    }

    private static JsonArray Numbers(params float[] numbers)
    {
        JsonArray array = new JsonArray();
        for (int index = 0; index < numbers.Length; index++)
        {
            array.Add(numbers[index]);
        }

        return array;
    }

    /// <summary>A type written as one JSON value rather than an object.</summary>
    private static bool IsValue(Type type)
    {
        return type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(Tag) || type == typeof(Vector2)
            || type == typeof(Vector3) || type == typeof(Vector4) || type == typeof(Quaternion);
    }

    private static bool IsOpaque(object value)
    {
        return value is RuleCondition || value is Effect;
    }

    private object GetDefaults(Type type)
    {
        object? defaults;
        if (!_defaults.TryGetValue(type, out defaults))
        {
            defaults = _kinds.Create(type);
            _defaults[type] = defaults;
        }

        return defaults;
    }

    /// <summary>The public fields a file holds, the base type's first, leaving out the read-only ones.</summary>
    private FieldInfo[] GetFields(Type type)
    {
        FieldInfo[]? fields;
        if (_fields.TryGetValue(type, out fields))
        {
            return fields;
        }

        List<Type> chain = new List<Type>();
        for (Type? step = type; step is not null && step != typeof(object); step = step.BaseType)
        {
            chain.Insert(0, step);
        }

        List<FieldInfo> found = new List<FieldInfo>();
        foreach (Type step in chain)
        {
            FieldInfo[] declared = step.GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            for (int index = 0; index < declared.Length; index++)
            {
                if (!declared[index].IsInitOnly)
                {
                    found.Add(declared[index]);
                }
            }
        }

        fields = found.ToArray();
        _fields[type] = fields;
        return fields;
    }

    /// <summary>The name a file gives a field or an enum value: its first letter lower case.</summary>
    public static string ToName(string name)
    {
        if (name.Length == 0 || char.IsLower(name[0]))
        {
            return name;
        }

        return char.ToLowerInvariant(name[0]) + name.Substring(1);
    }
}
