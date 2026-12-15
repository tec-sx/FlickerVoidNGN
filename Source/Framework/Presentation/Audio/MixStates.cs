using System;
using System.Collections.Generic;
using Straylight.Engine.Managers.Sound;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Presentation.Audio;

/// <summary>
/// Named states of the mix, switched on and off by tag. Each state's weight moves toward 1 while it holds and 0 while it does not,
/// over its fade; a bus's gain is the product of each state's duck eased by its weight, and its cutoff the lowest of them. Two
/// states are there from the start: <see cref="Indoors"/>, held while the ears are in a room, and <see cref="Paused"/>, held while
/// the game is paused; a game's own come from <c>.slmix</c> files and are turned on by the game. Buses are sent only when they change.
/// </summary>
public sealed class MixStates
{
    /// <summary>Within this of the last gain sent, a bus is not sent again.</summary>
    private const float GainEpsilon = 0.0005f;

    public readonly Tag Indoors;
    public readonly Tag Paused;

    private readonly SoundManager _sound;
    private readonly AudioLibrary _library;
    private readonly List<MixState> _states = new List<MixState>();
    private readonly List<MixState> _read = new List<MixState>();
    private readonly float[] _sentGains = new float[SoundManager.BusCount];
    private readonly float[] _sentCutoffs = new float[SoundManager.BusCount];
    private readonly float[] _gains = new float[SoundManager.BusCount];
    private readonly float[] _cutoffs = new float[SoundManager.BusCount];
    private float[] _weights = new float[8];
    private bool[] _set = new bool[8];
    private bool[] _holds = new bool[8];
    private Tag _room;
    private bool _paused;
    private bool _sent;

    internal MixStates(SoundManager sound, AudioLibrary library, TagRegistry tags)
    {
        _sound = sound;
        _library = library;
        Indoors = tags.Declare("Mix.Indoors");
        Paused = tags.Declare("Mix.Paused");
        Add(new MixState(Indoors, new MixDuck[] { new MixDuck(AudioBusType.Ambience, 0.6f, 1200) }, 0.3f));
        Add(new MixState(Paused, new MixDuck[] { new MixDuck(AudioBusType.Music, 0.7f, AudioFormat.NoCutoff) }, 0.2f));
    }

    public ReadOnlySpan<MixState> States
    {
        get
        {
            return System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_states);
        }
    }

    /// <summary>Adds a state, in place of one of the same name, which keeps its weight and whether it was set.</summary>
    public void Add(MixState state)
    {
        int at = Find(state.Name);
        if (at >= 0)
        {
            _states[at] = state;
            return;
        }

        _states.Add(state);
        if (_states.Count > _weights.Length)
        {
            Array.Resize(ref _weights, _weights.Length * 2);
            Array.Resize(ref _set, _set.Length * 2);
            Array.Resize(ref _holds, _holds.Length * 2);
        }
    }

    /// <summary>Adds the states of a <c>.slmix</c> file: <c>{ "states": [ { "name": "Mix.Talking", "fade": 0.4, "ducks": [ { "bus": "music", "gain": 0.5, "cutoff": 20000 } ] } ] }</c>.</summary>
    public void Load(string path)
    {
        _read.Clear();
        _library.ReadMix(path, _read);
        for (int i = 0; i < _read.Count; i++)
        {
            Add(_read[i]);
        }

        _read.Clear();
    }

    /// <summary>Turns a state on or off; it fades there from the next update. A state no file named does nothing.</summary>
    public void Set(Tag state, bool on)
    {
        int at = Find(state);
        if (at >= 0)
        {
            _set[at] = on;
        }
    }

    /// <summary>Whether a state holds now: turned on, or held by the room the ears are in or by the pause.</summary>
    public bool IsOn(Tag state)
    {
        int at = Find(state);
        return at >= 0 && _holds[at];
    }

    /// <summary>How far a state has faded in, from 0 to 1.</summary>
    public float GetWeight(Tag state)
    {
        int at = Find(state);
        if (at < 0)
        {
            return 0;
        }

        return _weights[at];
    }

    /// <summary>Once a frame: the room's state and the pause's hold, the weights move by the frame's real seconds, and changed buses are sent.</summary>
    internal void Update(float seconds, Tag room, bool paused)
    {
        _room = room;
        _paused = paused;
        bool changed = false;
        for (int i = 0; i < _states.Count; i++)
        {
            MixState state = _states[i];
            bool holds = _set[i] || (!_room.IsNone && state.Name == _room) || (_paused && state.Name == Paused);
            _holds[i] = holds;
            float target = 0;
            if (holds)
            {
                target = 1;
            }

            float weight = _weights[i];
            if (weight == target)
            {
                continue;
            }

            float step = 1;
            if (state.Fade > 0)
            {
                step = seconds / state.Fade;
            }

            if (target > weight)
            {
                weight = MathF.Min(target, weight + step);
            }
            else
            {
                weight = MathF.Max(target, weight - step);
            }

            _weights[i] = weight;
            changed = true;
        }

        if (changed || !_sent)
        {
            SendBuses();
        }
    }

    private void SendBuses()
    {
        for (int bus = 0; bus < SoundManager.BusCount; bus++)
        {
            _gains[bus] = 1;
            _cutoffs[bus] = AudioFormat.NoCutoff;
        }

        for (int i = 0; i < _states.Count; i++)
        {
            float weight = _weights[i];
            if (weight <= 0)
            {
                continue;
            }

            MixDuck[] ducks = _states[i].Ducks;
            for (int d = 0; d < ducks.Length; d++)
            {
                MixDuck duck = ducks[d];
                int bus = (int)duck.Bus;
                _gains[bus] *= 1 + ((duck.Gain - 1) * weight);
                float dulled = AudioFormat.NoCutoff + ((duck.Cutoff - AudioFormat.NoCutoff) * weight);
                _cutoffs[bus] = MathF.Min(_cutoffs[bus], dulled);
            }
        }

        for (int bus = 0; bus < SoundManager.BusCount; bus++)
        {
            float gain = _gains[bus];
            float cutoff = _cutoffs[bus];
            bool same = MathF.Abs(gain - _sentGains[bus]) < GainEpsilon && MathF.Abs(cutoff - _sentCutoffs[bus]) < 1;
            if (_sent && same)
            {
                continue;
            }

            _sound.SetBus((AudioBusType)bus, gain, cutoff);
            _sentGains[bus] = gain;
            _sentCutoffs[bus] = cutoff;
        }

        _sent = true;
    }

    private int Find(Tag state)
    {
        for (int i = 0; i < _states.Count; i++)
        {
            if (_states[i].Name == state)
            {
                return i;
            }
        }

        return -1;
    }
}
