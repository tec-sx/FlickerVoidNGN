using System;
using Straylight.Engine.Managers.Sound;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Presentation.Audio;

/// <summary>
/// Entities that make a lasting sound, a lantern's hum: the sound by path, whether it plays and how loud. An emitter sounds only
/// while the game plays and its entity is active, from where its entity is; a stop fades it out. A sound that loops holds a voice
/// only within hearing of the ears, and one that got none is tried again in turn. A sound that does not loop plays once each time it
/// starts: as it is started, as play begins, or as its entity turns active. Pattern: data-oriented table.
/// </summary>
public sealed class EmitterTable
{
    /// <summary>The seconds an emitter fades out over when play stops or its entity goes.</summary>
    public const float FadeSeconds = 0.1f;

    /// <summary>The emitters looked at a frame, in turn, for one that plays and has no voice.</summary>
    public const int TriesPerFrame = 64;

    private readonly EntityMap _map = new EntityMap(16);
    private readonly AudioManager _audio;
    private readonly EntityManager _entities;
    private string[] _sounds;
    private bool[] _playing;
    private float[] _volumes;
    private bool[] _changed;
    private bool[] _ended;
    private VoiceHandle[] _voices;
    private bool _heard;
    private int _next;

    internal EmitterTable(AudioManager audio, EntityManager entities)
    {
        _audio = audio;
        _entities = entities;
        int capacity = _map.Capacity;
        _sounds = new string[capacity];
        _playing = new bool[capacity];
        _volumes = new float[capacity];
        _changed = new bool[capacity];
        _ended = new bool[capacity];
        _voices = new VoiceHandle[capacity];
    }

    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    public ReadOnlySpan<Entity> Entities
    {
        get
        {
            return _map.Entities;
        }
    }

    /// <summary>Makes the entity an emitter of the sound (a <c>.slsound</c> or a sound file), in place of what it emitted, sounding at once if it plays and may be heard.</summary>
    public void Add(Entity entity, string sound, bool playing)
    {
        int row = _map.GetRow(entity);
        if (row >= 0)
        {
            StopVoice(row, 0);
        }
        else
        {
            row = _map.Add(entity);
            if (row == _sounds.Length)
            {
                Grow();
            }
        }

        _sounds[row] = sound;
        _playing[row] = playing;
        _volumes[row] = 1;
        _changed[row] = false;
        _ended[row] = false;
        _voices[row] = VoiceHandle.None;
        if (playing && CanSound(entity))
        {
            StartVoice(row);
        }
    }

    public bool Remove(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return false;
        }

        StopVoice(row, FadeSeconds);
        int moved;
        _map.Remove(entity, out row, out moved);
        _sounds[row] = _sounds[moved];
        _playing[row] = _playing[moved];
        _volumes[row] = _volumes[moved];
        _changed[row] = _changed[moved];
        _ended[row] = _ended[moved];
        _voices[row] = _voices[moved];
        _sounds[moved] = null!;
        return true;
    }

    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            Remove(destroyed[i]);
        }
    }

    public bool Has(Entity entity)
    {
        return _map.Has(entity);
    }

    public string GetSound(Entity entity)
    {
        return _sounds[RowOf(entity)];
    }

    /// <summary>Whether it plays while the game does: set by its scene, <see cref="Start"/> and <see cref="Stop"/>; no longer once a sound that does not loop has played out.</summary>
    public bool IsPlaying(Entity entity)
    {
        int row = RowOf(entity);
        return _playing[row] && !_ended[row];
    }

    public float GetVolume(Entity entity)
    {
        return _volumes[RowOf(entity)];
    }

    /// <summary>The voice it sounds on now; none while it is quiet.</summary>
    public VoiceHandle GetVoice(Entity entity)
    {
        return _voices[RowOf(entity)];
    }

    /// <summary>Plays the sound, from its start if it was quiet, at once while the entity is active.</summary>
    public void Start(Entity entity)
    {
        int row = RowOf(entity);
        _playing[row] = true;
        _changed[row] = true;
        _ended[row] = false;
        if (_voices[row].IsNone && CanSound(entity))
        {
            StartVoice(row);
        }
    }

    public void Stop(Entity entity, float fade)
    {
        int row = RowOf(entity);
        _playing[row] = false;
        _changed[row] = true;
        StopVoice(row, fade);
    }

    public void SetVolume(Entity entity, float volume)
    {
        int row = RowOf(entity);
        volume = Math.Clamp(volume, 0, 4);
        if (_volumes[row] == volume)
        {
            return;
        }

        _volumes[row] = volume;
        _changed[row] = true;
        if (!_voices[row].IsNone)
        {
            _audio.SetScale(_voices[row], volume);
        }
    }

    /// <summary>Whether it starts as play begins, whatever has played out since.</summary>
    internal bool PlaysFromStart(Entity entity)
    {
        return _playing[RowOf(entity)];
    }

    /// <summary>Whether a sound that does not loop has played out since it was started.</summary>
    internal bool HasEnded(Entity entity)
    {
        return _ended[RowOf(entity)];
    }

    internal int CountQuiet()
    {
        int quiet = 0;
        int count = _map.Count;
        for (int row = 0; row < count && _heard; row++)
        {
            if (_playing[row] && !_ended[row] && _voices[row].IsNone)
            {
                quiet++;
            }
        }

        return quiet;
    }

    internal bool WasChanged(Entity entity)
    {
        return _changed[RowOf(entity)];
    }

    internal void ClearChanged(Entity entity)
    {
        _changed[RowOf(entity)] = false;
    }

    /// <summary>Lays a saved state over the row: whether it plays and how loud, started or stopped as the game is.</summary>
    internal void Restore(Entity entity, bool playing, bool ended, float volume)
    {
        int row = RowOf(entity);
        _volumes[row] = volume;
        _changed[row] = true;
        if (!_voices[row].IsNone)
        {
            _audio.SetScale(_voices[row], volume);
        }

        _playing[row] = playing;
        _ended[row] = ended;
        if (!playing || ended)
        {
            StopVoice(row, 0);
        }
        else if (_voices[row].IsNone && CanSound(entity))
        {
            StartVoice(row);
        }
    }

    /// <summary>
    /// Follows the game: as play begins the emitters that play start, as it stops they fade out; an emitter's entity turned active
    /// starts it, turned inactive fades it out; and some of those that play and have no voice, as the ears were too far or none was
    /// free, are tried again.
    /// </summary>
    internal void Update(bool heard)
    {
        if (heard != _heard)
        {
            _heard = heard;
            int count = _map.Count;
            for (int row = 0; row < count; row++)
            {
                _ended[row] &= !heard;
                if (!heard)
                {
                    StopVoice(row, FadeSeconds);
                }
                else if (_playing[row] && _voices[row].IsNone && _entities.IsActive(_map.GetEntity(row)))
                {
                    StartVoice(row);
                }
            }
        }

        ReadOnlySpan<Entity> changed = _entities.ActiveChanged;
        for (int i = 0; i < changed.Length; i++)
        {
            Entity entity = changed[i];
            int row = _map.GetRow(entity);
            if (row < 0)
            {
                continue;
            }

            if (!_entities.IsActive(entity))
            {
                StopVoice(row, FadeSeconds);
            }
            else if (_playing[row] && _voices[row].IsNone && _heard)
            {
                _ended[row] = false;
                StartVoice(row);
            }
        }

        if (_heard)
        {
            StartQuiet();
        }
    }

    /// <summary>The voice of an emitter ended by itself: a sound that does not loop played out.</summary>
    internal void Ended(Entity entity, VoiceHandle voice)
    {
        int row = _map.GetRow(entity);
        if (row >= 0 && _voices[row] == voice)
        {
            _voices[row] = VoiceHandle.None;
            End(row);
        }
    }

    /// <summary>The voice of an emitter was taken from it; one that loops is given another in turn.</summary>
    internal void LoseVoice(Entity entity, VoiceHandle voice, bool loops)
    {
        int row = _map.GetRow(entity);
        if (row >= 0 && _voices[row] == voice)
        {
            _voices[row] = VoiceHandle.None;
            if (!loops)
            {
                End(row);
            }
        }
    }

    private void End(int row)
    {
        _ended[row] = true;
        _changed[row] = true;
    }

    private void StartQuiet()
    {
        int count = _map.Count;
        int tries = Math.Min(count, TriesPerFrame);
        for (int i = 0; i < tries; i++)
        {
            if (_next >= count)
            {
                _next = 0;
            }

            int row = _next;
            _next++;
            if (_playing[row] && !_ended[row] && _voices[row].IsNone && _entities.IsActive(_map.GetEntity(row)))
            {
                StartVoice(row);
            }
        }
    }

    // A sound that does not loop and could not be heard as it started is over.
    private void StartVoice(int row)
    {
        SoundDefinition? sound = _audio.Library.FindSound(_sounds[row]);
        if (sound is null)
        {
            return;
        }

        Entity entity = _map.GetEntity(row);
        _voices[row] = _audio.PlayEmitter(sound, entity, _volumes[row]);
        if (_voices[row].IsNone && !sound.Loops)
        {
            End(row);
        }
    }

    private bool CanSound(Entity entity)
    {
        return _heard && _entities.IsActive(entity);
    }

    private void StopVoice(int row, float fade)
    {
        VoiceHandle voice = _voices[row];
        if (voice.IsNone)
        {
            return;
        }

        _voices[row] = VoiceHandle.None;
        _audio.Stop(voice, fade);
    }

    private int RowOf(Entity entity)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            throw new ArgumentException("The entity is no emitter.", nameof(entity));
        }

        return row;
    }

    private void Grow()
    {
        int size = _sounds.Length * 2;
        Array.Resize(ref _sounds, size);
        Array.Resize(ref _playing, size);
        Array.Resize(ref _volumes, size);
        Array.Resize(ref _changed, size);
        Array.Resize(ref _ended, size);
        Array.Resize(ref _voices, size);
    }
}
