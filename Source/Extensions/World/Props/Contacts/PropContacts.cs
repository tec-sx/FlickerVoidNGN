using System;
using System.Numerics;
using Straylight.Extensions.Props.Files;
using Straylight.Extensions.Props.Matter;
using Straylight.Framework;
using Straylight.Framework.Audio;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Triggers;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Props.Contacts;

/// <summary>
/// What props met since the last frame: knocks are heard by their momentum, so that a light thing is quiet however fast, people notice
/// the loud ones, and what is knocked hard enough comes loose or breaks.
/// </summary>
internal sealed class PropContacts
{
    // In metres a second: a slower touch is no knock.
    private const float LeastSpeed = 0.5f;

    // The momentum, in kilograms times metres a second, that is heard at full volume, and the volume people notice.
    private const float FullMomentum = 20;
    private const float LeastVolume = 0.05f;
    private const float NoticedVolume = 0.3f;

    // One prop is heard no sooner again.
    private const double LeastQuiet = 0.12;
    private const double QuietSpread = 0.06;

    private readonly Game _game;
    private readonly PropTable _props;
    private readonly PropKnock[] _knocks;
    private readonly Tag _impact;
    private readonly Tag _break;
    private readonly Random _random = new Random(1);
    private int _count;

    public PropContacts(Game game, PropTable props)
    {
        _game = game;
        _props = props;
        _knocks = new PropKnock[Math.Max(props.Options.MaxKnocks, 1)];
        _impact = game.Tags.Declare("Noise.Impact");
        _break = game.Tags.Declare("Noise.Break");
    }

    /// <summary>Seconds the game has played.</summary>
    public double Now { get; private set; }

    public void Update(float seconds)
    {
        Now += seconds;
        _count = 0;
        ReadOnlySpan<Entity> woken = _game.Physics.Woken;
        for (int i = 0; i < woken.Length; i++)
        {
            Entity prop = _props.FindProp(woken[i]);
            if (!prop.IsNone)
            {
                _props.Get(prop).IsUsed = true;
                _props.Elements.Follow(woken[i]);
            }
        }

        ReadOnlySpan<ContactEvent> contacts = _game.Physics.Contacts;
        for (int i = 0; i < contacts.Length; i++)
        {
            if (contacts[i].Began)
            {
                Take(in contacts[i]);
            }
        }

        for (int i = 0; i < _count; i++)
        {
            Play(in _knocks[i]);
        }
    }

    /// <summary>A break is heard whatever else is.</summary>
    public void HearBreak(Entity prop, PropMatter matter, Vector3 point, float mass, Entity by)
    {
        float volume = Math.Clamp(MathF.Sqrt(mass / 5), 0.4f, 1);
        PropKnock knock = new PropKnock();
        knock.Prop = prop;
        knock.Sound = matter.Break;
        knock.Point = point;
        knock.Volume = volume;
        knock.Pitch = GetPitch(mass);
        Play(in knock);
        _props.Get(prop).Quiet = Now + 0.3;
        _game.Navigation.Perception.MakeNoise(point, volume * matter.Loudness, by, _break);
    }

    public void Forget(Entity prop)
    {
        for (int i = _count - 1; i >= 0; i--)
        {
            if (_knocks[i].Prop == prop)
            {
                _count--;
                _knocks[i] = _knocks[_count];
            }
        }
    }

    private void Take(in ContactEvent contact)
    {
        Entity first = _props.FindProp(contact.A);
        Entity second = _props.FindProp(contact.B);
        if ((first.IsNone && second.IsNone) || first == second)
        {
            return;
        }

        float massA = GetMass(contact.A);
        float massB = GetMass(contact.B);
        Land(first, in contact);
        Land(second, in contact);
        if (contact.Speed < LeastSpeed)
        {
            return;
        }

        Hear(first, second, massA, massB, in contact);
        Knock(first, contact.A, contact.B, massB, in contact);
        Knock(second, contact.B, contact.A, massA, in contact);
    }

    // What was thrown has arrived.
    private void Land(Entity prop, in ContactEvent contact)
    {
        if (prop.IsNone)
        {
            return;
        }

        ref PropRow row = ref _props.Get(prop);
        if (!row.Has(PropFlags.Thrown) || contact.A == row.Hand || contact.B == row.Hand)
        {
            return;
        }

        row.Set(PropFlags.Thrown, false);
        if (_game.Physics.HasBody(prop))
        {
            _game.Physics.SetCast(prop, false);
        }

        _props.Tell(PropEventType.Landed, prop, row.Hand, -1, contact.Speed);
    }

    // The speed counts by what met it: a wall gives nothing, a feather everything.
    private void Knock(Entity prop, Entity entity, Entity other, float otherMass, in ContactEvent contact)
    {
        if (prop.IsNone || prop != entity)
        {
            return;
        }

        ref PropRow row = ref _props.Get(prop);
        if (row.Has(PropFlags.Broken) || row.Has(PropFlags.Held))
        {
            return;
        }

        PropFile file = row.Model.File;
        float share = 1;
        if (float.IsFinite(otherMass))
        {
            share = otherMass / (otherMass + row.Model.Mass);
        }

        float speed = contact.Speed * share;
        Entity by = GetHand(in row);
        if (by.IsNone)
        {
            by = GetHandOf(other);
        }

        float breaks = _props.Pieces.GetBreakSpeed(prop);
        if (breaks > 0 && speed >= breaks * _props.Options.BreakScale)
        {
            _props.Pieces.Break(prop, contact.Point, speed, by);
        }
        else if (!row.Has(PropFlags.Loose) && file.Loosens > 0 && speed >= file.Loosens)
        {
            _props.SetBody(prop, PropBodyType.Loose);
            Vector3 way = _props.GetVelocity(other);
            _game.Physics.AddImpulse(prop, way * MathF.Min(otherMass, row.Model.Mass) * 0.5f, contact.Point);
            _props.Tell(PropEventType.Loosened, prop, by, -1, speed);
        }
    }

    private void Hear(Entity first, Entity second, float massA, float massB, in ContactEvent contact)
    {
        Entity prop = first;
        float mass = massA;
        if (first.IsNone || (!second.IsNone && _props.GetMatter(second).Density > _props.GetMatter(first).Density))
        {
            prop = second;
            mass = massB;
        }

        ref PropRow row = ref _props.Get(prop);
        if (row.Quiet > Now)
        {
            return;
        }

        float together = MathF.Min(massA, massB);
        if (float.IsFinite(massA) && float.IsFinite(massB))
        {
            together = massA * massB / (massA + massB);
        }

        if (!float.IsFinite(together))
        {
            return;
        }

        float volume = Math.Clamp(MathF.Sqrt(contact.Speed * together / FullMomentum), LeastVolume, 1);
        PropMatter matter = _props.GetMatter(prop);
        PropKnock knock = new PropKnock();
        knock.Prop = prop;
        knock.Sound = matter.Soft;
        if (contact.Speed >= matter.HardSpeed)
        {
            knock.Sound = matter.Hard;
        }

        if (!float.IsFinite(mass))
        {
            mass = row.Model.Mass;
        }

        knock.Point = contact.Point;
        knock.Volume = volume;
        knock.Pitch = GetPitch(mass);
        row.Quiet = Now + LeastQuiet + (QuietSpread * _random.NextDouble());
        Keep(in knock);
        if (volume >= NoticedVolume)
        {
            _game.Navigation.Perception.MakeNoise(contact.Point, volume * matter.Loudness, GetHand(in row), _impact);
        }
    }

    // The loudest of a frame are heard.
    private void Keep(in PropKnock knock)
    {
        if (_count < _knocks.Length)
        {
            _knocks[_count] = knock;
            _count++;
            return;
        }

        int quietest = 0;
        for (int i = 1; i < _count; i++)
        {
            if (_knocks[i].Volume < _knocks[quietest].Volume)
            {
                quietest = i;
            }
        }

        if (_knocks[quietest].Volume < knock.Volume)
        {
            _knocks[quietest] = knock;
        }
    }

    private void Play(in PropKnock knock)
    {
        AudioManager? audio = _game.Audio;
        if (audio is null || knock.Sound.Length == 0)
        {
            return;
        }

        SoundDefinition? sound = audio.Library.FindSound(knock.Sound);
        if (sound is not null)
        {
            audio.Play(sound, knock.Point, knock.Volume, knock.Pitch);
        }
    }

    private Entity GetHand(in PropRow row)
    {
        if (row.HandUntil > Now)
        {
            return row.Hand;
        }

        return Entity.None;
    }

    private Entity GetHandOf(Entity other)
    {
        Entity prop = _props.FindProp(other);
        if (prop.IsNone)
        {
            return other;
        }

        return GetHand(in _props.Get(prop));
    }

    // Heavy things ring lower.
    private static float GetPitch(float mass)
    {
        return Math.Clamp(1 - (0.08f * MathF.Log2(MathF.Max(mass, 0.02f))), 0.7f, 1.4f);
    }

    // What does not give weighs more than anything.
    private float GetMass(Entity entity)
    {
        PhysicsManager physics = _game.Physics;
        if (!physics.HasBody(entity) || physics.GetKind(entity) != BodyKindType.Dynamic)
        {
            return float.PositiveInfinity;
        }

        float mass = physics.GetDescription(entity).Mass;
        if (mass <= 0)
        {
            return float.PositiveInfinity;
        }

        return mass;
    }
}
