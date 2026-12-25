using System;
using System.Numerics;
using Straylight.Extensions.Senses.Hearing;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Perception;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses.Awareness;

/// <summary>
/// Smelling, for those with a nose: what carries a tag under <c>Scent</c> is noticed as near as sound would have to go to it, in the
/// dark and behind the back alike, up to being sure who it is.
/// </summary>
internal sealed class SmellSense
{
    private const int MostNear = 64;

    private readonly Game _game;
    private readonly SensesSettings _settings;
    private readonly AwarenessTable _awareness;
    private readonly SoundGraph _sounds;
    private readonly Tag _scent;
    private double _time;

    public SmellSense(Game game, SensesSettings settings, AwarenessTable awareness, SoundGraph sounds)
    {
        _game = game;
        _settings = settings;
        _awareness = awareness;
        _sounds = sounds;
        _scent = game.Tags.Declare("Scent");
    }

    public void Update(float seconds)
    {
        _time += seconds;
        ReadOnlySpan<Entity> perceivers = _awareness.Entities;
        for (int row = 0; row < perceivers.Length; row++)
        {
            ref PerceiverRow nose = ref _awareness.GetRow(row);
            if (nose.Description.SmellRange <= 0 || nose.NextSmell > _time || !_game.Navigation.Perception.IsPerceiver(perceivers[row]))
            {
                continue;
            }

            PerceiverDescription description = _game.Navigation.Perception.GetPerceiver(perceivers[row]);
            nose.NextSmell = _time + description.Interval;
            Smell(row, perceivers[row], in description, nose.Description.SmellRange);
        }
    }

    private void Smell(int row, Entity perceiver, in PerceiverDescription description, float range)
    {
        PerceptionTable perception = _game.Navigation.Perception;
        Vector3 from = _game.Transforms.GetWorldPosition(perceiver);
        from.Y += description.EyeHeight;
        Span<Entity> near = stackalloc Entity[MostNear];
        int found = _game.Navigation.Proximity.FindNear(from, range, description.Notices, near);
        for (int i = 0; i < found; i++)
        {
            Entity subject = near[i];
            if (subject == perceiver || !perception.IsPerceivable(subject) || !_game.EntityTags.Has(subject, _scent))
            {
                continue;
            }

            Vector3 place = _game.Transforms.GetWorldPosition(subject);
            Vector3 middle = place + new Vector3(0, perception.GetHeight(subject), 0);
            float strength = 1 - (_sounds.GetPath(from, middle) / range);
            if (strength > 0)
            {
                float amount = strength / _settings.SmellSeconds * description.Interval;
                _awareness.Sense(row, subject, perception.GetKind(subject), place, strength, amount, 1, SenseType.Smell);
            }
        }
    }
}
