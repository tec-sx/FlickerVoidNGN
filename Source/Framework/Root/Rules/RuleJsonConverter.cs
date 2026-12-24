using System;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Straylight.Engine.Services.Resources;

namespace Straylight.Framework.Rules;

/// <summary>
/// Reads conditions, effects and requirements inside a kit's generated JSON (a definition's offers) through the rule kinds declared,
/// and writes each back as the text it was read from, so tools that edit the file keep what they do not show.
/// </summary>
internal sealed class RuleJsonConverter<T> : JsonConverter<T> where T : class
{
    private readonly RuleTypes _rules;
    private readonly ConditionalWeakTable<T, string> _texts = new ConditionalWeakTable<T, string>();

    public RuleJsonConverter(RuleTypes rules)
    {
        _rules = rules;
    }

    public RuleTypes Rules
    {
        get
        {
            return _rules;
        }
    }

    public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        JsonElement data = JsonElement.ParseValue(ref reader);
        T value = Make(data);
        string text = JsonFiles.GetText(data);
        _texts.AddOrUpdate(value, text);
        return value;
    }

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
    {
        string? text;
        if (_texts.TryGetValue(value, out text))
        {
            writer.WriteRawValue(text);
            return;
        }

        if (typeof(T) == typeof(Requirement))
        {
            writer.WriteStartObject();
            writer.WriteEndObject();
            return;
        }

        writer.WriteStartArray();
        writer.WriteEndArray();
    }

    private T Make(JsonElement data)
    {
        object made;
        if (typeof(T) == typeof(ConditionSet))
        {
            made = _rules.ReadConditions(data);
        }
        else if (typeof(T) == typeof(EffectList))
        {
            made = _rules.ReadEffects(data);
        }
        else
        {
            made = _rules.ReadRequirement(data);
        }

        return (T)made;
    }
}
