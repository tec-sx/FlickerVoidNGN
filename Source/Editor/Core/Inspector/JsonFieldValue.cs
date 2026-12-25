using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Scenes;
using Straylight.Framework.Rules;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Inspector;

/// <summary>
/// One value inside a component's JSON on an entity, found by its keys from the component down; its type is read from the value it
/// holds (a number, a switch, a text, two or three numbers, a rotation, a list of texts, an object). Writes go to its root, such as the
/// edited scene, as a copy of the whole root with the value replaced.
/// </summary>
public sealed class JsonFieldValue : IEditableValue
{
    private readonly IJsonRoot _root;
    private readonly string _name;
    private readonly string[] _path;
    private readonly JsonNode? _fallback;

    /// <param name="path">The keys from the component's object to the value; empty for the component itself.</param>
    /// <param name="fallback">What the value is when the component doesn't hold it, such as a transform's scale of one.</param>
    public JsonFieldValue(EditorScene scene, Entity entity, string kind, string[] path, JsonNode? fallback)
        : this(new ComponentJsonRoot(scene, entity, kind), kind, path, fallback)
    {
    }

    /// <param name="name">What the root itself is called, the label of a value with an empty path.</param>
    /// <param name="path">The keys from the root's object to the value; empty for the root itself.</param>
    /// <param name="fallback">What the value is when the root doesn't hold it.</param>
    public JsonFieldValue(IJsonRoot root, string name, string[] path, JsonNode? fallback)
    {
        _root = root;
        _name = name;
        _path = path;
        _fallback = fallback;
        string key = name;
        if (path.Length > 0)
        {
            key = path[path.Length - 1];
        }

        Key = key;
        JsonNode? node = Read();
        Label = GetLabel(key, node, IsItem());
        JsonArray? list = node as JsonArray;
        // An empty list whose kinds the root names tells that it is one.
        bool isRules = list is not null && list.Count == 0 && path.Length == 1 && root.GetForms(key) is not null;
        Type type = isRules ? typeof(JsonArray) : GetType(key, node);
        bool isWhole = type == typeof(float) && path.Length == 1 && root.IsWhole(key);
        Type = isWhole ? typeof(int) : type;
    }

    public string Key { get; }

    public bool IsTransform
    {
        get { return _name == "transform" && _path.Length == 1; }
    }

    /// <summary>The words a text value takes, where its root names them; false for a free text or another type.</summary>
    public bool TryGetChoices(out string[] words)
    {
        if (Type != typeof(string))
        {
            words = Array.Empty<string>();
            return false;
        }

        RuleForm? form = FindForm();
        if (form is not null)
        {
            return form.TryGetWords(Key, out words);
        }

        return _root.TryGetChoices(Key, out words);
    }

    /// <summary>The file types a text value names a content file of, where its root names them; false for any other.</summary>
    public bool TryGetFiles(out string[] extensions)
    {
        if (Type != typeof(string))
        {
            extensions = Array.Empty<string>();
            return false;
        }

        return _root.TryGetFiles(Key, out extensions);
    }

    /// <summary>Whether this text value names an entity by its id, where its root or the rule it sits in says so.</summary>
    public bool NamesEntity()
    {
        if (Type != typeof(string) || _path.Length == 0)
        {
            return false;
        }

        string? rule = FindRule();
        return _root.NamesEntity(rule, Key);
    }

    /// <summary>Whether this text value names a tag, where its root or the rule it sits in says so.</summary>
    public bool NamesTag()
    {
        if (Type != typeof(string) || _path.Length == 0)
        {
            return false;
        }

        RuleForm? form = FindForm();
        if (form is not null)
        {
            return form.NamesTag(Key);
        }

        return _root.NamesTag(Key);
    }

    /// <summary>The kinds of condition and effect its game has, or null.</summary>
    public RuleTypes? Rules
    {
        get { return _root.Rules; }
    }

    /// <summary>The kinds the list this is or sits in takes, where its root names them rather than its game; null for any other.</summary>
    public IReadOnlyDictionary<string, RuleForm>? Forms
    {
        get { return _path.Length == 0 ? null : _root.GetForms(_path[0]); }
    }

    /// <summary>The fields a kind of rule takes here; null for one that isn't known.</summary>
    public RuleForm? FindForm(string kind)
    {
        IReadOnlyDictionary<string, RuleForm>? forms = Forms;
        if (forms is not null)
        {
            RuleForm? form;
            forms.TryGetValue(kind, out form);
            return form;
        }

        return _root.Rules?.FindForm(kind);
    }

    // What the kind of the rule it sits in says of its fields.
    private RuleForm? FindForm()
    {
        string? rule = _path.Length > 0 ? FindRule() : null;
        return rule is null ? null : FindForm(rule);
    }

    /// <summary>The scene whose entities a value naming one picks from, or null.</summary>
    public EditorScene? Scene
    {
        get { return _root.Scene; }
    }

    public string Label { get; private set; }

    /// <summary>The kind of the nearest condition or effect this value sits in, below the root: an object with a <c>type</c>.</summary>
    private string? FindRule()
    {
        string? rule = null;
        JsonNode? node = _root.Read();
        for (int index = 0; index < _path.Length - 1 && node is not null; index++)
        {
            node = GetChild(node, _path[index]);
            JsonObject? obj = node as JsonObject;
            if (obj is null)
            {
                continue;
            }

            JsonValue? type = obj["type"] as JsonValue;
            string? text;
            if (type is not null && type.TryGetValue(out text) && !string.IsNullOrEmpty(text))
            {
                rule = text;
            }
        }

        return rule;
    }

    public Type Type { get; }

    public bool CanWrite
    {
        get { return Type != typeof(JsonNode); }
    }

    public bool AcceptsNull
    {
        get { return false; }
    }

    public JsonSerializerOptions? Options
    {
        get { return null; }
    }

    /// <summary>The range its root names for a number, or for two, as an <see cref="EditRangeAttribute"/>; null for anything else.</summary>
    public TAttribute? GetAttribute<TAttribute>()
        where TAttribute : Attribute
    {
        if (typeof(TAttribute) != typeof(EditRangeAttribute))
        {
            return null;
        }

        if (Type != typeof(float) && Type != typeof(double) && Type != typeof(int) && Type != typeof(Vector2))
        {
            return null;
        }

        double minimum;
        double maximum;
        RuleForm? form = FindForm();
        bool isRanged;
        if (form is not null)
        {
            isRanged = form.TryGetRange(Key, out minimum, out maximum);
        }
        else
        {
            isRanged = _root.TryGetRange(Key, out minimum, out maximum);
        }

        if (!isRanged)
        {
            return null;
        }

        EditRangeAttribute range = new EditRangeAttribute(minimum, maximum);
        return range as TAttribute;
    }

    /// <summary>The values this object holds, each a field of its own: those the file has, then those only the defaults have.</summary>
    public List<JsonFieldValue> GetChildren()
    {
        List<JsonFieldValue> children = new List<JsonFieldValue>();
        JsonObject? held = ReadHeld() as JsonObject;
        JsonObject? defaults = _fallback as JsonObject;
        List<string> keys = new List<string>();
        if (defaults is not null)
        {
            foreach (KeyValuePair<string, JsonNode?> property in defaults)
            {
                keys.Add(property.Key);
            }
        }

        if (held is not null)
        {
            foreach (KeyValuePair<string, JsonNode?> property in held)
            {
                if (!keys.Contains(property.Key))
                {
                    keys.Add(property.Key);
                }
            }
        }

        for (int index = 0; index < keys.Count; index++)
        {
            string[] path = new string[_path.Length + 1];
            Array.Copy(_path, path, _path.Length);
            path[_path.Length] = keys[index];
            JsonNode? fallback = null;
            if (defaults is not null && defaults[keys[index]] is JsonNode found)
            {
                fallback = found.DeepClone();
            }

            children.Add(new JsonFieldValue(_root, _name, path, fallback));
        }

        return children;
    }

    /// <summary>The value under a key of this object, <paramref name="fallback"/> where it holds none.</summary>
    /// <param name="label">What it is called; null names it by its key.</param>
    public JsonFieldValue GetChild(string key, JsonNode? fallback, string? label = null)
    {
        string[] path = new string[_path.Length + 1];
        Array.Copy(_path, path, _path.Length);
        path[_path.Length] = key;
        JsonFieldValue child = new JsonFieldValue(_root, _name, path, fallback);
        if (label is not null)
        {
            child.Label = label;
        }

        return child;
    }

    /// <summary>The items this list holds, each a field of its own.</summary>
    public List<JsonFieldValue> GetItems()
    {
        List<JsonFieldValue> items = new List<JsonFieldValue>();
        JsonArray? held = Read() as JsonArray;
        if (held is null)
        {
            return items;
        }

        for (int index = 0; index < held.Count; index++)
        {
            string[] path = new string[_path.Length + 1];
            Array.Copy(_path, path, _path.Length);
            path[_path.Length] = index.ToString(CultureInfo.InvariantCulture);
            items.Add(new JsonFieldValue(_root, _name, path, null));
        }

        return items;
    }

    public object? Get()
    {
        JsonNode? node = Read();
        if (Type == typeof(float))
        {
            return ReadFloat(node);
        }

        if (Type == typeof(int))
        {
            return (int)Math.Round(ReadNumber(node));
        }

        if (Type == typeof(bool))
        {
            JsonValue? value = node as JsonValue;
            bool flag;
            return value is not null && value.TryGetValue(out flag) && flag;
        }

        if (Type == typeof(string))
        {
            JsonValue? value = node as JsonValue;
            string? text;
            if (value is not null && value.TryGetValue(out text))
            {
                return text;
            }

            return string.Empty;
        }

        if (Type == typeof(Vector2))
        {
            JsonArray? array = node as JsonArray;
            if (array is null || array.Count < 2)
            {
                return Vector2.Zero;
            }

            return new Vector2(ReadFloat(array[0]), ReadFloat(array[1]));
        }

        if (Type == typeof(Vector3))
        {
            JsonArray? array = node as JsonArray;
            if (array is null)
            {
                float uniform = ReadFloat(node);
                return new Vector3(uniform, uniform, uniform);
            }

            return new Vector3(ReadFloat(array[0]), ReadFloat(array[1]), ReadFloat(array[2]));
        }

        if (Type == typeof(Quaternion))
        {
            JsonArray? array = node as JsonArray;
            if (array is null || array.Count < 4)
            {
                return Quaternion.Identity;
            }

            Quaternion rotation = new Quaternion(ReadFloat(array[0]), ReadFloat(array[1]), ReadFloat(array[2]), ReadFloat(array[3]));
            if (rotation.LengthSquared() < 1e-12f)
            {
                return Quaternion.Identity;
            }

            return Quaternion.Normalize(rotation);
        }

        if (Type == typeof(string[]))
        {
            JsonArray? array = node as JsonArray;
            List<string> items = new List<string>();
            if (array is not null)
            {
                for (int index = 0; index < array.Count; index++)
                {
                    JsonValue? value = array[index] as JsonValue;
                    string? text;
                    if (value is not null && value.TryGetValue(out text) && text is not null)
                    {
                        items.Add(text);
                    }
                }
            }

            return items.ToArray();
        }

        return node;
    }

    public void Set(object? value)
    {
        JsonNode? written = ToNode(value);
        if (_path.Length == 0)
        {
            _root.Write(written);
            return;
        }

        JsonNode? component = _root.Read();
        JsonObject root;
        JsonObject? existing = component as JsonObject;
        if (existing is null)
        {
            root = new JsonObject();
        }
        else
        {
            root = (JsonObject)existing.DeepClone();
        }

        JsonNode parent = root;
        for (int index = 0; index < _path.Length - 1; index++)
        {
            JsonNode? next = GetChild(parent, _path[index]);
            if (next is null)
            {
                next = new JsonObject();
                SetChild(parent, _path[index], next);
            }

            parent = next;
        }

        SetChild(parent, _path[_path.Length - 1], written);
        _root.Write(root);
    }

    /// <summary>The value under a key of an object, or at an index of a list.</summary>
    private static JsonNode? GetChild(JsonNode container, string key)
    {
        JsonArray? array = container as JsonArray;
        if (array is not null)
        {
            int index = ReadIndex(key);
            if (index < 0 || index >= array.Count)
            {
                return null;
            }

            return array[index];
        }

        JsonObject? obj = container as JsonObject;
        if (obj is null)
        {
            return null;
        }

        return obj[key];
    }

    private static void SetChild(JsonNode container, string key, JsonNode? value)
    {
        JsonArray? array = container as JsonArray;
        if (array is not null)
        {
            int index = ReadIndex(key);
            if (index >= 0 && index < array.Count)
            {
                array[index] = value;
            }

            return;
        }

        JsonObject obj = (JsonObject)container;
        obj[key] = value;
    }

    private static int ReadIndex(string key)
    {
        int index;
        if (!int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out index))
        {
            return -1;
        }

        return index;
    }

    public string ToJson(object? value)
    {
        JsonNode? node = ToNode(value);
        if (node is null)
        {
            return "null";
        }

        return node.ToJsonString();
    }

    private JsonNode? Read()
    {
        JsonNode? node = ReadHeld();
        if (node is null)
        {
            return _fallback;
        }

        return node;
    }

    /// <summary>The value as the root holds it, or null where the root leaves it out.</summary>
    private JsonNode? ReadHeld()
    {
        JsonNode? node = _root.Read();
        for (int index = 0; index < _path.Length && node is not null; index++)
        {
            node = GetChild(node, _path[index]);
        }

        return node;
    }

    /// <summary>Whether this value is an item of a list rather than a value under a key.</summary>
    private bool IsItem()
    {
        if (_path.Length == 0)
        {
            return false;
        }

        JsonNode? node = _root.Read();
        for (int index = 0; index < _path.Length - 1 && node is not null; index++)
        {
            node = GetChild(node, _path[index]);
        }

        return node is JsonArray;
    }

    /// <summary>A value's label: its key, or for an item of a list the kind it names, such as Set Fact, else its number.</summary>
    private static string GetLabel(string key, JsonNode? node, bool item)
    {
        if (!item)
        {
            return DisplayNames.FromIdentifier(key);
        }

        JsonObject? obj = node as JsonObject;
        if (obj is not null)
        {
            JsonValue? type = obj["type"] as JsonValue;
            string? text;
            if (type is not null && type.TryGetValue(out text) && !string.IsNullOrEmpty(text))
            {
                return DisplayNames.FromIdentifier(text);
            }
        }

        int number = ReadIndex(key) + 1;
        return "Item " + number.ToString(CultureInfo.InvariantCulture);
    }

    private JsonNode? ToNode(object? value)
    {
        if (value is null)
        {
            return null;
        }

        if (value is float)
        {
            return JsonValue.Create(Round((float)value));
        }

        if (value is double)
        {
            return JsonValue.Create((double)value);
        }

        if (value is int)
        {
            return JsonValue.Create((int)value);
        }

        if (value is bool)
        {
            return JsonValue.Create((bool)value);
        }

        string? text = value as string;
        if (text is not null)
        {
            return JsonValue.Create(text);
        }

        if (value is Vector2)
        {
            Vector2 pair = (Vector2)value;
            JsonArray array = new JsonArray();
            array.Add(Round(pair.X));
            array.Add(Round(pair.Y));
            return array;
        }

        if (value is Vector3)
        {
            Vector3 vector = (Vector3)value;
            JsonArray array = new JsonArray();
            array.Add(Round(vector.X));
            array.Add(Round(vector.Y));
            array.Add(Round(vector.Z));
            return array;
        }

        if (value is Quaternion)
        {
            Quaternion rotation = (Quaternion)value;
            JsonArray array = new JsonArray();
            array.Add(Round(rotation.X));
            array.Add(Round(rotation.Y));
            array.Add(Round(rotation.Z));
            array.Add(Round(rotation.W));
            return array;
        }

        IEnumerable<string>? texts = value as IEnumerable<string>;
        if (texts is not null)
        {
            JsonArray array = new JsonArray();
            foreach (string item in texts)
            {
                array.Add(item);
            }

            return array;
        }

        JsonNode? node = value as JsonNode;
        if (node is not null)
        {
            return node.DeepClone();
        }

        return null;
    }

    /// <summary>The type a value is edited as, from what it holds and its key.</summary>
    private static Type GetType(string key, JsonNode? node)
    {
        JsonValue? value = node as JsonValue;
        if (value is not null)
        {
            JsonValueKind kind = value.GetValueKind();
            if (kind == JsonValueKind.Number)
            {
                if (string.Equals(key, "scale", StringComparison.Ordinal))
                {
                    return typeof(Vector3);
                }

                return typeof(float);
            }

            if (kind == JsonValueKind.True || kind == JsonValueKind.False)
            {
                return typeof(bool);
            }

            if (kind == JsonValueKind.String)
            {
                return typeof(string);
            }

            return typeof(JsonNode);
        }

        JsonArray? array = node as JsonArray;
        if (array is not null)
        {
            if (IsNumbers(array, 2))
            {
                return typeof(Vector2);
            }

            if (IsNumbers(array, 3))
            {
                return typeof(Vector3);
            }

            if (IsNumbers(array, 4) && key.Contains("otation", StringComparison.Ordinal))
            {
                return typeof(Quaternion);
            }

            // An empty list tells nothing of its items but by what it is called.
            if (array.Count == 0 && (key.EndsWith("onditions", StringComparison.Ordinal) || key.EndsWith("ffects", StringComparison.Ordinal)))
            {
                return typeof(JsonArray);
            }

            if (IsTexts(array))
            {
                return typeof(string[]);
            }

            if (IsObjects(array))
            {
                return typeof(JsonArray);
            }

            return typeof(JsonNode);
        }

        if (node is JsonObject)
        {
            return typeof(JsonObject);
        }

        return typeof(JsonNode);
    }

    private static bool IsNumbers(JsonArray array, int count)
    {
        if (array.Count != count)
        {
            return false;
        }

        for (int index = 0; index < count; index++)
        {
            JsonValue? value = array[index] as JsonValue;
            if (value is null || value.GetValueKind() != JsonValueKind.Number)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsObjects(JsonArray array)
    {
        for (int index = 0; index < array.Count; index++)
        {
            if (array[index] is not JsonObject)
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsTexts(JsonArray array)
    {
        for (int index = 0; index < array.Count; index++)
        {
            JsonValue? value = array[index] as JsonValue;
            if (value is null || value.GetValueKind() != JsonValueKind.String)
            {
                return false;
            }
        }

        return true;
    }

    private static float ReadFloat(JsonNode? node)
    {
        return (float)ReadNumber(node);
    }

    private static double ReadNumber(JsonNode? node)
    {
        JsonValue? value = node as JsonValue;
        double number;
        if (value is not null && value.TryGetValue(out number))
        {
            return number;
        }

        // One written here as a whole number reads as nothing else.
        int whole;
        return value is not null && value.TryGetValue(out whole) ? whole : 0;
    }

    private static double Round(float value)
    {
        string text = value.ToString("R", CultureInfo.InvariantCulture);
        return double.Parse(text, CultureInfo.InvariantCulture);
    }
}
