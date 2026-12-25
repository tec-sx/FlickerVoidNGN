using System;
using System.Numerics;
using Straylight.Extensions.Senses.Hearing;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Perception;

namespace Straylight.Extensions.Senses.Awareness;

/// <summary>
/// Those of one circle tell each other what they noticed, one listener at a time, within reach of a voice: it takes a moment, both must
/// stay in reach, and news goes no further than the settings' hops, so a town never knows at once.
/// </summary>
internal sealed class Telling
{
    // How long after it was last sensed a subject somebody was sure of is still news.
    private const float FreshSeconds = 60;

    // In seconds, between two looks for somebody to tell.
    private const float Interval = 0.5f;

    private readonly Game _game;
    private readonly SensesSettings _settings;
    private readonly AwarenessTable _awareness;
    private readonly SoundGraph _sounds;
    private double _time;

    public Telling(Game game, SensesSettings settings, AwarenessTable awareness, SoundGraph sounds)
    {
        _game = game;
        _settings = settings;
        _awareness = awareness;
        _sounds = sounds;
    }

    public void Update(float seconds)
    {
        _time += seconds;
        ReadOnlySpan<Entity> perceivers = _awareness.Entities;
        for (int row = 0; row < perceivers.Length; row++)
        {
            ref PerceiverRow teller = ref _awareness.GetRow(row);
            if (teller.Description.Circle.IsNone || teller.Records == 0)
            {
                continue;
            }

            if (!teller.TellTo.IsNone)
            {
                GoOn(perceivers[row], ref teller, seconds);
            }
            else if (teller.NextTell <= _time)
            {
                teller.NextTell = _time + Interval;
                Start(row, perceivers[row], ref teller);
            }
        }
    }

    private void GoOn(Entity teller, ref PerceiverRow row, float seconds)
    {
        Entity listener = row.TellTo;
        if (!_awareness.Has(listener) || !IsInReach(teller, listener, row.Description.TellRange))
        {
            row.TellTo = Entity.None;
            return;
        }

        row.TellLeft -= seconds;
        if (row.TellLeft <= 0)
        {
            row.TellTo = Entity.None;
            _awareness.Tell(teller, listener, row.TellSubject);
        }
    }

    private void Start(int row, Entity teller, ref PerceiverRow telling)
    {
        Span<AwarenessRecord> records = _awareness.RecordsOf(row);
        for (int i = 0; i < records.Length; i++)
        {
            ref readonly AwarenessRecord record = ref records[i];
            bool isNews = record.Stage >= AwarenessType.Suspicious || (record.IsKnown && record.Unsensed < FreshSeconds);
            if (record.Subject.IsNone || !isNews || record.Hops >= _settings.MostHops)
            {
                continue;
            }

            Entity listener = FindListener(row, teller, in telling.Description, record.Subject);
            if (!listener.IsNone)
            {
                telling.TellTo = listener;
                telling.TellSubject = record.Subject;
                telling.TellLeft = _settings.TellSeconds;
                return;
            }
        }
    }

    // One of the circle in reach who has nothing in mind of the subject; never the subject itself.
    private Entity FindListener(int row, Entity teller, in SensesDescription senses, Entity subject)
    {
        ReadOnlySpan<Entity> perceivers = _awareness.Entities;
        for (int other = 0; other < perceivers.Length; other++)
        {
            Entity listener = perceivers[other];
            if (other == row || _awareness.GetRow(other).Description.Circle != senses.Circle || listener == subject)
            {
                continue;
            }

            if (_awareness.GetStage(listener, subject) == AwarenessType.None && IsInReach(teller, listener, senses.TellRange))
            {
                return listener;
            }
        }

        return Entity.None;
    }

    private bool IsInReach(Entity teller, Entity listener, float range)
    {
        Vector3 from = GetEar(teller);
        Vector3 to = GetEar(listener);
        return Vector3.DistanceSquared(from, to) <= range * range && _sounds.GetPath(from, to) <= range;
    }

    private Vector3 GetEar(Entity entity)
    {
        Vector3 ear = _game.Transforms.GetWorldPosition(entity);
        PerceptionTable perception = _game.Navigation.Perception;
        if (perception.IsPerceiver(entity))
        {
            ear.Y += perception.GetPerceiver(entity).EyeHeight;
        }

        return ear;
    }
}
