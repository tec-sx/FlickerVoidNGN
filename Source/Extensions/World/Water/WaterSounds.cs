using System;
using System.Numerics;
using Straylight.Engine.Sound;
using Straylight.Extensions.Water.Bodies;
using Straylight.Extensions.Water.Looks;
using Straylight.Framework;
using Straylight.Framework.Audio;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Water;

/// <summary>
/// What the water is heard as: each body's loop from its nearest place to the ear, louder where it runs fast or foams, the splashes
/// and steps in it, and the world muffled with the ear under water (the mix <c>Mix.Underwater</c>). Nothing without sound.
/// </summary>
internal sealed class WaterSounds
{
    // Under water the world is half as loud, without its highs, which music is spared.
    private const float UnderGain = 0.5f;
    private const float UnderCutoff = 700;
    private const float UnderFade = 0.25f;

    private const float LeastRiver = 0.25f;
    private const float RiverOfSpeed = 0.375f;
    private const float RiverOfFoam = 0.5f;
    private const float LeastStill = 0.4f;

    private readonly Game _game;
    private readonly WaterTable _waters;
    private readonly AudioManager? _audio;
    private readonly Tag _under;
    private bool _isUnder;

    public WaterSounds(Game game, WaterTable waters)
    {
        _game = game;
        _waters = waters;
        _audio = game.Audio;
        _under = game.Tags.Declare("Mix.Underwater");
        if (_audio is not null)
        {
            MixDuck[] ducks = new MixDuck[]
            {
                new MixDuck(AudioBusType.Ambience, UnderGain, UnderCutoff),
                new MixDuck(AudioBusType.Effects, UnderGain, UnderCutoff),
                new MixDuck(AudioBusType.Dialogue, UnderGain, UnderCutoff),
            };
            _audio.Mix.Add(new MixState(_under, ducks, UnderFade));
        }
    }

    public void Splash(Entity body, Vector3 point)
    {
        int row;
        if (_waters.TryGetRow(body, out row))
        {
            WaterLook look = _waters.GetLook(row);
            Play(look.SplashSound, point);
        }
    }

    public void Wade(Entity body, Vector3 point)
    {
        int row;
        if (_waters.TryGetRow(body, out row))
        {
            WaterLook look = _waters.GetLook(row);
            Play(look.WadeSound, point);
        }
    }

    /// <summary>Puts each body's voice at its nearest place to the ear and hears whether the ear is under.</summary>
    public void Update()
    {
        if (_audio is null)
        {
            return;
        }

        Vector3 ear = _audio.ListenerPosition;
        WaterSample sample;
        Entity over = Entity.None;
        if (_waters.TrySample(ear, out sample) && sample.Height > ear.Y && sample.Height - sample.Depth < ear.Y)
        {
            over = sample.Body;
        }

        if (_isUnder != !over.IsNone)
        {
            _isUnder = !over.IsNone;
            _audio.Mix.Set(_under, _isUnder);
        }

        ReadOnlySpan<WaterBody> bodies = _waters.Bodies;
        for (int i = 0; i < bodies.Length; i++)
        {
            Voice(_audio, bodies[i], ear, bodies[i].Entity == over);
        }
    }

    public void Hush(WaterBody body)
    {
        if (!body.Voice.IsNone)
        {
            _game.Entities.Destroy(body.Voice);
            body.Voice = Entity.None;
        }
    }

    private void Voice(AudioManager audio, WaterBody body, Vector3 ear, bool isOver)
    {
        WaterLook look = body.Look;
        string sound = isOver && look.UnderSound.Length > 0 ? look.UnderSound : look.LoopSound;
        if (body.Bed is null || !body.Shape.Sounds || sound.Length == 0)
        {
            Hush(body);
            return;
        }

        float volume;
        Vector3 place = body.Course is null ? FindStill(body, ear, out volume) : FindRiver(body, body.Course, ear, out volume);
        if (body.Voice.IsNone)
        {
            body.Voice = MakeVoice(place);
        }

        if (!audio.Emitters.Has(body.Voice) || audio.Emitters.GetSound(body.Voice) != sound)
        {
            audio.Emitters.Add(body.Voice, sound, true);
        }

        _game.Transforms.SetWorld(body.Voice, place, Quaternion.Identity);
        audio.Emitters.SetVolume(body.Voice, volume);
    }

    private Entity MakeVoice(Vector3 place)
    {
        Entity voice = _game.Entities.Create();
        Transform transform = Transform.Identity;
        transform.Position = place;
        _game.Transforms.Add(voice, in transform, Entity.None);
        return voice;
    }

    private static Vector3 FindStill(WaterBody body, Vector3 ear, out float volume)
    {
        volume = LeastStill + ((1 - LeastStill) * body.Share);
        float x = Math.Clamp(ear.X, body.Box.Min.X, body.Box.Max.X);
        float z = Math.Clamp(ear.Z, body.Box.Min.Z, body.Box.Max.Z);
        return new Vector3(x, body.Level, z);
    }

    private static Vector3 FindRiver(WaterBody body, RiverCourse course, Vector3 ear, out float volume)
    {
        int nearest = 0;
        float least = float.MaxValue;
        for (int i = 0; i < course.Count; i++)
        {
            float away = Vector3.DistanceSquared(course.Middles[i], ear);
            if (away < least)
            {
                least = away;
                nearest = i;
            }
        }

        float foam = body.Bed!.Foams[(WaterBed.RiverRows / 2 * body.Bed.Columns) + nearest];
        volume = Math.Clamp(LeastRiver + (RiverOfSpeed * course.Speeds[nearest]) + (RiverOfFoam * foam), 0, 1);
        return course.Middles[nearest];
    }

    private void Play(string path, Vector3 point)
    {
        if (_audio is null || path.Length == 0)
        {
            return;
        }

        SoundDefinition? sound = _audio.Library.FindSound(path);
        if (sound is not null)
        {
            _audio.Play(sound, point);
        }
    }
}
