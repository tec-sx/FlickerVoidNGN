using System.Numerics;
using Straylight.Engine.Graphics.Rendering.Lights;
using Straylight.Extensions.Senses.Awareness;
using Straylight.Extensions.Senses.Hearing;
using Straylight.Extensions.Senses.Subjects;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Perception;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses.Probing;

/// <summary>
/// Answers what a perceiver would notice of somebody at a place where nobody is, by the very rules the senses go by, whether or not
/// the game's time runs. It changes nothing: for tools, and for whoever plans a way past a guard.
/// </summary>
public sealed class NoticeProbe
{
    private readonly Game _game;
    private readonly SensesSettings _settings;
    private readonly SensesSystem _system;
    private readonly Tag _step;

    internal NoticeProbe(Game game, SensesSettings settings, SensesSystem system)
    {
        _game = game;
        _settings = settings;
        _system = system;
        _step = game.Tags.Declare("Noise.Step");
    }

    /// <summary>Takes the light, the fog and the doors as they are now. Call it before the first question of a frame.</summary>
    public void Begin()
    {
        LightingMood? mood = null;
        if (_game.Direction is not null)
        {
            mood = _game.Direction.Mood.Current;
        }

        _system.LookAround(mood);
    }

    /// <summary>What the perceiver would see of the stand-in with its feet at the place. A perceiver with no senses of its own is asked as one with the usual.</summary>
    public Notice Look(Entity perceiver, Vector3 place, in StandIn standIn)
    {
        PerceptionTable perception = _game.Navigation.Perception;
        PerceiverDescription eyes = perception.GetPerceiver(perceiver);
        SensesDescription senses = GetSenses(perceiver);
        Vector3 middle = place + new Vector3(0, standIn.Height, 0);
        Notice notice = new Notice();
        notice.IsInView = perception.HasInView(perceiver, middle, out notice.IsHidden);
        SubjectState state = _system.Subjects.Imagine(place, standIn.Height, standIn.Speed, standIn.Wears);
        notice.Light = state.Light;
        if (!notice.IsInView || notice.IsHidden)
        {
            return notice;
        }

        float distance;
        Gaze gaze = new Gaze(_game, perceiver, in eyes, in senses, GetAcuity(perceiver));
        float strength = gaze.GetStrength(middle, state.Visibility, _system.Screens, _settings, out distance);
        if (strength < _settings.Faint)
        {
            return notice;
        }

        notice.Seen = strength;
        notice.Seconds = senses.NoticeSeconds / strength;
        notice.Stage = AwarenessType.Suspicious;
        if (Gaze.GetCap(strength, distance, state.KnownWithin, _settings) >= 1)
        {
            notice.Stage = AwarenessType.Sure;
        }

        notice.IsMasked = distance > state.KnownWithin;
        return notice;
    }

    /// <summary>What it would hear of the stand-in's steps there, added to what it sees; one who stands makes none.</summary>
    public void Listen(Entity perceiver, Vector3 place, in StandIn standIn, ref Notice notice)
    {
        PerceiverDescription ears = _game.Navigation.Perception.GetPerceiver(perceiver);
        Vector3 ear = _game.Transforms.GetWorldPosition(perceiver) + new Vector3(0, ears.EyeHeight, 0);
        float loudness = 0;
        if (standIn.Speed > 0)
        {
            StepDescription step = StepDescription.Default();
            Tag ground;
            loudness = _system.Steps.GetPace(in step, standIn.Speed) * _system.Steps.GetGround(place, out ground);
            for (int i = 0; i < _settings.Wear.Count; i++)
            {
                if ((standIn.Wears & (1ul << i)) != 0)
                {
                    loudness *= _settings.Wear[i].Noise;
                }
            }
        }

        float hearing = 1;
        if (_system.Awareness.Has(perceiver))
        {
            hearing = _system.Awareness.GetHearingAcuity(perceiver);
        }

        float reach = ears.HearingRange * hearing * loudness * (1 - _system.Sounds.GetFloor(ear));
        notice.Heard = HearingSense.GetStrength(_system.Sounds, place, ear, reach, out notice.Way);
        notice.StepLevel = notice.Heard * SensesSettings.Find(_settings.Noises, _game.Tags, _step, 0);
    }

    private SensesDescription GetSenses(Entity perceiver)
    {
        if (_system.Awareness.Has(perceiver))
        {
            return _system.Awareness.GetDescription(perceiver);
        }

        return SensesDescription.Default();
    }

    private float GetAcuity(Entity perceiver)
    {
        if (_system.Awareness.Has(perceiver))
        {
            return _system.Awareness.GetSightAcuity(perceiver);
        }

        return 1;
    }
}
