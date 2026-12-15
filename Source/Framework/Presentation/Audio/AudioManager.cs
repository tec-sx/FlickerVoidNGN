using System;
using System.Numerics;
using System.Text.Json;
using Straylight.Engine.Managers.Sound;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Services.SLMath;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Physics;
using Straylight.Framework.Presentation.Audio.Music;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Presentation.Audio;

/// <summary>
/// Everything that is heard, turned into voices of the Engine's Sound Manager (named apart from it, as it feeds it): sounds played
/// at a point, on an entity they follow or flat, emitters on entities, the ears, rooms and the mix states they hold, and the music.
/// Each frame a placed sound is turned and faded from the ears, only what changed sent; a sound that walls dull casts a ray now and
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

    private const float GainEpsilon = 0.001f;
    private const float DirectionEpsilon = 0.00002f;

    /// <summary>A ray to a sound stops this short of it, so the body it stands in or on does not hide it.</summary>
    private const float RayMargin = 0.25f;

    public readonly AudioLibrary Library;
    public readonly EmitterTable Emitters;
    public readonly RoomTable Rooms;
    public readonly MixStates Mix;
    public readonly MusicPlayer Music;

    /// <summary>The kind under which physics areas are rooms.</summary>
    public readonly Tag RoomKind;

    /// <summary>The kind under which physics areas are music areas: while someone is in one, its kind is asked of the music.</summary>
    public readonly Tag MusicKind;

    private readonly EntityManager _entities;
    private readonly TransformManager _transforms;
    private readonly TagRegistry _tags;
    private readonly PhysicsManager _physics;
    private readonly SoundManager _sound;
    private readonly SoundVoices _voices = new SoundVoices();
    private readonly LayerMask _walls = LayerMask.Of(PhysicsLayerType.Static);
    private SeededRandom _random;
    private Vector3 _ears;
    private Quaternion _turn = Quaternion.Identity;
    private Quaternion _inverse = Quaternion.Identity;
    private Entity _listener;
    private double _seconds;
    private Entity _room;
    private AudioRoom _heard;
    private bool _roomSent;
    private bool _paused;
    private bool _pauseSent;
    private int _nextRay;
    private int _rays;
    private long _started;
    private bool _disposed;

    public AudioManager(
        EntityManager entities,
        TransformManager transforms,
        ComponentKinds kinds,
        TagRegistry tags,
        TagTable entityTags,
        FactDatabase facts,
        RuleTypes rules,
        WorldClock clock,
        PhysicsManager physics,
        SoundManager sound,
        ResourceManager resources,
        ulong seed,
        LogCategory log)
    {
        _entities = entities;
        _transforms = transforms;
        _tags = tags;
        _physics = physics;
        _sound = sound;
        _random = new SeededRandom(seed ^ 0x9E3779B97F4A7C15UL);
        RoomKind = tags.Declare("Room");
        MusicKind = tags.Declare("Music");
        Library = new AudioLibrary(resources, tags, rules, log);
        Emitters = new EmitterTable(this, entities);
        Rooms = new RoomTable();
        Mix = new MixStates(sound, Library, tags);
        Music = new MusicPlayer(this, sound, Library, tags, facts, entityTags, entities, clock, _random.NextUInt64());
        kinds.Register(new SoundEmitterKind(Emitters));
        kinds.Register(new AudioRoomKind(Rooms, tags, Mix.Indoors));
        kinds.Register(new SceneMusicKind(Music, Library));
        RegisterEffects(this, rules, tags);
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

    /// <summary>Whose ears they are: who the music's layer conditions are about; none for a camera's.</summary>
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
    public static void LeaveOut(ComponentKinds kinds, RuleTypes rules, TagRegistry tags)
    {
        kinds.LeaveOut(SoundEmitterKind.Key);
        kinds.LeaveOut(AudioRoomKind.Key);
        kinds.LeaveOut(SceneMusicKind.Key);
        RegisterEffects(null, rules, tags);
    }

    /// <summary>Plays a sound from a point in the world; a flat sound is heard as it is.</summary>
    public VoiceHandle Play(SoundDefinition sound, Vector3 point)
    {
        return Start(sound, point, Entity.None, true, 0, 1, Entity.None);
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
        if (!placed)
        {
            source = Entity.None;
        }

        return Start(sound, Vector3.Zero, source, placed, delay, 1, Entity.None);
    }

    /// <summary>Plays a sound as it is, in both ears, not in the world: the interface's clicks.</summary>
    public VoiceHandle PlayFlat(SoundDefinition sound)
    {
        return Start(sound, Vector3.Zero, Entity.None, false, 0, 1, Entity.None);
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

    /// <summary>Puts the ears at a place and turns them (x to the right, -z ahead); the entity is whose ears they are, none for a camera's.</summary>
    public void SetListener(Vector3 position, Quaternion rotation, Entity entity)
    {
        _ears = position;
        _turn = Quaternion.Normalize(rotation);
        _inverse = Quaternion.Conjugate(_turn);
        _listener = entity;
    }

    /// <summary>
    /// Once a frame with its real seconds: voices that ended are let go, emitters follow the game's play and their entities' activity, music areas entered and left are asked and released (only
    /// while simulating, as physics tells them only then), the room and the pause set the mix, placed sounds are turned and faded
    /// from the ears, and the music decides its next bars.
    /// </summary>
    public void Update(float seconds, bool simulating, bool paused)
    {
        _seconds += seconds;
        ReleaseFinished();
        Emitters.Update(simulating || paused);
        if (simulating)
        {
            HearAreas();
        }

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
        Music.Update(seconds, simulating);
    }

    public void GetStatistics(ref AudioStatistics statistics)
    {
        int sounds = 0;
        int placed = 0;
        int occluded = 0;
        int music = 0;
        for (int slot = 0; slot < SoundManager.MaxVoices; slot++)
        {
            byte owner = _voices.Owners[slot];
            if (owner == SoundVoices.Music)
            {
                music++;
            }
            else if (owner == SoundVoices.Sound)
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
        statistics.MusicVoices = music;
        statistics.Emitters = Emitters.Count;
        statistics.Arrangements = Music.CountArrangements();
        statistics.StretchedClips = Music.StretchedClips;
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
        Entity source = Entity.None;
        if (placed)
        {
            source = emitter;
        }

        return Start(sound, Vector3.Zero, source, placed, 0, volume, emitter);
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

    /// <summary>A voice the music started, kept in its slot's row so its end goes back to the music.</summary>
    internal void TakeMusicVoice(VoiceHandle voice)
    {
        Take(voice, SoundVoices.Music);
    }

    private static void RegisterEffects(AudioManager? audio, RuleTypes rules, TagRegistry tags)
    {
        EffectReader reader = new EffectReader(audio, tags);
        rules.RegisterEffect(PlaySoundEffect.Name, reader.ReadPlaySound);
        rules.RegisterEffect(AskMusicEffect.AskName, reader.ReadAsk);
        rules.RegisterEffect(AskMusicEffect.ReleaseName, reader.ReadRelease);
        rules.RegisterEffect(PlayMusicEffect.Name, reader.ReadPlayMusic);
        rules.RegisterEffect(PlayMusicShotEffect.Name, reader.ReadPlayShot);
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

    private VoiceHandle Start(SoundDefinition sound, Vector3 point, Entity source, bool placed, float delay, float scale, Entity emitter)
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

        // A one-shot out of hearing never takes one of the 64 voices; a loop may come within it.
        if (spatial && !sound.Loops && Vector3.DistanceSquared(point, _ears) >= sound.Range * sound.Range)
        {
            return VoiceHandle.None;
        }

        int clip = PickClip(sound);
        float gain = sound.Volume * (1 - (_random.NextSingle() * sound.VolumeSpread));
        float pitch = sound.Pitch * (1 + (((2 * _random.NextSingle()) - 1) * sound.PitchSpread));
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
        byte owner = _voices.Owners[slot];
        if (owner == SoundVoices.Music)
        {
            Music.Ended(slot);
        }
        else if (owner == SoundVoices.Sound)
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

    private void HearAreas()
    {
        TriggerTable triggers = _physics.Triggers;
        ReadOnlySpan<TriggerEvent> entered = triggers.Entered;
        for (int i = 0; i < entered.Length; i++)
        {
            Tag kind = entered[i].Kind;
            if (kind != MusicKind && _tags.IsA(kind, MusicKind))
            {
                Music.AskArea(kind);
            }
        }

        ReadOnlySpan<TriggerEvent> left = triggers.Left;
        for (int i = 0; i < left.Length; i++)
        {
            Tag kind = left[i].Kind;
            if (kind != MusicKind && _tags.IsA(kind, MusicKind))
            {
                Music.ReleaseArea(kind);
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
            if (_voices.Owners[slot] == SoundVoices.Sound && _voices.Placed[slot])
            {
                Place(slot);
            }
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

    /// <summary>Reads Audio's effects for the rules, made with the manager or with none for a game without sound.</summary>
    private sealed class EffectReader
    {
        private readonly AudioManager? _audio;
        private readonly TagRegistry _tags;

        public EffectReader(AudioManager? audio, TagRegistry tags)
        {
            _audio = audio;
            _tags = tags;
        }

        public PlaySoundEffect ReadPlaySound(JsonElement data)
        {
            return PlaySoundEffect.Read(_audio, data);
        }

        public AskMusicEffect ReadAsk(JsonElement data)
        {
            return AskMusicEffect.Read(_audio, _tags, data, false);
        }

        public AskMusicEffect ReadRelease(JsonElement data)
        {
            return AskMusicEffect.Read(_audio, _tags, data, true);
        }

        public PlayMusicEffect ReadPlayMusic(JsonElement data)
        {
            return PlayMusicEffect.Read(_audio, data);
        }

        public PlayMusicShotEffect ReadPlayShot(JsonElement data)
        {
            return PlayMusicShotEffect.Read(_audio, _tags, data);
        }
    }
}
