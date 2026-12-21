using System;
using System.IO;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Direction.Sequences;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Presentation.Direction.Effects;

/// <summary>
/// The effect "playSequence": <c>{ "type": "playSequence", "sequence": "Sequences/Gate.slsequence" }</c> plays on the target, or on
/// the instigator with <c>"on": "instigator"</c>. A game without Direction reads it and does nothing.
/// </summary>
public sealed class PlaySequenceEffect : Effect
{
    public const string Name = "playSequence";

    private readonly DirectionManager? _direction;

    public string Sequence = "";

    /// <summary>Who it plays on.</summary>
    public RuleSubjectType On = RuleSubjectType.Target;

    public PlaySequenceEffect(DirectionManager? direction)
    {
        _direction = direction;
    }

    public override void Apply(in RuleContext context)
    {
        if (_direction is null)
        {
            return;
        }

        Sequence? sequence = _direction.Library.FindSequence(Sequence);
        if (sequence is null)
        {
            return;
        }

        Entity on = context.Get(On);
        _direction.Sequences.Play(sequence, on);
    }

    internal static PlaySequenceEffect Read(DirectionManager? direction, JsonElement data)
    {
        PlaySequenceEffect effect = new PlaySequenceEffect(direction);
        FieldReader fields = FieldReader.Silent(data);
        effect.Sequence = fields.Text("sequence"u8, "");
        if (effect.Sequence.Length == 0)
        {
            throw new InvalidDataException("A playSequence effect names its sequence.");
        }

        string on = fields.Text("on"u8, "target");
        if (string.Equals(on, "instigator", StringComparison.OrdinalIgnoreCase))
        {
            effect.On = RuleSubjectType.Instigator;
        }

        return effect;
    }
}
