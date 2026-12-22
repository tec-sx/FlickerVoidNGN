using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Straylight.Engine.Services.Logging;
using Straylight.Framework.Reading;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Rules;

/// <summary>
/// The kinds of condition and effect there are, by the name files use in <c>"type"</c>. The root declares its own (hasTag, fact;
/// setFact, addFact, grantTag, revokeTag); kits declare theirs, read through their generated JSON code. Looked up while loading,
/// never in a frame. Pattern: Registry.
/// </summary>
public sealed class RuleTypes
{
    private readonly TagRegistry _tags;
    private readonly EffectDepth _depth = new EffectDepth();
    private readonly Dictionary<string, Func<JsonElement, Condition>> _conditions = new Dictionary<string, Func<JsonElement, Condition>>(StringComparer.Ordinal);
    private readonly Dictionary<string, Func<JsonElement, Effect>> _effects = new Dictionary<string, Func<JsonElement, Effect>>(StringComparer.Ordinal);
    private readonly HashSet<string> _entities = new HashSet<string>(StringComparer.Ordinal);

    public RuleTypes(TagRegistry tags)
    {
        _tags = tags;
        RegisterCondition("hasTag", ReadHasTag);
        RegisterCondition("fact", ReadFactIs);
        RegisterEffect("setFact", ReadSetFact);
        RegisterEffect("addFact", ReadAddFact);
        RegisterEffect("grantTag", ReadGrantTag);
        RegisterEffect("revokeTag", ReadRevokeTag);
    }

    public TagRegistry Tags
    {
        get
        {
            return _tags;
        }
    }

    /// <summary>The library whose kinds a <see cref="DefinitionRef{T}"/> names, set once as the game is made.</summary>
    public DefinitionLibrary? Definitions { get; set; }

    /// <summary>Where effects that apply each other in a ring are told of, set once as the game is made.</summary>
    public LogCategory? Log
    {
        get
        {
            return _depth.Log;
        }

        set
        {
            _depth.Log = value;
        }
    }

    /// <summary>
    /// Options for a kit's generated JSON context (<c>new KitJson(rules.CreateJsonOptions())</c>): names in camel case, fields
    /// included, a null refused where a field takes none, tags read by name, keyed texts as their objects, references to definitions by their ids, and conditions, effects and requirements through the kinds
    /// declared (written back as they were read).
    /// </summary>
    public JsonSerializerOptions CreateJsonOptions()
    {
        JsonSerializerOptions options = new JsonSerializerOptions();
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.IncludeFields = true;
        options.RespectNullableAnnotations = true;
        options.Converters.Add(new TagJsonConverter(_tags));
        options.Converters.Add(new LocalizedTextJsonConverter());
        options.Converters.Add(new RuleJsonConverter<ConditionSet>(this));
        options.Converters.Add(new RuleJsonConverter<EffectList>(this));
        options.Converters.Add(new RuleJsonConverter<Requirement>(this));
        options.Converters.Add(new DefinitionRefConverterFactory(this));
        return options;
    }

    public void RegisterCondition<T>(string name, JsonTypeInfo<T> json) where T : Condition
    {
        RegisterCondition(name, new JsonReader<T>(json).ReadCondition);
    }

    public void RegisterCondition(string name, Func<JsonElement, Condition> read)
    {
        if (!_conditions.TryAdd(name, read))
        {
            throw new InvalidOperationException("The condition '" + name + "' was declared twice.");
        }
    }

    public void RegisterEffect<T>(string name, JsonTypeInfo<T> json) where T : Effect
    {
        RegisterEffect(name, new JsonReader<T>(json).ReadEffect);
    }

    public void RegisterEffect(string name, Func<JsonElement, Effect> read)
    {
        if (!_effects.TryAdd(name, read))
        {
            throw new InvalidOperationException("The effect '" + name + "' was declared twice.");
        }
    }

    /// <summary>Names a text field of a condition or effect of the kind that names an entity by its id; tools pick the entity.</summary>
    public void SetEntity(string type, string key)
    {
        string name = type + "." + key;
        _entities.Add(name);
    }

    /// <summary>Whether the text field with the key of a rule of the kind names an entity, as <see cref="SetEntity"/> named it.</summary>
    public bool NamesEntity(string type, string key)
    {
        string name = type + "." + key;
        return _entities.Contains(name);
    }

    /// <summary>Whether what reading a rule threw is a fault of the data, to tell and leave out, and not of the program.</summary>
    public static bool IsDataFault(Exception exception)
    {
        return exception is JsonException || exception is InvalidOperationException || exception is KeyNotFoundException
            || exception is ArgumentException || exception is FormatException || exception is InvalidDataException;
    }

    /// <summary>A condition as files write it, its kind named by <c>"type"</c>; an unknown kind throws, naming it.</summary>
    public Condition ReadCondition(JsonElement data)
    {
        string type = ReadType(data);
        Func<JsonElement, Condition>? read;
        if (!_conditions.TryGetValue(type, out read))
        {
            throw new JsonException("No condition is named '" + type + "'.");
        }

        return read(data);
    }

    public Effect ReadEffect(JsonElement data)
    {
        string type = ReadType(data);
        Func<JsonElement, Effect>? read;
        if (!_effects.TryGetValue(type, out read))
        {
            throw new JsonException("No effect is named '" + type + "'.");
        }

        return read(data);
    }

    /// <summary>An array of conditions that must all hold, or <c>{ "mode": "any", "conditions": [ ... ] }</c>.</summary>
    public ConditionSet ReadConditions(JsonElement data)
    {
        ConditionSet set = new ConditionSet();
        JsonElement list = data;
        if (data.ValueKind == JsonValueKind.Object)
        {
            JsonElement mode;
            if (data.TryGetProperty("mode", out mode) && string.Equals(mode.GetString(), "any", StringComparison.OrdinalIgnoreCase))
            {
                set.Mode = ConditionModeType.Any;
            }

            if (!data.TryGetProperty("conditions", out list))
            {
                throw new JsonException("A set of conditions has a list of them in \"conditions\".");
            }
        }

        Condition[] conditions = new Condition[list.GetArrayLength()];
        int i = 0;
        foreach (JsonElement condition in list.EnumerateArray())
        {
            conditions[i] = ReadCondition(condition);
            i++;
        }

        set.Conditions = conditions;
        return set;
    }

    /// <summary>An array of effects, applied in order.</summary>
    public EffectList ReadEffects(JsonElement data)
    {
        Effect[] effects = new Effect[data.GetArrayLength()];
        string type = string.Empty;
        if (effects.Length > 0)
        {
            type = ReadType(data[0]);
        }

        EffectList list = new EffectList(_depth, type);
        int i = 0;
        foreach (JsonElement effect in data.EnumerateArray())
        {
            effects[i] = ReadEffect(effect);
            i++;
        }

        list.Effects = effects;
        return list;
    }

    /// <summary><c>{ "conditions": [ ... ], "check": "Check.Lockpick", "needs": { "key": ..., "text": ... } }</c></summary>
    public Requirement ReadRequirement(JsonElement data)
    {
        Requirement requirement = new Requirement();
        FieldReader fields = FieldReader.ForRule(data);
        JsonElement conditions;
        if (fields.TryGet("conditions"u8, out conditions))
        {
            requirement.Conditions = ReadConditions(conditions);
        }

        requirement.Check = fields.KnownTag("check"u8, _tags);
        requirement.Needs = fields.Localized("needs"u8);
        return requirement;
    }

    private static string ReadType(JsonElement data)
    {
        JsonElement type;
        if (data.ValueKind == JsonValueKind.Object && data.TryGetProperty("type", out type))
        {
            string? name = type.GetString();
            if (name != null)
            {
                return name;
            }
        }

        throw new JsonException("A rule names its kind in \"type\".");
    }

    private Condition ReadHasTag(JsonElement data)
    {
        return HasTag.Read(data, _tags);
    }

    private Condition ReadFactIs(JsonElement data)
    {
        return FactIs.Read(data, _tags);
    }

    private Effect ReadSetFact(JsonElement data)
    {
        return SetFact.Read(data, _tags);
    }

    private Effect ReadAddFact(JsonElement data)
    {
        return AddFact.Read(data, _tags);
    }

    private Effect ReadGrantTag(JsonElement data)
    {
        return GrantTag.Read(data, _tags, false);
    }

    private Effect ReadRevokeTag(JsonElement data)
    {
        return GrantTag.Read(data, _tags, true);
    }

    private sealed class JsonReader<T> where T : class
    {
        private readonly JsonTypeInfo<T> _json;

        public JsonReader(JsonTypeInfo<T> json)
        {
            _json = json;
        }

        public Condition ReadCondition(JsonElement data)
        {
            return (Condition)(object)Read(data);
        }

        public Effect ReadEffect(JsonElement data)
        {
            return (Effect)(object)Read(data);
        }

        private T Read(JsonElement data)
        {
            T? value = data.Deserialize(_json);
            if (value == null)
            {
                throw new JsonException("A rule was written as null.");
            }

            return value;
        }
    }
}
