using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Sound;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Extensions.Vehicles.Making;
using Straylight.Framework;
using Straylight.Framework.Audio;
using Straylight.Framework.Entities;
using Straylight.Framework.Events;

namespace Straylight.Extensions.Vehicles.Sounds;

/// <summary>
/// What the vehicles are heard as: the loops of those whose engine runs, on entities of their own on the vehicle, and the single
/// sounds of what befalls any of them. A loop too quiet to hear is stopped, so it takes no voice. Nothing without sound.
/// </summary>
internal sealed class VehicleVoices
{
    // How loud: the engine with nothing pressed, and the tyres and the wind at these metres a second.
    private const float Coasting = 0.45f;
    private const float RollsWhole = 18;
    private const float WindWhole = 26;

    // In metres a second: a wheel that slides this fast is heard skidding, and at the second as loud as it gets.
    private const float SkidsFrom = 1.5f;
    private const float SkidsWhole = 5;

    private const float LeastVolume = 0.02f;
    private const float FadeSeconds = 0.12f;
    private const float LeastPitch = 0.4f;
    private const float MostPitch = 2.5f;

    // A change of pitch smaller than this is not worth telling.
    private const float PitchStep = 0.004f;

    private const string EngineHelper = "Engine";

    private readonly Game _game;
    private readonly AudioManager? _audio;
    private readonly SoundManager? _sound;
    private readonly EventList<VehicleEvent> _events;
    private readonly List<Vehicle> _running = new List<Vehicle>();
    private readonly VehicleTable _vehicles;

    public VehicleVoices(Game game, VehicleTable vehicles, EventList<VehicleEvent> events)
    {
        _game = game;
        _vehicles = vehicles;
        _events = events;
        _audio = game.Audio;
        _sound = game.Engine.Sound;
    }

    /// <summary>The engine runs from now, or stops.</summary>
    public void SetRunning(Vehicle vehicle, bool running)
    {
        if (_audio is null || running == _running.Contains(vehicle))
        {
            return;
        }

        VehicleSounds sounds = vehicle.File.Sounds;
        if (running)
        {
            _running.Add(vehicle);
            vehicle.Rpm = vehicle.File.Drive.Idle;
            Play(vehicle, sounds.Start);
            return;
        }

        Forget(vehicle);
        Play(vehicle, sounds.Stop);
    }

    public void Forget(Vehicle vehicle)
    {
        _running.Remove(vehicle);
        for (int i = 0; i < vehicle.Voices.Length; i++)
        {
            Entity voice = vehicle.Voices[i].Entity;
            vehicle.Voices[i] = new VehicleVoice();
            if (!voice.IsNone && _game.Entities.IsAlive(voice))
            {
                _game.Entities.Destroy(voice);
            }
        }
    }

    public void Play(Vehicle vehicle, string path)
    {
        SoundDefinition? sound = Find(path);
        if (sound is not null)
        {
            _audio!.Play(sound, vehicle.Entity);
        }
    }

    /// <summary>Sounds what befell the vehicles in this frame, and has the loops follow how they drive.</summary>
    public void Update(float seconds)
    {
        if (_audio is null)
        {
            return;
        }

        ReadOnlySpan<VehicleEvent> events = _events.AsSpan();
        for (int i = 0; i < events.Length; i++)
        {
            ref readonly VehicleEvent told = ref events[i];
            Vehicle? vehicle = _vehicles.Find(told.Vehicle);
            if (vehicle is null || told.Type != VehicleEventType.Crashed)
            {
                continue;
            }

            string path = vehicle.File.Sounds.Knock;
            float middle = (vehicle.File.Damage.DentSpeed + vehicle.File.Damage.WreckSpeed) / 2;
            if (told.Speed > middle)
            {
                path = vehicle.File.Sounds.Crash;
            }

            Play(vehicle, path);
        }

        for (int i = 0; i < _running.Count; i++)
        {
            Follow(_running[i], seconds);
        }
    }

    private void Follow(Vehicle vehicle, float seconds)
    {
        VehicleSounds sounds = vehicle.File.Sounds;
        float speed = _vehicles.GetSpeed(vehicle.Entity);
        float throttle = MathF.Abs(vehicle.Pull);
        float wanted = EngineNote.Find(speed, throttle, vehicle.File.Drive, sounds.Gears);
        vehicle.Rpm = EngineNote.Follow(vehicle.Rpm, wanted, seconds);
        float blend = EngineNote.Blend(vehicle.Rpm, sounds);
        float loud = Coasting + ((1 - Coasting) * throttle);
        float quarter = blend * MathF.PI / 2;
        Sound(vehicle, 0, sounds.Idle, loud * MathF.Cos(quarter), vehicle.Rpm / sounds.IdleRpm);
        Sound(vehicle, 1, sounds.Running, loud * MathF.Sin(quarter), vehicle.Rpm / sounds.RunningRpm);

        float fast = MathF.Abs(speed);
        float skid = Math.Clamp((vehicle.Slip - SkidsFrom) / (SkidsWhole - SkidsFrom), 0, 1);
        float roll = MathF.Min(fast / RollsWhole, 1);
        float wind = MathF.Min(fast / WindWhole, 1);
        Sound(vehicle, 2, sounds.Tyres, roll * (1 - skid), 0.8f + (0.4f * roll));
        Sound(vehicle, 3, sounds.Skid, skid, 0.9f + (0.2f * skid));
        Sound(vehicle, 4, sounds.Wind, wind * wind, 0.8f + (0.4f * wind));
    }

    private void Sound(Vehicle vehicle, int number, string path, float volume, float pitch)
    {
        if (path.Length == 0)
        {
            return;
        }

        ref VehicleVoice voice = ref vehicle.Voices[number];
        EmitterTable emitters = _audio!.Emitters;
        bool heard = volume >= LeastVolume;
        if (voice.Entity.IsNone)
        {
            if (!heard)
            {
                return;
            }

            voice.Entity = MakeVoice(vehicle);
            emitters.Add(voice.Entity, path, true);
        }
        else if (heard != emitters.IsPlaying(voice.Entity))
        {
            if (!heard)
            {
                emitters.Stop(voice.Entity, FadeSeconds);
                return;
            }

            emitters.Start(voice.Entity);
        }

        if (!heard)
        {
            return;
        }

        emitters.SetVolume(voice.Entity, volume);
        VoiceHandle handle = emitters.GetVoice(voice.Entity);
        pitch = Math.Clamp(pitch, LeastPitch, MostPitch);
        bool isNew = handle != voice.Handle;
        if (!handle.IsNone && (isNew || MathF.Abs(pitch - voice.Pitch) > PitchStep))
        {
            voice.Handle = handle;
            voice.Pitch = pitch;
            _sound!.SetPitch(handle, pitch);
        }
    }

    private Entity MakeVoice(Vehicle vehicle)
    {
        Entity entity = _game.Entities.Create();
        Transform place = Transform.Identity;
        place.Position = vehicle.Model.Hull.Center;
        VehicleHelper[] helpers = vehicle.File.Helpers;
        for (int i = 0; i < helpers.Length; i++)
        {
            if (string.Equals(helpers[i].Name, EngineHelper, StringComparison.Ordinal))
            {
                place.Position = helpers[i].Position;
            }
        }

        _game.Transforms.Add(entity, in place, vehicle.Entity);
        return entity;
    }

    private SoundDefinition? Find(string path)
    {
        if (_audio is null || path.Length == 0)
        {
            return null;
        }

        return _audio.Library.FindSound(path);
    }
}
