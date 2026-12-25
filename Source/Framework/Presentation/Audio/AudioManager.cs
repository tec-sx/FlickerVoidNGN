using System;
using System.Numerics;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Mathematics;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Sound;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Audio;

/// <summary>
/// Everything that is heard, turned into voices of the Engine's Sound Manager (named apart from it, as it feeds it): sounds played
/// at a point, on an entity they follow or flat, emitters on entities, the ears, and rooms and the mix states they hold. Each frame
/// a placed sound is turned and faded from the ears, only what changed sent; a sound that walls dull casts a ray now and
/// then (four a frame in turn) and is lowered and dulled behind one. Pattern: Facade over the Sound Manager.
/// </summary>
public sealed class AudioManager : IDisposable
{
    /// <summary>The share of its gain a sound keeps behind a wall.</summary>
    public const float OccludedGain = 0.5f;

    /// <summary>The low-pass cutoff in hertz of a sound behind a wall.</summary>
    public const float OccludedCutoff = 1500;

    /// <summary>The seconds a sound takes to be dulled or cleared as a wall comes between or goes.</summary>
    public const float OcclusionSeconds = 0.15f;

    /// <summary>The rays cast a frame at most to find walls.</summary>
    public const int RaysPerFrame = 4;

    /// <summary>
    /// The voices kept for the Interface and Dialogue buses: with no more than these free, another sound starts only in place of a
    /// quieter one.
    /// </summary>
    public const int ReservedVoices = 4;

    /// <summary>How far beyond its range an emitter's loop keeps its voice, so ears at the edge of it do not start it again and again.</summary>
    public const float HearingMargin = 2;

    /// <summary>The seconds a voice that gives way to a louder sound fades out over.</summary>
    private const float GiveWaySeconds = 0.02f;

    /// <summary>How much louder than the quietest a sound must be to take its voice.</summary>
    private const float LouderBy = 1.25f;

    private const float GainEpsilon = 0.001f;
    private const float DirectionEpsilon = 0.00002f;

    /// <summary>A ray to a sound stops this short of it, so the body it stands in or on does not hide it.</summary>
    private const float RayMargin = 0.25f;

    public readonly AudioLibrary Library;
    public readonly EmitterTable Emitters;
    public readonly RoomTable Rooms;
    public readonly MixStates Mix;

    /// <summary>The kind under which physics areas are rooms.</summary>
    public readonly Tag RoomKind;

    private readonly EntityManager _entities;
    private readonly TransformManager _transforms;
    private readonly PhysicsManager _physics;
    private readonly SoundManager _sound;
    private readonly SoundVoices _voices = new SoundVoices();
    private readonly LayerMask _walls = LayerMask.Of(PhysicsLayerType.Static);
    private SeededRandom _random;
    private Vector3 _ears;
    private Quaternion _turn = Quaternion.Identity;
    private Quaternion _inverse = Quaternion.Identity;
    private Entity _listener;
    private float _listenerHeight;
    private bool _ownEars;
    private double _seconds;
    private Entity _room;
    private AudioRoom _heard;
    private bool _roomSent;
    private bool _paused;
    private bool _pauseSent;
    private int _nextRay;
    private int _rays;
    private long _started;
    private long _refused;
    private bool _disposed;

    public AudioManager(
        EntityManager entities,
        TransformManager transforms,
        ComponentKinds kinds,
        TagRegistry tags,
        RuleTypes rules,
        PhysicsManager physics,
        SoundManager sound,
        ResourceManager resources,
        ulong seed,
        LogCategory log)
    {
        _entities = entities;
        _transforms = transforms;
        _physics = physics;
        _sound = sound;
        _random = new SeededRandom(seed ^ 0x9E3779B97F4A7C15UL);
        RoomKind = tags.Declare("Room");
        Library = new AudioLibrary(resources, tags, log);
        Emitters = new EmitterTable(this, entities);
        Rooms = new RoomTable();
        Mix = new MixStates(sound, Library, tags);
        kinds.Register(new SoundEmitterKind(Emitters));
        kinds.Register(new AudioRoomKind(Rooms, physics.Triggers, tags, RoomKind, Mix.Indoors));
        RegisterEffects(this, rules);
    }

    /// <summary>Where the ears are.</summary>
    public Vector3 ListenerPosition
    {
        get
        {
            return _ears;
        }
    }

    public Quaternion ListenerRotation
    {
        get
        {
            return _turn;
        }
    }

    /// <summary>Whose ears they are, which what is heard may be about (the music's layers ask it); none for the picture's.</summary>
    public Entity Listener
    {
        get
        {
            return _listener;
        }
    }

    /// <summary>The room the ears are in, an area under <see cref="RoomKind"/>; none outdoors.</summary>
    public Entity Room
    {
        get
        {
            return _room;
        }
    }

    public bool IsIndoors
    {
        get
        {
            return !_room.IsNone;
        }
    }

    /// <summary>
    /// For a game without sound: its kinds are read and kept by nothing, quietly, and its effects are read and do nothing, so the
    /// same scenes and scripts load with and without it.
    /// </summary>
    public static void LeaveOut(ComponentKinds kinds, RuleTypes rules)
    {
        kinds.LeaveOut(SoundEmitterKind.Key);
        kinds.LeaveOut(AudioRoomKind.Key);
        RegisterEffects(null, rules);
    }

    /// <summary>Plays a sound from a point in the world; a flat sound is heard as it is.</summary>
    public VoiceHandle Play(SoundDefinition sound, Vector3 point)
    {
        return Start(sound, point, Entity.None, true, 0, 1, Entity.None, 1);
    }

    /// <summary>Plays a sound from a point in the world at a share of its own volume, its pitch times the factor: how hard a thing fell and how big it is.</summary>
    public VoiceHandle Play(SoundDefinition sound, Vector3 point, float volume, float pitch)
    {
        return Start(sound, point, Entity.None, true, 0, volume, Entity.None, pitch);
    }

    /// <summary>Plays a sound on an entity it follows; one without a place is heard as it is.</summary>
    public VoiceHandle Play(SoundDefinition sound, Entity source)
    {
        return Play(sound, source, 0);
    }

    /// <summary>Plays a sound on an entity it follows, starting <paramref name="delay"/> seconds from now, as a timeline asks.</summary>
    public VoiceHandle Play(SoundDefinition sound, Entity source, float delay)
    {
        bool placed = !source.IsNone && _transforms.Has(source);
        return Start(sound, Vector3.Zero, source, placed, delay, 1, Entity.None, 1);
    }

    /// <summary>Plays a sound as it is, in both ears, not in the world: the interface's clicks.</summary>
    public VoiceHandle PlayFlat(SoundDefinition sound)
    {
        return Start(sound, Vector3.Zero, Entity.None, false, 0, 1, Entity.None, 1);
    }

    /// <summary>Fades a voice out over the seconds and ends it.</summary>
    public void Stop(VoiceHandle voice, float fade)
    {
        _sound.Stop(voice, MathF.Max(0, fade));
    }

    /// <summary>Whether the voice plays still: true until the frame after it ended.</summary>
    public bool IsPlaying(VoiceHandle voice)
    {
        return _sound.IsPlaying(voice);
    }

    /// <summary>
    /// The ears are the entity's: they stand that high above it and turn with the picture; with no entity, or once it is gone, they
    /// are where the picture is seen from.
    /// </summary>
    public void SetListener(Entity entity, float height)
    {
        if (!Finite.Is(height))
        {
            throw new ArgumentException("The ears' height is not a number.", nameof(height));
        }

        _listener = entity;
        _listenerHeight = height;
        _ownEars = false;
    }

    /// <summary>
    /// The game's own ears, which the picture no longer moves until <see cref="SetListener(Entity, float)"/>: at a place and turned
    /// (x to the right, -z ahead); the entity is whose they are.
    /// </summary>
    public void SetListener(Vector3 position, Quaternion rotation, Entity entity)
    {
        PlaceEars(position, rotation);
        _listener = entity;
        _ownEars = true;
    }

    /// <summary>Where the picture is seen from and how it is turned, given once a frame before <see cref="Update"/>.</summary>
    public void SetPicture(Vector3 position, Quaternion rotation)
    {
        if (_ownEars)
        {
            return;
        }

        if (!_listener.IsNone && _transforms.Has(_listener))
        {
            position = _transforms.GetWorldPosition(_listener);
            position.Y += _listenerHeight;
        }

        PlaceEars(position, rotation);
    }

    /// <summary>
    /// Once a frame with its real seconds: voices that ended are let go, emitters follow the game's play and their entities'
    /// activity, the room and the pause set the mix, and placed sounds are turned and faded from the ears.
    /// </summary>
    public void Update(float seconds, bool simulating, bool paused)
    {
        _seconds += seconds;
        ReleaseFinished();
        Emitters.Update(simulating || paused);
        FindRoom();
        Tag roomMix = Tag.None;
        if (!_room.IsNone)
        {
            roomMix = _heard.Mix;
        }

        Mix.Update(seconds, roomMix, paused);
        if (paused != _paused || !_pauseSent)
        {
            _paused = paused;
            _pauseSent = true;
            _sound.PauseBus(AudioBusType.Ambience, paused);
            _sound.PauseBus(AudioBusType.Effects, paused);
            _sound.PauseBus(AudioBusType.Dialogue, paused);
        }

        CastRays(seconds);
        PlaceAll();
    }

    public void GetStatistics(ref AudioStatistics statistics)
    {
        int sounds = 0;
        int placed = 0;
        int occluded = 0;
        for (int slot = 0; slot < SoundManager.MaxVoices; slot++)
        {
            if (_voices.Owners[slot] == SoundVoices.Sound)
            {
                sounds++;
                if (_voices.Placed[slot])
                {
                    placed++;
                    if (_voices.Sounds[slot]!.IsOccluded)
                    {
                        occluded++;
                    }
                }
            }
        }

        statistics.Sounds = sounds;
        statistics.Placed = placed;
        statistics.Occluded = occluded;
        statistics.Rays = _rays;
        statistics.Started = _started;
        statistics.Emitters = Emitters.Count;
        statistics.Quiet = Emitters.CountQuiet();
        statistics.Refused = _refused;
        statistics.Voices = _sound.VoicesPlaying;
        statistics.LateStarts = _sound.LateStarts;
        statistics.LatestStart = _sound.LatestStart;
        statistics.Ears = _ears;
    }

    /// <summary>Stops every voice it started, at once, and lets go of its files.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        for (int slot = 0; slot < SoundManager.MaxVoices; slot++)
        {
            if (_voices.Owners[slot] != SoundVoices.Free)
            {
                _sound.Stop(_voices.Handles[slot], 0);
            }
        }

        Library.Dispose();
    }

    internal VoiceHandle PlayEmitter(SoundDefinition sound, Entity emitter, float volume)
    {
        bool placed = _transforms.Has(emitter);
        return Start(sound, Vector3.Zero, emitter, placed, 0, volume, emitter, 1);
    }

    /// <summary>An emitter's volume over its play's.</summary>
    internal void SetScale(VoiceHandle voice, float scale)
    {
        int slot = _voices.Find(voice);
        if (slot < 0 || _voices.Owners[slot] != SoundVoices.Sound)
        {
            return;
        }

        _voices.Scales[slot] = scale;
        if (!_voices.Placed[slot])
        {
            float gain = _voices.Gains[slot] * scale;
            _sound.SetVoice(voice, gain, gain);
            _voices.SentGains[slot] = gain;
        }
    }

    private static void RegisterEffects(AudioManager? audio, RuleTypes rules)
    {
        EffectReader reader = new EffectReader(audio);
        rules.RegisterEffect(PlaySoundEffect.Name, reader.ReadPlaySound);
    }

    /// <summary>Within <paramref name="near"/> a sound is whole; beyond it it falls with the square of the way to <paramref name="range"/>, where it is gone.</summary>
    private static float Fall(float distance, float near, float range)
    {
        if (distance <= near)
        {
            return 1;
        }

        if (distance >= range)
        {
            return 0;
        }

        float left = (range - distance) / (range - near);
        return left * left;
    }

    private VoiceHandle Start(SoundDefinition sound, Vector3 point, Entity source, bool placed, float delay, float scale, Entity emitter, float pitchScale)
    {
        if (_disposed || sound.Clips.Length == 0)
        {
            return VoiceHandle.None;
        }

        if (sound.Throttle > 0 && _seconds - sound.LastPlayed < sound.Throttle)
        {
            return VoiceHandle.None;
        }

        bool spatial = sound.Spatial && placed;
        if (spatial && !source.IsNone)
        {
            point = _transforms.GetWorldPosition(source);
        }

        // A sound out of hearing never takes one of the 64 voices: a one-shot is over by then, and an emitter's loop is started once
        // the ears come near. A loop played by hand keeps one, as nothing starts it again.
        float fall = 1;
        if (spatial)
        {
            float distance = Vector3.Distance(point, _ears);
            fall = Fall(distance, sound.Near, sound.Range);
            if (distance >= sound.Range && (!sound.Loops || !emitter.IsNone))
            {
                return VoiceHandle.None;
            }
        }

        if (!HasRoom(sound, fall * sound.Volume * scale))
        {
            if (emitter.IsNone || !sound.Loops)
            {
                _refused++;
            }

            return VoiceHandle.None;
        }

        int clip = PickClip(sound);
        float gain = sound.Volume * (1 - (_random.NextSingle() * sound.VolumeSpread));
        float pitch = sound.Pitch * pitchScale * (1 + (((2 * _random.NextSingle()) - 1) * sound.PitchSpread));
        VoiceDescription description = new VoiceDescription(sound.Bus);
        description.Pitch = pitch;
        description.Loops = sound.Loops;
        description.Spatial = spatial;
        if (!spatial)
        {
            description.Left = gain * scale;
            description.Right = gain * scale;
        }

        if (delay > 0)
        {
            description.StartFrame = _sound.Position + (long)(delay * AudioFormat.SampleRate);
        }

        VoiceHandle voice = _sound.Play(sound.Clips[clip], in description);
        if (voice.IsNone)
        {
            _refused++;
            return voice;
        }

        sound.LastClip = clip;
        sound.LastPlayed = _seconds;
        _started++;
        int slot = Take(voice, SoundVoices.Sound);
        _voices.Sounds[slot] = sound;
        _voices.Sources[slot] = source;
        _voices.Points[slot] = point;
        _voices.Placed[slot] = spatial;
        _voices.Gains[slot] = gain;
        _voices.Scales[slot] = scale;
        _voices.Emitters[slot] = emitter;
        if (!spatial)
        {
            _voices.SentGains[slot] = gain * scale;
            return voice;
        }

        // A sound that starts behind a wall is dulled from its first sample.
        if (sound.IsOccluded)
        {
            bool blocked = IsBlocked(point);
            _voices.Blocked[slot] = blocked;
            if (blocked)
            {
                _voices.Occlusion[slot] = 1;
            }
        }

        Place(slot);
        return voice;
    }

    /// <summary>
    /// Whether a sound this loud may take a voice: while more than the reserved ones are free, or as one of the interface or a
    /// dialogue; when they are short the quietest of this manager's voices gives way to a louder one. Two reserved voices are never
    /// taken so, as a voice that gives way holds its slot until it has faded.
    /// </summary>
    private bool HasRoom(SoundDefinition sound, float gain)
    {
        int free = SoundManager.MaxVoices - _sound.VoicesPlaying;
        if (free > ReservedVoices || IsReserved(sound.Bus))
        {
            return true;
        }

        if (free <= ReservedVoices / 2)
        {
            return false;
        }

        int quietest = -1;
        float least = gain / LouderBy;
        for (int slot = 0; slot < SoundManager.MaxVoices; slot++)
        {
            if (_voices.Owners[slot] != SoundVoices.Sound || IsReserved(_voices.Sounds[slot]!.Bus))
            {
                continue;
            }

            float loud = _voices.SentGains[slot];
            if (loud < least)
            {
                least = loud;
                quietest = slot;
            }
        }

        if (quietest < 0)
        {
            return false;
        }

        GiveUp(quietest, GiveWaySeconds);
        return true;
    }

    private static bool IsReserved(AudioBusType bus)
    {
        return bus == AudioBusType.Interface || bus == AudioBusType.Dialogue;
    }

    /// <summary>Fades a voice out and lets go of its row at once; an emitter that still plays takes another when it may.</summary>
    private void GiveUp(int slot, float fade)
    {
        VoiceHandle voice = _voices.Handles[slot];
        Entity emitter = _voices.Emitters[slot];
        if (!emitter.IsNone)
        {
            Emitters.LoseVoice(emitter, voice, _voices.Sounds[slot]!.Loops);
        }

        _sound.Stop(voice, fade);
        _voices.Release(slot);
    }

    private void PlaceEars(Vector3 position, Quaternion rotation)
    {
        if (!Finite.Is(position) || !Finite.Is(rotation) || rotation.LengthSquared() < 0.5f)
        {
            throw new ArgumentException("The ears' place or turn is not a number, or their turn is none.");
        }

        _ears = position;
        _turn = Quaternion.Normalize(rotation);
        _inverse = Quaternion.Conjugate(_turn);
    }

    private int PickClip(SoundDefinition sound)
    {
        int count = sound.Clips.Length;
        if (count == 1)
        {
            return 0;
        }

        int last = sound.LastClip;
        int choices = count;
        if (last >= 0)
        {
            choices--;
        }

        int pick = _random.Next(0, choices);
        if (last >= 0 && pick >= last)
        {
            pick++;
        }

        return pick;
    }

    /// <summary>The slot's row for a new voice; a row still held there belonged to a voice that ended, and is let go first.</summary>
    private int Take(VoiceHandle voice, byte owner)
    {
        int slot = voice.Slot;
        if (_voices.Owners[slot] != SoundVoices.Free)
        {
            Release(slot);
        }

        _voices.Take(voice, owner);
        return slot;
    }

    private void Release(int slot)
    {
        if (_voices.Owners[slot] == SoundVoices.Sound)
        {
            Entity emitter = _voices.Emitters[slot];
            if (!emitter.IsNone)
            {
                Emitters.Ended(emitter, _voices.Handles[slot]);
            }
        }

        _voices.Release(slot);
    }

    private void ReleaseFinished()
    {
        ReadOnlySpan<VoiceHandle> finished = _sound.Finished;
        for (int i = 0; i < finished.Length; i++)
        {
            int slot = _voices.Find(finished[i]);
            if (slot >= 0)
            {
                Release(slot);
            }
        }
    }

    // The room heard is the area under Room the ears are in; its reverb is sent when it changes, a dry one outdoors.
    private void FindRoom()
    {
        Entity room = _physics.Triggers.FindAt(_ears, RoomKind);
        if (room == _room && _roomSent)
        {
            return;
        }

        _room = room;
        AudioRoom heard = new AudioRoom(0, 0.5f, 0.5f, Mix.Indoors);
        if (!room.IsNone)
        {
            Rooms.TryGet(room, ref heard);
        }

        bool same = _roomSent && heard.Wet == _heard.Wet && heard.Size == _heard.Size && heard.Damping == _heard.Damping;
        _heard = heard;
        if (!same)
        {
            _sound.SetReverb(heard.Wet, heard.Size, heard.Damping);
        }

        _roomSent = true;
    }

    /// <summary>Casts up to <see cref="RaysPerFrame"/> rays in turn from the ears to the sounds walls dull, and eases each one's dulling toward what its last ray found.</summary>
    private void CastRays(float seconds)
    {
        _rays = 0;
        float step = 1;
        if (OcclusionSeconds > 0)
        {
            step = seconds / OcclusionSeconds;
        }

        int start = _nextRay;
        for (int n = 0; n < SoundManager.MaxVoices; n++)
        {
            int slot = (start + n) & (SoundManager.MaxVoices - 1);
            if (_voices.Owners[slot] != SoundVoices.Sound || !_voices.Placed[slot] || !_voices.Sounds[slot]!.IsOccluded)
            {
                continue;
            }

            if (_rays < RaysPerFrame)
            {
                _voices.Blocked[slot] = IsBlocked(PointOf(slot));
                _rays++;
                _nextRay = (slot + 1) & (SoundManager.MaxVoices - 1);
            }

            float target = 0;
            if (_voices.Blocked[slot])
            {
                target = 1;
            }

            float amount = _voices.Occlusion[slot];
            if (amount < target)
            {
                amount = MathF.Min(target, amount + step);
            }
            else if (amount > target)
            {
                amount = MathF.Max(target, amount - step);
            }

            _voices.Occlusion[slot] = amount;
        }
    }

    private bool IsBlocked(Vector3 point)
    {
        Vector3 toSound = point - _ears;
        float distance = toSound.Length();
        if (distance <= RayMargin)
        {
            return false;
        }

        Ray ray = new Ray(_ears, toSound / distance);
        RayHit hit;
        return _physics.Raycast(in ray, distance - RayMargin, _walls, out hit);
    }

    private Vector3 PointOf(int slot)
    {
        Entity source = _voices.Sources[slot];
        if (!source.IsNone && _transforms.Has(source))
        {
            _voices.Points[slot] = _transforms.GetWorldPosition(source);
        }

        return _voices.Points[slot];
    }

    private void PlaceAll()
    {
        if (_voices.Count == 0)
        {
            return;
        }

        for (int slot = 0; slot < SoundManager.MaxVoices; slot++)
        {
            if (_voices.Owners[slot] != SoundVoices.Sound)
            {
                continue;
            }

            SoundDefinition sound = _voices.Sounds[slot]!;
            Entity source = _voices.Sources[slot];
            if (sound.Loops && !source.IsNone && !_entities.IsAlive(source))
            {
                GiveUp(slot, EmitterTable.FadeSeconds);
                continue;
            }

            if (!_voices.Placed[slot])
            {
                continue;
            }

            float hearing = sound.Range + HearingMargin;
            if (sound.Loops && !_voices.Emitters[slot].IsNone && Vector3.DistanceSquared(PointOf(slot), _ears) > hearing * hearing)
            {
                GiveUp(slot, 0);
                continue;
            }

            Place(slot);
        }
    }

    /// <summary>Turns and fades a placed sound from the ears, dulled by what stands between, and sends what changed.</summary>
    private void Place(int slot)
    {
        SoundDefinition sound = _voices.Sounds[slot]!;
        Vector3 toSound = PointOf(slot) - _ears;
        float distance = toSound.Length();
        Vector3 direction = new Vector3(0, 0, -1);
        if (distance > 0.0001f)
        {
            Vector3 local = Vector3.Transform(toSound, _inverse);
            direction = local / distance;
        }

        float occlusion = _voices.Occlusion[slot];
        float fall = Fall(distance, sound.Near, sound.Range);
        float gain = fall * _voices.Gains[slot] * _voices.Scales[slot] * (1 - ((1 - OccludedGain) * occlusion));
        VoiceHandle voice = _voices.Handles[slot];
        bool turned = Vector3.DistanceSquared(direction, _voices.SentDirections[slot]) > DirectionEpsilon;
        if (turned || MathF.Abs(gain - _voices.SentGains[slot]) > GainEpsilon)
        {
            _sound.SetDirection(voice, direction, gain);
            _voices.SentDirections[slot] = direction;
            _voices.SentGains[slot] = gain;
        }

        float cutoff = AudioFormat.NoCutoff + ((OccludedCutoff - AudioFormat.NoCutoff) * occlusion);
        if (MathF.Abs(cutoff - _voices.SentCutoffs[slot]) > 1)
        {
            _sound.SetVoice(voice, 1, 1, cutoff);
            _voices.SentCutoffs[slot] = cutoff;
        }
    }

    /// <summary>Reads Audio's effect for the rules, made with the manager or with none for a game without sound.</summary>
    private sealed class EffectReader
    {
        private readonly AudioManager? _audio;

        public EffectReader(AudioManager? audio)
        {
            _audio = audio;
        }

        public PlaySoundEffect ReadPlaySound(FieldReader fields)
        {
            return PlaySoundEffect.Read(_audio, fields);
        }
    }
}
