using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Framework.Gameplay.Animation.Timelines;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation;

/// <summary>
/// Reads the animation files by hand: each part fills its own fields (<see cref="IAnimationData"/>), names of tags are looked up in
/// the game's registry, conditions and effects go to the rules' readers, and nodes, timeline clips and conditions are made by their
/// <c>type</c> from <see cref="AnimationTypes"/>. What it cannot read is a problem of the file, kept in <see cref="Problems"/>.
/// </summary>
public sealed class AnimationReader
{
    public readonly string Path;
    public readonly TagRegistry? Tags;
    public readonly RuleTypes? Rules;
    public readonly AnimationTypes Types;
    public readonly List<string> Problems = new List<string>();

    private AskedFields? _asked;

    public AnimationReader(string path, TagRegistry? tags, RuleTypes? rules, AnimationTypes types)
    {
        Path = path;
        Tags = tags;
        Rules = rules;
        Types = types;
    }

    /// <summary>A whole file's object: a file that is not JSON throws <see cref="InvalidDataException"/>; what in it can't be read is a problem.</summary>
    public T ReadFile<T>(Stream file)
        where T : class, IAnimationData, new()
    {
        T read = new T();
        using (JsonDocument document = AnimationJson.Parse(file, Path))
        {
            Read(document.RootElement, read);
        }

        return read;
    }

    /// <summary>A whole file's object read into its own class; a field nothing reads is a problem when there is no other.</summary>
    public void Read(JsonElement root, IAnimationData into)
    {
        int before = Problems.Count;
        _asked = new AskedFields(root);
        into.Read(root, this);
        if (Problems.Count == before)
        {
            List<string> unread = new List<string>();
            _asked.FindUnread(0, unread);
            for (int i = 0; i < unread.Count; i++)
            {
                Problem("it has a field '" + unread[i] + "' that nothing reads.");
            }
        }

        _asked = null;
    }

    /// <summary>The field is a tool's own, so it is not told as unread.</summary>
    public void Skip(JsonElement data, string name)
    {
        JsonElement value;
        TryGet(data, name, out value);
    }

    public void Problem(string text)
    {
        Problems.Add(Path + ": " + text);
    }

    /// <summary>
    /// Finds the field when it is of the kind (true and false both count as a bool); a field of another kind is a problem of the
    /// file, a null one is left out.
    /// </summary>
    public bool Find(JsonElement data, string name, JsonValueKind kind, out JsonElement value)
    {
        if (!TryGet(data, name, out value))
        {
            return false;
        }

        JsonValueKind found = value.ValueKind;
        if (found == kind || (kind == JsonValueKind.True && found == JsonValueKind.False))
        {
            return true;
        }

        if (found != JsonValueKind.Null)
        {
            Problem(name + " is " + Describe(found) + ", not " + Describe(kind) + ".");
        }

        return false;
    }

    public float ReadFloat(JsonElement data, string name, float fallback)
    {
        JsonElement value;
        float number;
        if (!Find(data, name, JsonValueKind.Number, out value) || !TryReadNumber(name, value, out number))
        {
            return fallback;
        }

        return number;
    }

    /// <summary>A number held between <paramref name="least"/> and <paramref name="most"/>.</summary>
    public float ReadFloat(JsonElement data, string name, float fallback, float least, float most)
    {
        float number = ReadFloat(data, name, fallback);
        if (number < least || number > most)
        {
            float held = Math.Clamp(number, least, most);
            Problem(string.Format(CultureInfo.InvariantCulture, "{0} is {1}, outside {2} to {3}, so {4} is used.", name, number, least, most, held));
            return held;
        }

        return number;
    }

    public int ReadInt(JsonElement data, string name, int fallback)
    {
        JsonElement value;
        int number;
        if (!Find(data, name, JsonValueKind.Number, out value))
        {
            return fallback;
        }

        if (!value.TryGetInt32(out number))
        {
            Problem(name + " is not a whole number.");
            return fallback;
        }

        return number;
    }

    public bool ReadBool(JsonElement data, string name, bool fallback)
    {
        JsonElement value;
        if (!Find(data, name, JsonValueKind.True, out value))
        {
            return fallback;
        }

        return value.ValueKind == JsonValueKind.True;
    }

    public string ReadString(JsonElement data, string name, string fallback)
    {
        JsonElement value;
        if (!Find(data, name, JsonValueKind.String, out value))
        {
            return fallback;
        }

        return value.GetString()!;
    }

    /// <summary>A string the file may set to null: the fallback when it leaves the field out, null when it gives null.</summary>
    public string? ReadOptionalString(JsonElement data, string name, string? fallback)
    {
        if (IsNull(data, name))
        {
            return null;
        }

        JsonElement value;
        if (!Find(data, name, JsonValueKind.String, out value))
        {
            return fallback;
        }

        return value.GetString();
    }

    public float? ReadOptionalFloat(JsonElement data, string name, float? fallback)
    {
        if (IsNull(data, name))
        {
            return null;
        }

        JsonElement value;
        float number;
        if (!Find(data, name, JsonValueKind.Number, out value) || !TryReadNumber(name, value, out number))
        {
            return fallback;
        }

        return number;
    }

    public bool? ReadOptionalBool(JsonElement data, string name, bool? fallback)
    {
        if (IsNull(data, name))
        {
            return null;
        }

        JsonElement value;
        if (!Find(data, name, JsonValueKind.True, out value))
        {
            return fallback;
        }

        return value.ValueKind == JsonValueKind.True;
    }

    public Vector2 ReadVector2(JsonElement data, string name, Vector2 fallback)
    {
        Span<float> numbers = stackalloc float[2];
        if (!ReadNumbers(data, name, numbers))
        {
            return fallback;
        }

        return new Vector2(numbers[0], numbers[1]);
    }

    public Vector3 ReadVector3(JsonElement data, string name, Vector3 fallback)
    {
        Span<float> numbers = stackalloc float[3];
        if (!ReadNumbers(data, name, numbers))
        {
            return fallback;
        }

        return new Vector3(numbers[0], numbers[1], numbers[2]);
    }

    public Vector4 ReadVector4(JsonElement data, string name, Vector4 fallback)
    {
        Span<float> numbers = stackalloc float[4];
        if (!ReadNumbers(data, name, numbers))
        {
            return fallback;
        }

        return new Vector4(numbers[0], numbers[1], numbers[2], numbers[3]);
    }

    /// <summary>A rotation as x, y, z and w.</summary>
    public Quaternion ReadQuaternion(JsonElement data, string name, Quaternion fallback)
    {
        Span<float> numbers = stackalloc float[4];
        if (!ReadNumbers(data, name, numbers))
        {
            return fallback;
        }

        return new Quaternion(numbers[0], numbers[1], numbers[2], numbers[3]);
    }

    /// <summary>An enum by its name, case ignored; a name it does not know is a problem and keeps the fallback.</summary>
    public T ReadEnum<T>(JsonElement data, string name, T fallback)
        where T : struct, Enum
    {
        JsonElement value;
        if (!Find(data, name, JsonValueKind.String, out value))
        {
            return fallback;
        }

        string text = value.GetString()!;
        T parsed;
        if (Enum.TryParse<T>(text, true, out parsed))
        {
            return parsed;
        }

        Problem("'" + text + "' is not a value of " + name + ".");
        return fallback;
    }

    /// <summary>An enum the file may set to null: the fallback when it leaves the field out, null when it gives null.</summary>
    public T? ReadOptionalEnum<T>(JsonElement data, string name, T? fallback)
        where T : struct, Enum
    {
        if (IsNull(data, name))
        {
            return null;
        }

        JsonElement value;
        if (!Find(data, name, JsonValueKind.String, out value))
        {
            return fallback;
        }

        string text = value.GetString()!;
        T parsed;
        if (Enum.TryParse<T>(text, true, out parsed))
        {
            return parsed;
        }

        Problem("'" + text + "' is not a value of " + name + ".");
        return fallback;
    }

    /// <summary>A tag by its name; a name the game never declared is a problem and gives no tag.</summary>
    public Tag ReadTag(JsonElement data, string name, Tag fallback)
    {
        JsonElement value;
        if (!Find(data, name, JsonValueKind.String, out value))
        {
            return fallback;
        }

        return FindTag(value.GetString()!);
    }

    public Tag FindTag(string text)
    {
        if (text.Length == 0)
        {
            return Tag.None;
        }

        Tag tag;
        if (Tags is not null && Tags.TryGet(text, out tag))
        {
            return tag;
        }

        Problem("the tag '" + text + "' is not declared.");
        return Tag.None;
    }

    public List<string> ReadStringList(JsonElement data, string name, List<string> fallback)
    {
        JsonElement value;
        if (!Find(data, name, JsonValueKind.Array, out value))
        {
            return fallback;
        }

        List<string> strings = new List<string>(value.GetArrayLength());
        foreach (JsonElement item in value.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                strings.Add(item.GetString()!);
            }
            else
            {
                Problem(name + " holds " + Describe(item.ValueKind) + " among its strings.");
            }
        }

        return strings;
    }

    public string[] ReadStringArray(JsonElement data, string name, IReadOnlyList<string> fallback)
    {
        JsonElement value;
        if (!Find(data, name, JsonValueKind.Array, out value))
        {
            string[] copy = new string[fallback.Count];
            for (int index = 0; index < copy.Length; index++)
            {
                copy[index] = fallback[index];
            }

            return copy;
        }

        List<string> strings = ReadStringList(data, name, new List<string>());
        return strings.ToArray();
    }

    public List<float> ReadFloatList(JsonElement data, string name, List<float> fallback)
    {
        JsonElement value;
        if (!Find(data, name, JsonValueKind.Array, out value))
        {
            return fallback;
        }

        float[] numbers = ToFloats(name, value);
        return new List<float>(numbers);
    }

    public float[] ReadFloatArray(JsonElement data, string name, float[] fallback)
    {
        JsonElement value;
        if (!Find(data, name, JsonValueKind.Array, out value))
        {
            return fallback;
        }

        return ToFloats(name, value);
    }

    /// <summary>Numbers some of which the file may leave null.</summary>
    public List<float?> ReadOptionalFloatList(JsonElement data, string name, List<float?> fallback)
    {
        JsonElement value;
        if (!Find(data, name, JsonValueKind.Array, out value))
        {
            return fallback;
        }

        List<float?> numbers = new List<float?>(value.GetArrayLength());
        foreach (JsonElement item in value.EnumerateArray())
        {
            float number;
            if (item.ValueKind == JsonValueKind.Number && TryReadNumber(name, item, out number))
            {
                numbers.Add(number);
                continue;
            }

            if (item.ValueKind != JsonValueKind.Null && item.ValueKind != JsonValueKind.Number)
            {
                Problem(name + " holds " + Describe(item.ValueKind) + " among its numbers.");
            }

            numbers.Add(null);
        }

        return numbers;
    }

    public int[] ReadIntArray(JsonElement data, string name, int[] fallback)
    {
        JsonElement value;
        if (!Find(data, name, JsonValueKind.Array, out value))
        {
            return fallback;
        }

        return ToInts(name, value);
    }

    public List<int>? ReadIntList(JsonElement data, string name, List<int>? fallback)
    {
        JsonElement value;
        if (!Find(data, name, JsonValueKind.Array, out value))
        {
            return fallback;
        }

        int[] numbers = ToInts(name, value);
        return new List<int>(numbers);
    }

    public List<int[]>? ReadIntArrayList(JsonElement data, string name, List<int[]>? fallback)
    {
        JsonElement value;
        if (!Find(data, name, JsonValueKind.Array, out value))
        {
            return fallback;
        }

        List<int[]> rows = new List<int[]>(value.GetArrayLength());
        foreach (JsonElement item in value.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Array)
            {
                rows.Add(ToInts(name, item));
            }
            else
            {
                Problem(name + " holds " + Describe(item.ValueKind) + " among its rows.");
            }
        }

        return rows;
    }

    public List<Vector2> ReadVector2List(JsonElement data, string name, List<Vector2> fallback)
    {
        JsonElement value;
        if (!Find(data, name, JsonValueKind.Array, out value))
        {
            return fallback;
        }

        List<Vector2> points = new List<Vector2>(value.GetArrayLength());
        Span<float> numbers = stackalloc float[2];
        foreach (JsonElement item in value.EnumerateArray())
        {
            if (FieldReader.TryReadNumbers(item, numbers))
            {
                points.Add(new Vector2(numbers[0], numbers[1]));
            }
            else
            {
                Problem(name + " holds a point that is not two numbers.");
            }
        }

        return points;
    }

    public List<Tag> ReadTagList(JsonElement data, string name, List<Tag> fallback)
    {
        List<string> names = ReadStringList(data, name, new List<string>());
        if (names.Count == 0)
        {
            JsonElement value;
            if (!Find(data, name, JsonValueKind.Array, out value))
            {
                return fallback;
            }
        }

        List<Tag> tags = new List<Tag>(names.Count);
        foreach (string text in names)
        {
            Tag tag = FindTag(text);
            if (!tag.IsNone)
            {
                tags.Add(tag);
            }
        }

        return tags;
    }

    public Dictionary<string, float> ReadFloatMap(JsonElement data, string name, Dictionary<string, float> fallback)
    {
        JsonElement value;
        if (!Find(data, name, JsonValueKind.Object, out value))
        {
            return fallback;
        }

        Dictionary<string, float> map = new Dictionary<string, float>(StringComparer.Ordinal);
        foreach (JsonProperty property in value.EnumerateObject())
        {
            float number;
            if (property.Value.ValueKind == JsonValueKind.Number)
            {
                if (TryReadNumber(property.Name, property.Value, out number))
                {
                    map[property.Name] = number;
                }
            }
            else
            {
                Problem(name + "'s " + property.Name + " is " + Describe(property.Value.ValueKind) + ", not a number.");
            }
        }

        return map;
    }

    public Dictionary<string, string> ReadStringMap(JsonElement data, string name, Dictionary<string, string> fallback)
    {
        JsonElement value;
        if (!Find(data, name, JsonValueKind.Object, out value))
        {
            return fallback;
        }

        Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (JsonProperty property in value.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.String)
            {
                map[property.Name] = property.Value.GetString()!;
            }
            else
            {
                Problem(name + "'s " + property.Name + " is " + Describe(property.Value.ValueKind) + ", not a string.");
            }
        }

        return map;
    }

    public Dictionary<string, List<string>> ReadStringListMap(JsonElement data, string name, Dictionary<string, List<string>> fallback)
    {
        JsonElement value;
        if (!Find(data, name, JsonValueKind.Object, out value))
        {
            return fallback;
        }

        Dictionary<string, List<string>> map = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (JsonProperty property in value.EnumerateObject())
        {
            map[property.Name] = ReadStringList(value, property.Name, new List<string>());
        }

        return map;
    }

    /// <summary>A part of the file given as an object; the fallback when the data leaves it out.</summary>
    public T ReadObject<T>(JsonElement data, string name, T fallback)
        where T : class, IAnimationData, new()
    {
        JsonElement value;
        if (!Find(data, name, JsonValueKind.Object, out value))
        {
            return fallback;
        }

        T part = new T();
        part.Read(value, this);
        return part;
    }

    public T? ReadOptionalObject<T>(JsonElement data, string name, T? fallback)
        where T : class, IAnimationData, new()
    {
        if (IsNull(data, name))
        {
            return null;
        }

        JsonElement value;
        if (!Find(data, name, JsonValueKind.Object, out value))
        {
            return fallback;
        }

        T part = new T();
        part.Read(value, this);
        return part;
    }

    public List<T> ReadObjects<T>(JsonElement data, string name, List<T> fallback)
        where T : class, IAnimationData, new()
    {
        JsonElement value;
        if (!Find(data, name, JsonValueKind.Array, out value))
        {
            return fallback;
        }

        return ReadObjects<T>(value);
    }

    public List<T> ReadObjects<T>(JsonElement array)
        where T : class, IAnimationData, new()
    {
        List<T> parts = new List<T>();
        foreach (JsonElement item in array.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                Problem("an entry of a list is not an object.");
                continue;
            }

            T part = new T();
            part.Read(item, this);
            parts.Add(part);
        }

        return parts;
    }

    public Dictionary<string, T> ReadObjectMap<T>(JsonElement data, string name, Dictionary<string, T> fallback)
        where T : class, IAnimationData, new()
    {
        JsonElement value;
        if (!Find(data, name, JsonValueKind.Object, out value))
        {
            return fallback;
        }

        Dictionary<string, T> map = new Dictionary<string, T>(StringComparer.Ordinal);
        foreach (JsonProperty property in value.EnumerateObject())
        {
            T part = new T();
            JsonElement item;
            if (Find(value, property.Name, JsonValueKind.Object, out item))
            {
                part.Read(item, this);
            }

            map[property.Name] = part;
        }

        return map;
    }

    public Dictionary<string, List<T>> ReadObjectListMap<T>(JsonElement data, string name, Dictionary<string, List<T>> fallback)
        where T : class, IAnimationData, new()
    {
        JsonElement value;
        if (!Find(data, name, JsonValueKind.Object, out value))
        {
            return fallback;
        }

        Dictionary<string, List<T>> map = new Dictionary<string, List<T>>(StringComparer.Ordinal);
        foreach (JsonProperty property in value.EnumerateObject())
        {
            JsonElement items;
            if (Find(value, property.Name, JsonValueKind.Array, out items))
            {
                map[property.Name] = ReadObjects<T>(items);
            }
        }

        return map;
    }

    /// <summary>A pose graph's nodes, each made by its <c>type</c>; one of a type nobody registered is a problem and is left out.</summary>
    public List<GraphNode> ReadNodes(JsonElement data, string name, List<GraphNode> fallback)
    {
        JsonElement value;
        if (!Find(data, name, JsonValueKind.Array, out value))
        {
            return fallback;
        }

        List<GraphNode> nodes = new List<GraphNode>();
        foreach (JsonElement item in value.EnumerateArray())
        {
            string type = ReadString(item, "type", string.Empty);
            GraphNode? node = Types.CreateNode(type);
            if (node is null)
            {
                Problem("no node is of the type '" + type + "'.");
                continue;
            }

            node.Read(item, this);
            nodes.Add(node);
        }

        return nodes;
    }

    public List<TimelineClip> ReadTimelineClips(JsonElement data, string name, List<TimelineClip> fallback)
    {
        JsonElement value;
        if (!Find(data, name, JsonValueKind.Array, out value))
        {
            return fallback;
        }

        List<TimelineClip> clips = new List<TimelineClip>();
        foreach (JsonElement item in value.EnumerateArray())
        {
            string type = ReadString(item, "type", string.Empty);
            TimelineClip? clip = Types.CreateTimelineClip(type);
            if (clip is null)
            {
                Problem("no timeline clip is of the type '" + type + "'.");
                continue;
            }

            clip.Read(item, this);
            clips.Add(clip);
        }

        return clips;
    }

    /// <summary>
    /// A machine's conditions: the animation's own by their <c>type</c> (a parameter, a tag the actor holds, the state done),
    /// any other through the game's rules, asked about the actor.
    /// </summary>
    public List<AnimationCondition> ReadConditions(JsonElement data, string name, List<AnimationCondition> fallback)
    {
        JsonElement value;
        if (!Find(data, name, JsonValueKind.Array, out value))
        {
            return fallback;
        }

        List<AnimationCondition> conditions = new List<AnimationCondition>();
        foreach (JsonElement item in value.EnumerateArray())
        {
            string type = AnimationJson.ReadString(item, "type", string.Empty);
            AnimationCondition? condition = Types.CreateCondition(type);
            if (condition is not null)
            {
                Skip(item, "type");
                condition.Read(item, this);
                conditions.Add(condition);
                continue;
            }

            if (Rules is null)
            {
                Problem("no condition is of the type '" + type + "'.");
                continue;
            }

            try
            {
                Condition rule = Rules.ReadCondition(item);
                conditions.Add(new RuleCondition(rule));
            }
            catch (Exception exception) when (RuleTypes.IsDataFault(exception))
            {
                Problem(exception.Message);
            }
        }

        return conditions;
    }

    public List<Effect> ReadEffects(JsonElement data, string name, List<Effect> fallback)
    {
        JsonElement value;
        if (!Find(data, name, JsonValueKind.Array, out value))
        {
            return fallback;
        }

        List<Effect> effects = new List<Effect>();
        if (Rules is null)
        {
            Problem("effects need the game's rules.");
            return effects;
        }

        foreach (JsonElement item in value.EnumerateArray())
        {
            try
            {
                effects.Add(Rules.ReadEffect(item));
            }
            catch (Exception exception) when (RuleTypes.IsDataFault(exception))
            {
                Problem(exception.Message);
            }
        }

        return effects;
    }

    private int[] ToInts(string name, JsonElement array)
    {
        int[] numbers = new int[array.GetArrayLength()];
        int at = 0;
        foreach (JsonElement item in array.EnumerateArray())
        {
            int number;
            if (item.ValueKind == JsonValueKind.Number && item.TryGetInt32(out number))
            {
                numbers[at] = number;
            }
            else
            {
                Problem(name + " holds " + Describe(item.ValueKind) + " among its whole numbers.");
            }

            at++;
        }

        return numbers;
    }

    // A number beyond what is taken for one is told, and false.
    private bool TryReadNumber(string name, JsonElement value, out float number)
    {
        if (FieldReader.TryReadNumber(value, out number))
        {
            return true;
        }

        Problem(name + " is " + value.GetRawText() + ", beyond what it holds, so it is left out.");
        return false;
    }

    private float[] ToFloats(string name, JsonElement array)
    {
        float[] numbers = new float[array.GetArrayLength()];
        int at = 0;
        foreach (JsonElement item in array.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Number)
            {
                TryReadNumber(name, item, out numbers[at]);
            }
            else
            {
                Problem(name + " holds " + Describe(item.ValueKind) + " among its numbers.");
            }

            at++;
        }

        return numbers;
    }

    /// <summary>Reads the field's array of exactly as many numbers as the span holds; another field is a problem.</summary>
    private bool ReadNumbers(JsonElement data, string name, Span<float> numbers)
    {
        JsonElement value;
        if (!Find(data, name, JsonValueKind.Array, out value))
        {
            return false;
        }

        if (!FieldReader.TryReadNumbers(value, numbers))
        {
            Problem(name + " is not " + numbers.Length + " numbers.");
            return false;
        }

        return true;
    }

    private bool IsNull(JsonElement data, string name)
    {
        JsonElement value;
        return TryGet(data, name, out value) && value.ValueKind == JsonValueKind.Null;
    }

    private bool TryGet(JsonElement data, string name, out JsonElement value)
    {
        value = default;
        if (data.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        bool found = data.TryGetProperty(name, out value);
        if (_asked is not null && found)
        {
            _asked.Add(0, value);
        }
        else if (_asked is not null)
        {
            _asked.Open(0, data);
        }

        return found;
    }

    private static string Describe(JsonValueKind kind)
    {
        switch (kind)
        {
            case JsonValueKind.Object:
                return "an object";
            case JsonValueKind.Array:
                return "a list";
            case JsonValueKind.String:
                return "a string";
            case JsonValueKind.Number:
                return "a number";
            case JsonValueKind.True:
            case JsonValueKind.False:
                return "a bool";
            case JsonValueKind.Null:
                return "null";
            default:
                return "nothing";
        }
    }
}
