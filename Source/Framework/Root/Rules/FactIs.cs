using System.Text.Json;

namespace Straylight.Framework.Rules;

/// <summary>
/// The condition "fact": a fact about the game compared with a value. Numbers, whole numbers and truths compare as numbers; a tag
/// is only equal or not. <c>{ "type": "fact", "fact": "Found.CellarKey", "compare": "equal", "value": true }</c>
/// </summary>
public sealed class FactIs : Condition
{
    public Tag Fact;
    public CompareType Compare;
    public FactValue Value;

    public override bool Evaluate(in RuleContext context)
    {
        FactValue value = context.Facts.Get(Fact);
        if (value.Kind == FactKindType.Tag || Value.Kind == FactKindType.Tag)
        {
            bool same = value == Value;
            if (Compare == CompareType.NotEqual)
            {
                return !same;
            }

            return same && (Compare == CompareType.Equal || Compare == CompareType.LessOrEqual || Compare == CompareType.GreaterOrEqual);
        }

        float have = value.AsNumber;
        float wanted = Value.AsNumber;
        switch (Compare)
        {
            case CompareType.NotEqual:
                return have != wanted;
            case CompareType.Less:
                return have < wanted;
            case CompareType.LessOrEqual:
                return have <= wanted;
            case CompareType.Greater:
                return have > wanted;
            case CompareType.GreaterOrEqual:
                return have >= wanted;
            default:
                return have == wanted;
        }
    }

    public static FactIs Read(JsonElement data, TagRegistry tags)
    {
        FactIs condition = new FactIs();
        condition.Fact = RuleReading.ReadTag(data, "fact", tags);
        condition.Compare = RuleReading.ReadCompare(data);
        condition.Value = FactValue.From(true);
        if (data.TryGetProperty("value", out JsonElement value))
        {
            condition.Value = FactValue.Read(value, tags);
        }

        condition.FailureText = RuleReading.ReadText(data, "failureText");
        return condition;
    }
}
