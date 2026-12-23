using System;
using System.Numerics;
using Straylight.Extensions.Senses.Subjects;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Perception;

namespace Straylight.Extensions.Senses.Awareness;

/// <summary>
/// Seeing, by degrees: of those the Framework's look found within the view with a clear line, how strongly each shows to the
/// perceiver (its own visibility, the zone of the view, the distance, what the line crosses), and what that adds to its record.
/// </summary>
internal sealed class SightSense
{
    private readonly Game _game;
    private readonly SensesSettings _settings;
    private readonly AwarenessTable _awareness;
    private readonly SubjectTable _subjects;
    private readonly SightScreens _screens;

    public SightSense(Game game, SensesSettings settings, AwarenessTable awareness, SubjectTable subjects, SightScreens screens)
    {
        _game = game;
        _settings = settings;
        _awareness = awareness;
        _subjects = subjects;
        _screens = screens;
    }

    /// <summary>Who was in sight of whom in the last pass, in pairs.</summary>
    public int Pairs { get; private set; }

    public void Update(float seconds)
    {
        Pairs = 0;
        PerceptionTable perception = _game.Navigation.Perception;
        ReadOnlySpan<Entity> perceivers = _awareness.Entities;
        for (int row = 0; row < perceivers.Length; row++)
        {
            Entity perceiver = perceivers[row];
            if (!perception.IsPerceiver(perceiver) || _awareness.GetRow(row).SightAcuity <= 0)
            {
                continue;
            }

            ReadOnlySpan<Entity> seen = perception.GetSeen(perceiver);
            if (seen.Length > 0)
            {
                PerceiverDescription eyes = perception.GetPerceiver(perceiver);
                Look(row, perceiver, in eyes, seen, seconds);
            }
        }
    }

    private void Look(int row, Entity perceiver, in PerceiverDescription eyes, ReadOnlySpan<Entity> seen, float seconds)
    {
        ref readonly SensesDescription senses = ref _awareness.GetRow(row).Description;
        float acuity = _awareness.GetRow(row).SightAcuity;
        float focusCos = MathF.Cos(senses.FocusAngle / 2);
        Vector3 from = _game.Transforms.GetWorldPosition(perceiver);
        from.Y += eyes.EyeHeight;
        Vector3 forward = Vector3.Transform(Vector3.UnitZ, _game.Transforms.GetWorldRotation(perceiver));
        Vector2 facing = new Vector2(forward.X, forward.Z);
        facing /= MathF.Max(facing.Length(), 1e-5f);
        PerceptionTable perception = _game.Navigation.Perception;
        Pairs += seen.Length;
        for (int i = 0; i < seen.Length; i++)
        {
            Entity subject = seen[i];
            ref readonly SubjectState state = ref _subjects.Look(subject);
            Vector3 place = _game.Transforms.GetWorldPosition(subject);
            Vector3 middle = place + new Vector3(0, perception.GetHeight(subject), 0);
            Vector3 toward = middle - from;
            float distance = toward.Length();
            bool isNear = distance <= eyes.NearRange;
            float strength = state.Visibility * acuity;
            if (!isNear)
            {
                Vector2 across = new Vector2(toward.X, toward.Z);
                if (Vector2.Dot(across, facing) < focusCos * across.Length())
                {
                    strength *= senses.Periphery;
                }

                strength *= 1 - ((distance - eyes.NearRange) / MathF.Max(eyes.SightRange - eyes.NearRange, 1e-3f));
            }

            if (strength > 0)
            {
                strength = Math.Clamp(strength * _screens.GetThrough(from, middle, distance), 0, 1);
            }

            if (isNear)
            {
                strength = MathF.Max(strength, _settings.NearStrength);
            }

            if (strength < _settings.Faint)
            {
                continue;
            }

            float cap = AwarenessTable.MostUnsure;
            if (strength >= _settings.Clear && distance <= state.KnownWithin)
            {
                cap = 1;
            }

            float amount = strength / senses.NoticeSeconds * seconds;
            _awareness.Sense(row, subject, perception.GetKind(subject), place, strength, amount, cap, SenseType.Sight);
        }
    }
}
