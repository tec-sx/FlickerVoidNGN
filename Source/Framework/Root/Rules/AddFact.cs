using System.Text.Json;
using Straylight.Framework.Reading;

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
        FieldReader fields = FieldReader.ForRule(data);
        effect.Fact = fields.KnownTag("fact"u8, tags);
        if (effect.Fact.IsNone)
        {
            fields.Tell("fact"u8, "is left out.");
        }

        effect.Amount = FactValue.Read(fields, "amount"u8, tags, FactValue.From(1));
        if (effect.Amount.Kind != FactKindType.Int && effect.Amount.Kind != FactKindType.Number)
        {
            fields.Tell("amount"u8, "is not a number.");
        }

        return effect;
    }
}
