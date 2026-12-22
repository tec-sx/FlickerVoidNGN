using System.Text.Json;
using Straylight.Framework.Reading;

namespace Straylight.Framework.Rules;

/// <summary>
/// The condition "fact": a fact about the game compared with a value. Numbers, whole numbers and truths compare as numbers; a tag
/// is only equal or not. <c>{ "type": "fact", "fact": "Found.CellarKey", "compare": "equal", "value": true }</c>
/// </summary>
public sealed class FactIs : Condition
{
    private static readonly string[] CompareNames = new string[] { "equal", "notEqual", "less", "lessOrEqual", "greater", "greaterOrEqual" };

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
        return Comparison.Holds(Compare, have, wanted);
    }

    public static FactIs Read(JsonElement data, TagRegistry tags)
    {
        FactIs condition = new FactIs();
        FieldReader fields = FieldReader.ForRule(data);
        condition.Fact = fields.KnownTag("fact"u8, tags);
        condition.Compare = (CompareType)fields.Word("compare"u8, CompareNames, (int)CompareType.Equal);
        condition.Value = FactValue.Read(fields, "value"u8, tags, FactValue.From(true));
        condition.FailureText = fields.Localized("failureText"u8);
        return condition;
    }
}
