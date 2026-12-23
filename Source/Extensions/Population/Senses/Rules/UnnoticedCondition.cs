using System;
using Straylight.Extensions.Senses.Awareness;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses.Rules;

/// <summary>
/// The condition "unnoticed": nobody senses the instigator (or the target) now and has it in mind at the stage or over, as a theft
/// asks: <c>{ "type": "unnoticed", "below": "suspicious", "by": "Circle.Inn" }</c>, by those of one circle or, left out, by anybody.
/// </summary>
public sealed class UnnoticedCondition : Condition
{
    private readonly AwarenessTable _awareness;

    public RuleSubjectType On;
    public AwarenessType Below;
    public Tag By;

    internal UnnoticedCondition(AwarenessTable awareness)
    {
        _awareness = awareness;
    }

    public override bool Evaluate(in RuleContext context)
    {
        Entity subject = context.Get(On);
        ReadOnlySpan<Entity> perceivers = _awareness.Entities;
        for (int i = 0; i < perceivers.Length; i++)
        {
            AwarenessRecord record;
            if (!_awareness.TryGet(perceivers[i], subject, out record) || record.Stage < Below || !record.IsSensed)
            {
                continue;
            }

            if (By.IsNone || _awareness.GetDescription(perceivers[i]).Circle == By)
            {
                return false;
            }
        }

        return true;
    }
}
