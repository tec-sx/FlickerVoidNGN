using System;
using System.Numerics;
using Straylight.Extensions.Senses.Subjects;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Perception;

namespace Straylight.Extensions.Senses.Awareness;

/// <summary>One perceiver's look as it stands: from where, which way and how well, and how strongly a point shows to it.</summary>
internal readonly struct Gaze
{
    public readonly Vector3 From;
    private readonly Vector2 _facing;
    private readonly float _focusCos;
    private readonly float _periphery;
    private readonly float _nearRange;
    private readonly float _sightRange;
    private readonly float _acuity;

    public Gaze(Game game, Entity perceiver, in PerceiverDescription eyes, in SensesDescription senses, float acuity)
    {
        From = game.Transforms.GetWorldPosition(perceiver) + new Vector3(0, eyes.EyeHeight, 0);
        Vector3 forward = Vector3.Transform(Vector3.UnitZ, game.Transforms.GetWorldRotation(perceiver));
        Vector2 facing = new Vector2(forward.X, forward.Z);
        _facing = facing / MathF.Max(facing.Length(), 1e-5f);
        _focusCos = MathF.Cos(senses.FocusAngle / 2);
        _periphery = senses.Periphery;
        _nearRange = eyes.NearRange;
        _sightRange = eyes.SightRange;
        _acuity = acuity;
    }

    /// <summary>The strength with which one of this visibility shows at the point, from 0 to 1: the zone of the view, the distance and what the line crosses.</summary>
    public float GetStrength(Vector3 point, float visibility, SightScreens screens, SensesSettings settings, out float distance)
    {
        Vector3 toward = point - From;
        distance = toward.Length();
        bool isNear = distance <= _nearRange;
        float strength = visibility * _acuity;
        if (!isNear)
        {
            Vector2 across = new Vector2(toward.X, toward.Z);
            if (Vector2.Dot(across, _facing) < _focusCos * across.Length())
            {
                strength *= _periphery;
            }

            strength *= 1 - ((distance - _nearRange) / MathF.Max(_sightRange - _nearRange, 1e-3f));
        }

        if (strength > 0)
        {
            strength = Math.Clamp(strength * screens.GetThrough(From, point, distance), 0, 1);
        }

        if (isNear)
        {
            strength = MathF.Max(strength, settings.NearStrength);
        }

        return strength;
    }

    /// <summary>The highest level a look of this strength can raise: all of it only from <see cref="SensesSettings.Clear"/> and as near as one is known.</summary>
    public static float GetCap(float strength, float distance, float knownWithin, SensesSettings settings)
    {
        if (strength >= settings.Clear && distance <= knownWithin)
        {
            return 1;
        }

        return AwarenessTable.MostUnsure;
    }
}
