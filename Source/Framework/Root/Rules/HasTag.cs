using System.Text.Json;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Rules;

/// <summary>The condition "hasTag": the target (or the instigator) carries the tag or one under it. <c>{ "type": "hasTag", "tag": "Status.Drunk", "on": "instigator" }</c></summary>
public sealed class HasTag : Condition
{
    public Tag Tag;
    public RuleSubjectType On;

    public override bool Evaluate(in RuleContext context)
    {
        return context.Tags.Has(context.Get(On), Tag);
    }

    public static HasTag Read(JsonElement data, TagRegistry tags)
    {
        HasTag condition = new HasTag();
        condition.Tag = RuleReading.ReadTag(data, "tag", tags);
        condition.On = RuleReading.ReadSubject(data);
        condition.FailureText = RuleReading.ReadText(data, "failureText");
        return condition;
    }
}
