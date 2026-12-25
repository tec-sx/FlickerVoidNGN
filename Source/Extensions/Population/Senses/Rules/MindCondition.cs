using System;
using Straylight.Extensions.Senses.Awareness;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses.Rules;

/// <summary>
/// What the instigator, or the perceiver named, has in mind of the target, or of anybody of a kind: the condition "aware"
/// (<c>{ "type": "aware", "atLeast": "suspicious", "sense": "sight", "known": true }</c>, all but the type left out at will, curious the
/// least) and "witnessed" (<c>{ "type": "witnessed", "mark": "Mark.Stealing" }</c>). A quest with nobody at hand names both:
/// <c>"who": "00000000000000a1", "of": "Perceivable.Player"</c>.
/// </summary>
public sealed class MindCondition : Condition
{
    private readonly AwarenessTable _awareness;
    private readonly EntityNames _names;
    private readonly TagRegistry _tags;

    public EntityId Who;
    public Tag Of;
    public AwarenessType AtLeast;

    /// <summary>The sense that must have told it last; null for any.</summary>
    public SenseType? Sense;
    public bool Known;
    public Tag Mark;

    internal MindCondition(AwarenessTable awareness, EntityNames names, TagRegistry tags)
    {
        _awareness = awareness;
        _names = names;
        _tags = tags;
    }

    public override bool Evaluate(in RuleContext context)
    {
        Entity perceiver = context.Instigator;
        if (!Who.IsNone)
        {
            perceiver = _names.Find(Who);
        }

        ReadOnlySpan<AwarenessRecord> records = _awareness.GetRecords(perceiver);
        for (int i = 0; i < records.Length; i++)
        {
            ref readonly AwarenessRecord record = ref records[i];
            bool isMeant = !record.Subject.IsNone && record.Subject == context.Target;
            if (!Of.IsNone)
            {
                isMeant = _tags.IsA(record.Kind, Of);
            }

            if (isMeant && Holds(in record))
            {
                return true;
            }
        }

        return false;
    }

    private bool Holds(in AwarenessRecord record)
    {
        if (record.Stage < AtLeast || (Known && !record.IsKnown) || (Sense is not null && record.Sense != Sense.Value))
        {
            return false;
        }

        return Mark.IsNone || _awareness.HasWitnessed(record.Perceiver, record.Subject, Mark);
    }
}
