using System.Text.Json;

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
        effect.Fact = RuleReading.ReadTag(data, "fact", tags);
        effect.Value = FactValue.From(true);
        if (data.TryGetProperty("value", out JsonElement value))
        {
            effect.Value = FactValue.Read(value, tags);
        }

        return effect;
    }
}
