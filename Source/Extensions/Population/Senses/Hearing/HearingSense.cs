using System;
using System.Numerics;
using Straylight.Extensions.Senses.Awareness;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Perception;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses.Hearing;

/// <summary>
/// Hearing, by the way a sound has to go: of those the Framework found within straight reach of a noise, how clearly it comes to each
/// through rooms and doors and over what drowns it, and what that adds to its record. A noise tells where, never who.
/// </summary>
internal sealed class HearingSense
{
    private const float FloorSeconds = 0.5f;
    private const float UnlistedWeight = 0.3f;

    private readonly Game _game;
    private readonly SensesSettings _settings;
    private readonly AwarenessTable _awareness;
    private readonly SoundGraph _sounds;
    private double _time;

    public HearingSense(Game game, SensesSettings settings, AwarenessTable awareness, SoundGraph sounds)
    {
        _game = game;
        _settings = settings;
        _awareness = awareness;
        _sounds = sounds;
    }

    /// <summary>The noises that reached an ear in the last pass, once each ear.</summary>
    public int Heard { get; private set; }

    public void Update(float seconds)
    {
        _time += seconds;
        Heard = 0;
        ReadOnlySpan<PerceptionEvent> heard = _game.Navigation.Perception.Heard;
        for (int i = 0; i < heard.Length; i++)
        {
            int row = _awareness.FindRow(heard[i].Perceiver);
            if (row >= 0)
            {
                Hear(row, in heard[i]);
            }
        }
    }

    private void Hear(int row, in PerceptionEvent noise)
    {
        PerceptionTable perception = _game.Navigation.Perception;
        PerceiverDescription description = perception.GetPerceiver(noise.Perceiver);
        Entity subject = Entity.None;
        Tag kind = noise.Kind;
        if (perception.IsPerceivable(noise.Target))
        {
            subject = noise.Target;
            kind = perception.GetKind(subject);
            if (!description.Notices.IsNone && !_game.Tags.IsA(kind, description.Notices))
            {
                return;
            }
        }

        ref PerceiverRow ear = ref _awareness.GetRow(row);
        Vector3 place = _game.Transforms.GetWorldPosition(noise.Perceiver);
        place.Y += description.EyeHeight;
        if (ear.NextFloor <= _time)
        {
            ear.NextFloor = _time + FloorSeconds;
            ear.Floor = _sounds.GetFloor(place);
        }

        float reach = description.HearingRange * noise.Loudness * (1 - ear.Floor) * ear.HearingAcuity;
        if (reach <= 0)
        {
            return;
        }

        float strength = 1 - (_sounds.GetPath(noise.Point, place) / reach);
        if (strength <= 0)
        {
            return;
        }

        Heard++;
        float amount = strength * SensesSettings.Find(_settings.Noises, _game.Tags, noise.Kind, UnlistedWeight);
        _awareness.Sense(row, subject, kind, noise.Point, strength, amount, AwarenessTable.MostUnsure, SenseType.Hearing);
    }
}
