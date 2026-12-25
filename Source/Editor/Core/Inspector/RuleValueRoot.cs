using System;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;

using Straylight.Editor.Core.Scenes;
using Straylight.Framework.Rules;

namespace Straylight.Editor.Core.Inspector;

/// <summary>
/// The conditions, effects or requirement of a definition as the JSON its file has for them, so they are edited as those of a scene
/// are. A rule that can't be read yet, as one whose tag is still to be chosen, is held here and says why; the definition keeps the last
/// that could.
/// </summary>
public sealed class RuleValueRoot : IJsonRoot
{
    private const string ConditionsKey = "conditions";
    private const string EffectsKey = "effects";
    private const string ModeKey = "mode";

    private static readonly string[] _modes = new string[] { "all", "any" };

    private readonly IEditableValue _value;
    private readonly RuleTypes _rules;
    private JsonObject? _held;

    private RuleValueRoot(IEditableValue value, RuleTypes rules)
    {
        _value = value;
        _rules = rules;
    }

    /// <summary>Why the last edit can't be read yet; empty when it was.</summary>
    public string Problem { get; private set; } = string.Empty;

    public RuleTypes? Rules
    {
        get { return _rules; }
    }

    public EditorScene? Scene
    {
        get { return null; }
    }

    /// <summary>The field of a value that is conditions, effects or a requirement; null for any other.</summary>
    internal static FieldViewModel? CreateField(IEditableValue value, JsonSerializerOptions options, FindContentFiles? files)
    {
        bool isConditions = value.Type == typeof(ConditionSet);
        bool isEffects = value.Type == typeof(EffectList);
        if (!isConditions && !isEffects && value.Type != typeof(Requirement))
        {
            return null;
        }

        RuleTypes? rules = RuleTypes.Find(options);
        if (rules is null)
        {
            return null;
        }

        RuleValueRoot root = new RuleValueRoot(value, rules);
        JsonFieldValue whole = new JsonFieldValue(root, value.Label, Array.Empty<string>(), new JsonObject());
        if (isEffects)
        {
            JsonFieldValue effects = whole.GetChild(EffectsKey, new JsonArray(), value.Label);
            return new JsonListFieldViewModel(effects, files, root);
        }

        if (isConditions)
        {
            JsonFieldValue conditions = whole.GetChild(ConditionsKey, new JsonArray(), value.Label);
            return new JsonListFieldViewModel(conditions, files, root);
        }

        return new RequirementFieldViewModel(whole, root, files);
    }

    public JsonNode? Read()
    {
        if (_held is not null)
        {
            return _held;
        }

        object? value = _value.Get();
        JsonNode? node = null;
        if (value is not null)
        {
            string json = _value.ToJson(value);
            node = JsonNode.Parse(json);
        }

        JsonObject? whole = node as JsonObject;
        if (whole is not null)
        {
            return whole;
        }

        whole = new JsonObject();
        if (node is not null)
        {
            string key = _value.Type == typeof(EffectList) ? EffectsKey : ConditionsKey;
            whole.Add(key, node);
        }

        return whole;
    }

    public void Write(JsonNode? value)
    {
        JsonObject? whole = value as JsonObject;
        if (whole is null)
        {
            whole = new JsonObject();
        }

        JsonNode written = Shorten(whole);
        try
        {
            string json = written.ToJsonString();
            JsonTypeInfo info = _value.Options!.GetTypeInfo(_value.Type);
            object? read = JsonSerializer.Deserialize(json, info);
            _held = null;
            Problem = string.Empty;
            _value.Set(read);
        }
        catch (Exception exception) when (RuleTypes.IsDataFault(exception))
        {
            _held = (JsonObject)whole.DeepClone();
            Problem = exception.Message;
        }
    }

    public bool TryGetChoices(string key, out string[] words)
    {
        words = _modes;
        return string.Equals(key, ModeKey, StringComparison.Ordinal);
    }

    public bool TryGetFiles(string key, out string[] extensions)
    {
        extensions = Array.Empty<string>();
        return false;
    }

    public bool NamesEntity(string? rule, string key)
    {
        return false;
    }

    /// <summary>A requirement's check.</summary>
    public bool NamesTag(string key)
    {
        return string.Equals(key, "check", StringComparison.Ordinal);
    }

    public bool TryGetRange(string key, out double minimum, out double maximum)
    {
        minimum = double.NegativeInfinity;
        maximum = double.PositiveInfinity;
        return false;
    }

    // As files write it: a list alone, unless any of the conditions is enough.
    private JsonNode Shorten(JsonObject whole)
    {
        if (_value.Type == typeof(EffectList))
        {
            return TakeList(whole, EffectsKey);
        }

        JsonNode list = TakeList(whole, ConditionsKey);
        if (_value.Type == typeof(ConditionSet))
        {
            JsonNode? mode = whole[ModeKey];
            if (mode is null || string.Equals(mode.ToString(), _modes[0], StringComparison.OrdinalIgnoreCase))
            {
                return list;
            }

            JsonObject set = new JsonObject();
            set.Add(ModeKey, mode.DeepClone());
            set.Add(ConditionsKey, list);
            return set;
        }

        JsonObject requirement = (JsonObject)whole.DeepClone();
        JsonArray? conditions = list as JsonArray;
        if (conditions is not null && conditions.Count == 0)
        {
            requirement.Remove(ConditionsKey);
        }

        JsonNode? check = requirement["check"];
        if (check is not null && check.ToString().Length == 0)
        {
            requirement.Remove("check");
        }

        return requirement;
    }

    private static JsonNode TakeList(JsonObject whole, string key)
    {
        JsonNode? list = whole[key];
        if (list is null)
        {
            return new JsonArray();
        }

        return list.DeepClone();
    }
}
