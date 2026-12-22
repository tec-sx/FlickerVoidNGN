using System.Text.Json;
using Straylight.Framework.Reading;

namespace Straylight.Framework.Rules;

/// <summary>The effect "setFact": <c>{ "type": "setFact", "fact": "Found.CellarKey", "value": true }</c></summary>
public sealed class SetFact : Effect
{
    public Tag Fact;
    public FactValue Value;

    public override void Apply(in RuleContext context)
    {
        context.Facts.Set(Fact, Value);
    }

    public static SetFact Read(JsonElement data, TagRegistry tags)
    {
        SetFact effect = new SetFact();
        FieldReader fields = FieldReader.ForRule(data);
        effect.Fact = fields.KnownTag("fact"u8, tags);
        if (effect.Fact.IsNone)
        {
            fields.Tell("fact"u8, "is left out.");
        }

        effect.Value = FactValue.Read(fields, "value"u8, tags, FactValue.From(true));
        return effect;
    }
}
