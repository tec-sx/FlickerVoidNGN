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
/// The kinds of condition and effect there are, by the name files use in <c>"type"</c>. The root declares its own (hasTag, fact, hour;
/// setFact, addFact, grantTag, revokeTag); kits declare theirs, read through their generated JSON code. Looked up while loading,
/// never in a frame. Pattern: Registry.
/// </summary>
public sealed class RuleTypes
{
    private static readonly string[] ModeNames = new string[] { "all", "any" };

    private readonly TagRegistry _tags;
    private readonly WorldClock _clock;
    private readonly EffectDepth _depth = new EffectDepth();
    private readonly Dictionary<string, Func<FieldReader, Condition>> _conditions = new Dictionary<string, Func<FieldReader, Condition>>(StringComparer.Ordinal);
    private readonly Dictionary<string, Func<FieldReader, Effect>> _effects = new Dictionary<string, Func<FieldReader, Effect>>(StringComparer.Ordinal);
    private readonly HashSet<string> _entities = new HashSet<string>(StringComparer.Ordinal);
    private readonly Dictionary<string, RuleForm> _forms = new Dictionary<string, RuleForm>(StringComparer.Ordinal);

    public RuleTypes(TagRegistry tags)
        : this(tags, new WorldClock())
    {
    }

    public RuleTypes(TagRegistry tags, WorldClock clock)
    {
        _tags = tags;
        _clock = clock;
        RegisterCondition("hasTag", ReadHasTag);
        RegisterCondition("fact", ReadFactIs);
        RegisterCondition("hour", ReadHourIs);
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

    /// <summary>What rolls the checks requirements name, given by the kit that has them; null for none, and a check then passes.</summary>
    public CheckRoller? Checks { get; set; }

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
        RegisterCondition(name, new JsonReader<T>(json).Read);
    }

    public void RegisterCondition(string name, Func<FieldReader, Condition> read)
    {
        if (!_conditions.TryAdd(name, read))
        {
            throw new InvalidOperationException("The condition '" + name + "' was declared twice.");
        }
    }

    public void RegisterEffect<T>(string name, JsonTypeInfo<T> json) where T : Effect
    {
        RegisterEffect(name, new JsonReader<T>(json).Read);
    }

    public void RegisterEffect(string name, Func<FieldReader, Effect> read)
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

    /// <summary>The kinds of condition there are, by name.</summary>
    public IReadOnlyCollection<string> ConditionNames
    {
        get
        {
            return _conditions.Keys;
        }
    }

    /// <summary>The kinds of effect there are, by name.</summary>
    public IReadOnlyCollection<string> EffectNames
    {
        get
        {
            return _effects.Keys;
        }
    }

    /// <summary>
    /// The fields a condition or effect of the kind takes, for tools: found by reading one with none, so a field asked for only after
    /// a needed one was missed may be left out. Null for a kind nobody declared.
    /// </summary>
    public RuleForm? FindForm(string type)
    {
        RuleForm? form;
        if (_forms.TryGetValue(type, out form))
        {
            return form;
        }

        Func<FieldReader, Condition>? condition;
        Func<FieldReader, Effect>? effect;
        _conditions.TryGetValue(type, out condition);
        _effects.TryGetValue(type, out effect);
        if (condition is null && effect is null)
        {
            return null;
        }

        form = new RuleForm(type);
        using JsonDocument empty = JsonDocument.Parse("{}");
        FieldReader fields = FieldReader.ForForm(empty.RootElement, form);
        try
        {
            if (condition is not null)
            {
                condition(fields);
            }
            else
            {
                effect!(fields);
            }
        }
        catch (Exception exception) when (IsDataFault(exception))
        {
        }

        if (condition is not null)
        {
            fields.Localized("failureText"u8);
            fields.Switch("not"u8, false);
        }

        _forms.Add(type, form);
        return form;
    }

    /// <summary>The rules the options of <see cref="CreateJsonOptions"/> read through; null for other options.</summary>
    public static RuleTypes? Find(JsonSerializerOptions options)
    {
        for (int i = 0; i < options.Converters.Count; i++)
        {
            RuleJsonConverter<ConditionSet>? converter = options.Converters[i] as RuleJsonConverter<ConditionSet>;
            if (converter is not null)
            {
                return converter.Rules;
            }
        }

        return null;
    }

    /// <summary>Whether what reading a rule threw is a fault of the data, to tell and leave out, and not of the program.</summary>
    public static bool IsDataFault(Exception exception)
    {
        return exception is JsonException || exception is InvalidOperationException || exception is KeyNotFoundException
            || exception is ArgumentException || exception is FormatException || exception is InvalidDataException;
    }

    /// <summary>
    /// A condition as files write it, its kind named by <c>"type"</c>; an unknown kind throws, naming it. With <c>"not": true</c> it
    /// holds while the one written does not.
    /// </summary>
    public Condition ReadCondition(JsonElement data)
    {
        string type = ReadType(data);
        Func<FieldReader, Condition>? read;
        if (!_conditions.TryGetValue(type, out read))
        {
            throw new JsonException("No condition is named '" + type + "'.");
        }

        FieldReader fields = FieldReader.ForRule(data, type);
        fields.Skip("type"u8);
        Condition condition = read(fields);
        condition.FailureText = fields.Localized("failureText"u8);
        if (fields.Switch("not"u8, false))
        {
            condition = new NotCondition(condition);
        }

        fields.TellUnread();
        return condition;
    }

    public Effect ReadEffect(JsonElement data)
    {
        string type = ReadType(data);
        Func<FieldReader, Effect>? read;
        if (!_effects.TryGetValue(type, out read))
        {
            throw new JsonException("No effect is named '" + type + "'.");
        }

        FieldReader fields = FieldReader.ForRule(data, type);
        fields.Skip("type"u8);
        Effect effect = read(fields);
        fields.TellUnread();
        return effect;
    }

    /// <summary>An array of conditions that must all hold, or <c>{ "mode": "any", "conditions": [ ... ] }</c>.</summary>
    public ConditionSet ReadConditions(JsonElement data)
    {
        ConditionSet set = new ConditionSet();
        JsonElement list = data;
        if (data.ValueKind == JsonValueKind.Object)
        {
            FieldReader fields = FieldReader.ForRule(data, "A set of conditions");
            set.Mode = (ConditionModeType)fields.Word("mode"u8, ModeNames, (int)ConditionModeType.All);
            if (!fields.TryGetList("conditions"u8, out list))
            {
                fields.TellWhole("has a list of them in \"conditions\".");
            }

            fields.TellUnread();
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
        if (data.ValueKind != JsonValueKind.Object)
        {
            throw new JsonException("A requirement is written as an object.");
        }

        Requirement requirement = new Requirement();
        FieldReader fields = FieldReader.ForRule(data, "A requirement");
        JsonElement conditions;
        if (fields.TryGet("conditions"u8, out conditions))
        {
            requirement.Conditions = ReadConditions(conditions);
        }

        requirement.Check = fields.KnownTag("check"u8, _tags);
        requirement.Needs = fields.Localized("needs"u8);
        fields.TellUnread();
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

    private Condition ReadHasTag(FieldReader fields)
    {
        return HasTag.Read(fields, _tags);
    }

    private Condition ReadFactIs(FieldReader fields)
    {
        return FactIs.Read(fields, _tags);
    }

    private Condition ReadHourIs(FieldReader fields)
    {
        return HourIs.Read(fields, _clock);
    }

    private Effect ReadSetFact(FieldReader fields)
    {
        return SetFact.Read(fields, _tags);
    }

    private Effect ReadAddFact(FieldReader fields)
    {
        return AddFact.Read(fields, _tags);
    }

    private Effect ReadGrantTag(FieldReader fields)
    {
        return GrantTag.Read(fields, _tags, false);
    }

    private Effect ReadRevokeTag(FieldReader fields)
    {
        return GrantTag.Read(fields, _tags, true);
    }
}
