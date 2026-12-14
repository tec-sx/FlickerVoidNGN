using System.Text.Json;

namespace Straylight.Framework.Rules;

/// <summary>The effect "addFact", to a whole-number fact: <c>{ "type": "addFact", "fact": "Experience.Perception", "amount": 10 }</c></summary>
public sealed class AddFact : Effect
{
    public Tag Fact;
    public int Amount;

    public override void Apply(in RuleContext context)
    {
        context.Facts.Add(Fact, Amount);
    }

    public static AddFact Read(JsonElement data, TagRegistry tags)
    {
        AddFact effect = new AddFact();
        effect.Fact = RuleReading.ReadTag(data, "fact", tags);
        effect.Amount = 1;
        if (data.TryGetProperty("amount", out JsonElement amount))
        {
            effect.Amount = amount.GetInt32();
        }

        return effect;
    }
}
