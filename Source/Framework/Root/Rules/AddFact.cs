using System.IO;
using System.Text.Json;

namespace Straylight.Framework.Rules;

/// <summary>The effect "addFact", to a whole-number fact: <c>{ "type": "addFact", "fact": "Experience.Perception", "amount": 10 }</c></summary>
public sealed class AddFact : Effect
{
    public Tag Fact;
    public FactValue Amount;

    public override void Apply(in RuleContext context)
    {
        context.Facts.Add(Fact, Amount);
    }

    public static AddFact Read(JsonElement data, TagRegistry tags)
    {
        AddFact effect = new AddFact();
        effect.Fact = RuleReading.ReadTag(data, "fact", tags);
        effect.Amount = FactValue.From(1);
        if (data.TryGetProperty("amount", out JsonElement amount))
        {
            if (amount.ValueKind != JsonValueKind.Number)
            {
                throw new InvalidDataException("The amount an addFact effect adds is a number.");
            }

            effect.Amount = FactValue.Read(amount, tags);
        }

        return effect;
    }
}
