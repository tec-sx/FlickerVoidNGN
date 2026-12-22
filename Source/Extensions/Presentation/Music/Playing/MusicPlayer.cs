using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Managers.Sound;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Presentation.Music.Arrangement;
using Straylight.Extensions.Presentation.Music.Cues;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Audio;
using Straylight.Framework.Presentation.Audio.Tempo;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Extensions.Presentation.Music.Playing;

/// <summary>
/// Layered music and ambience on a grid of bars, a change waiting for the bar line. Each bus has a stack of arrangements, the top
/// one heard, each decided by its own <see cref="MusicSequencer"/>. Each update the player gathers the tags asked for (by scripts
/// and by the music areas someone stands in), tells the top sequencers which cue is wanted (the one nearest the tag asked most
/// recently) and which layers (asked, passing their conditions), fires the shots under tags newly asked, sends what the sequencers
/// decided to the Sound Manager and throws the scatter layers' sounds around the ears. An arrangement pushed over another holds it
/// at the bar it reached, and it continues from there. Saves keep the arrangements, their bars and the tags scripts asked for. It
/// keeps a row for each of the Engine's voice slots it plays on, let go as the Sound Manager tells the voice finished.
/// </summary>
public sealed class MusicPlayer
{
    /// <summary>How far ahead of the mixer anything is scheduled by default, 100 ms, so the command is there before its frame.</summary>
    public const int LookaheadFrames = 4800;

    /// <summary>The most a sound is stretched or squeezed to another tempo.</summary>
    private const double MostStretch = 4;

    /// <summary>The longest frame the lookahead follows, half a second; after a longer one, such as a load, the music joins in step.</summary>
    private const int LongestFollowed = 24000;

    /// <summary>The frames a stopped clip fades over at least, so it ends without a click.</summary>
    public const int DeclickFrames = 240;

    /// <summary>What the asks, the events and each arrangement's voices make room for up front, so a first cue change makes nothing.</summary>
    private const int Room = 16;

    private const double HoursInDay = 24;
    private const int Buses = SoundManager.BusCount;

    /// <summary>
    /// The least frames ahead of the mixer anything is scheduled, the device's buffer added; a longer frame of the last few seconds is
    /// taken in its place. What is sent later than its frame starts cut short (<see cref="SoundManager.LateStarts"/>).
    /// </summary>
    public int Lookahead = LookaheadFrames;

    /// <summary>Plays every layer whatever its conditions say, as a tool previewing an arrangement wants.</summary>
    public bool IgnoreConditions;

    private readonly AudioManager _audio;
    private readonly SoundManager _sound;
    private readonly AudioLibrary _sounds;
    private readonly MusicLibrary _library;
    private readonly TagRegistry _tags;
    private readonly FactDatabase _facts;
    private readonly TagTable _entityTags;
    private readonly EntityManager _entities;
    private readonly WorldClock _clock;
    private readonly List<Playing>[] _stacks = new List<Playing>[Buses];
    private readonly Dictionary<Tag, int> _scriptAsks = new Dictionary<Tag, int>(Room);
    private readonly Dictionary<Tag, int> _areaAsks = new Dictionary<Tag, int>(Room);
    private readonly List<Asked> _asked = new List<Asked>(Room);
    private readonly List<Tag> _newlyAsked = new List<Tag>(Room);
    private readonly MusicSequence _output = new MusicSequence();
    private readonly List<MusicEvent> _events = new List<MusicEvent>(Room * 4);
    private readonly Dictionary<StretchKey, SoundClip> _stretched = new Dictionary<StretchKey, SoundClip>();
    private readonly List<ClipPatternSource> _pool = new List<ClipPatternSource>(Room * 4);
    private readonly VoiceHandle[] _voices = new VoiceHandle[SoundManager.MaxVoices];
    private readonly ClipPatternSource?[] _sources = new ClipPatternSource?[SoundManager.MaxVoices];
    private readonly HashSet<string> _muted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _soloed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, float> _scales = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
    private int _shape;
    private SeededRandom _random;
    private int _voiceCount;
    private long _askCount;
    private double _seconds;
    private int _told;
    private long _position;
    private long _longest;
    private int _scenes;
    private bool _sceneLeft;

    /// <summary>The Audio library's version the clips held were read at.</summary>
    private int _files;

    internal MusicPlayer(AudioManager audio, SoundManager sound, MusicLibrary library, TagRegistry tags, FactDatabase facts, TagTable entityTags, EntityManager entities, WorldClock clock, ulong seed)
    {
        _audio = audio;
        _sound = sound;
        _sounds = audio.Library;
        _library = library;
        _tags = tags;
        _facts = facts;
        _entityTags = entityTags;
        _entities = entities;
        _clock = clock;
        _random = new SeededRandom(seed);
        for (int bus = 0; bus < Buses; bus++)
        {
            _stacks[bus] = new List<Playing>(4);
        }
    }

    /// <summary>What the music did up to the last update (cues queued and started, markers, beats, shots), kept until the next one.</summary>
    public ReadOnlySpan<MusicEvent> Events
    {
        get
        {
            return System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_events);
        }
    }

    /// <summary>The voices it plays now: its loops, fills and shots.</summary>
    public int Voices
    {
        get
        {
            return _voiceCount;
        }
    }

    /// <summary>The clips stretched to another tempo and kept, each made once.</summary>
    public int StretchedClips
    {
        get
        {
            return _stretched.Count;
        }
    }

    private long Horizon
    {
        get
        {
            return _sound.Position + Ahead;
        }
    }

    private int Ahead
    {
        get
        {
            return (int)Math.Max(Lookahead, _longest) + _sound.BufferFrames + AudioFormat.BlockFrames;
        }
    }

    /// <summary>Plays an arrangement as its bus's music, in place of the one heard there, on that one's next bar; nothing when it already plays.</summary>
    public void Play(MusicArrangement arrangement)
    {
        List<Playing> stack = _stacks[(int)arrangement.Bus];
        if (stack.Count > 0 && IsSame(stack[stack.Count - 1].Arrangement, arrangement))
        {
            return;
        }

        Playing playing = CreatePlaying(arrangement);
        if (stack.Count == 0)
        {
            Begin(playing, Horizon, double.NaN, false);
            stack.Add(playing);
            return;
        }

        Playing top = stack[stack.Count - 1];
        if (top.Held)
        {
            playing.Held = true;
            stack[stack.Count - 1] = playing;
            return;
        }

        long at = top.Sequencer.NextLine(Horizon, QuantizeType.Bar);
        Halt(top, at, false);
        Begin(playing, at, double.NaN, false);
        stack[stack.Count - 1] = playing;
    }

    /// <summary>Plays an arrangement over its bus's music, which is held at the bar line the new one comes in on, its fill-ins leading in.</summary>
    public void Push(MusicArrangement arrangement)
    {
        List<Playing> stack = _stacks[(int)arrangement.Bus];
        if (arrangement.TempoFromBelow && stack.Count > 0)
        {
            arrangement = arrangement.WithGridOf(stack[stack.Count - 1].Arrangement);
        }

        Playing playing = CreatePlaying(arrangement);
        long start = Horizon;
        bool fills = false;
        if (stack.Count > 0)
        {
            Playing top = stack[stack.Count - 1];
            GatherAsked();
            UpdateWants(playing, CreateContext());
            long lead = playing.Sequencer.GetFillInFrames();
            start = top.Sequencer.NextLine(Horizon + lead, QuantizeType.Bar);
            top.HeldLayers = CountLayersOn(top);
            top.HeldBar = Halt(top, start, false);
            top.Held = true;
            fills = true;
        }

        Begin(playing, start, double.NaN, fills);
        stack.Add(playing);
    }

    /// <summary>Ends the bus's top arrangement on its next bar with its fill-outs, and the one below continues from the bar it was held at.</summary>
    public void Pop(AudioBusType bus)
    {
        List<Playing> stack = _stacks[(int)bus];
        if (stack.Count < 2)
        {
            Stop(bus);
            return;
        }

        Playing top = stack[stack.Count - 1];
        Playing below = stack[stack.Count - 2];
        long resume = top.Sequencer.NextLine(Horizon, QuantizeType.Bar);
        Halt(top, resume, true);
        below.Held = false;
        Begin(below, resume, below.HeldBar, false);
        stack.RemoveAt(stack.Count - 1);
    }

    /// <summary>Ends the bus's music on its next bar, and what was held under it.</summary>
    public void Stop(AudioBusType bus)
    {
        List<Playing> stack = _stacks[(int)bus];
        if (stack.Count == 0)
        {
            return;
        }

        Playing top = stack[stack.Count - 1];
        long at = top.Sequencer.NextLine(Horizon, QuantizeType.Bar);
        Halt(top, at, false);
        stack.Clear();
    }

    /// <summary>Ends the bus's music at once, fills and shots too.</summary>
    public void StopNow(AudioBusType bus)
    {
        List<Playing> stack = _stacks[(int)bus];
        for (int i = 0; i < stack.Count; i++)
        {
            Playing playing = stack[i];
            playing.Sequencer.Stop(_sound.Position, _output, false, true);
            Apply(playing);
        }

        stack.Clear();
    }

    /// <summary>Asks for the cues and layers under a tag, and fires its shots; each ask is released once. Saves keep these asks.</summary>
    public void Ask(Tag tag)
    {
        Count(_scriptAsks, tag, 1);
    }

    public void Release(Tag tag)
    {
        Count(_scriptAsks, tag, -1);
    }

    /// <summary>Whether a script asks for the tag now; an area that asks for it does not count.</summary>
    public bool IsAsked(Tag tag)
    {
        return _scriptAsks.ContainsKey(tag);
    }

    /// <summary>Plays a cue of the bus's music whatever is asked, through its fills on the bar; none gives the choice back to the asks.</summary>
    public void SetCue(Tag cue, AudioBusType bus)
    {
        List<Playing> stack = _stacks[(int)bus];
        if (stack.Count == 0)
        {
            return;
        }

        Playing top = stack[stack.Count - 1];
        Pick(top, cue);
        GatherAsked();
        UpdateWants(top, CreateContext());
    }

    /// <summary>Fires the shots under a tag of the music heard, or else of the ambience: each queues its next block.</summary>
    public void Trigger(Tag shot)
    {
        if (!Fire(AudioBusType.Music, shot))
        {
            Fire(AudioBusType.Ambience, shot);
        }
    }

    public MusicArrangement? GetCurrent(AudioBusType bus)
    {
        List<Playing> stack = _stacks[(int)bus];
        if (stack.Count == 0)
        {
            return null;
        }

        return stack[stack.Count - 1].Arrangement;
    }

    /// <summary>The cue heard on the bus; none without one.</summary>
    public Tag GetCue(AudioBusType bus)
    {
        List<Playing> stack = _stacks[(int)bus];
        if (stack.Count == 0)
        {
            return Tag.None;
        }

        return stack[stack.Count - 1].Sequencer.GetCue(_sound.Position);
    }

    /// <summary>The cue a change on the bus waits to enter; none when none does.</summary>
    public Tag GetQueuedCue(AudioBusType bus)
    {
        List<Playing> stack = _stacks[(int)bus];
        if (stack.Count == 0)
        {
            return Tag.None;
        }

        return stack[stack.Count - 1].Sequencer.GetQueuedCue();
    }

    public BarPosition GetPosition(AudioBusType bus)
    {
        List<Playing> stack = _stacks[(int)bus];
        if (stack.Count == 0)
        {
            return new BarPosition(1, 1, 0);
        }

        return stack[stack.Count - 1].Sequencer.GetPosition(_sound.Position);
    }

    public bool IsLayerOn(string layer, AudioBusType bus)
    {
        List<Playing> stack = _stacks[(int)bus];
        if (stack.Count == 0)
        {
            return false;
        }

        MusicSequencer sequencer = stack[stack.Count - 1].Sequencer;
        int index = FindLayer(sequencer, layer);
        return index >= 0 && sequencer.IsLayerOn(index);
    }

    /// <summary>
    /// Plays an arrangement held in memory, as a tool holds it while it is edited, in place of its bus's music and from a bar, at
    /// once and without fills; the cue there stays wanted until something asks for another.
    /// </summary>
    public void Preview(MusicArrangement arrangement, double bar)
    {
        StopNow(arrangement.Bus);
        Playing playing = CreatePlaying(arrangement);
        GatherAsked();
        UpdateWants(playing, CreateContext());
        playing.Sequencer.Hour = _clock.Hour;
        playing.Sequencer.Seek(Horizon, bar, _output);
        Apply(playing);
        _stacks[(int)arrangement.Bus].Add(playing);
    }

    /// <summary>Jumps the bus's music to a bar (counted from 1) at once and without fills.</summary>
    public void Seek(double bar, AudioBusType bus)
    {
        List<Playing> stack = _stacks[(int)bus];
        if (stack.Count == 0)
        {
            return;
        }

        Playing top = stack[stack.Count - 1];
        top.Sequencer.Seek(Horizon, bar, _output);
        Apply(top);
    }

    /// <summary>The bars heard before a change already scheduled on a bus leaves its cue; NaN when none is.</summary>
    public double GetBarsToChange(AudioBusType bus)
    {
        List<Playing> stack = _stacks[(int)bus];
        if (stack.Count == 0)
        {
            return double.NaN;
        }

        MusicSequencer sequencer = stack[stack.Count - 1].Sequencer;
        long exit = sequencer.GetQueuedExit();
        if (exit < 0 || sequencer.BarFrames <= 0)
        {
            return double.NaN;
        }

        long left = Math.Max(0, exit - _sound.Position);
        return left / sequencer.BarFrames;
    }

    /// <summary>The frame a bar of the bus's music is reached on this pass, counted from 1 with fractions; -1 without music or a tempo.</summary>
    public long GetFrameOfBar(double bar, AudioBusType bus)
    {
        List<Playing> stack = _stacks[(int)bus];
        if (stack.Count == 0)
        {
            return -1;
        }

        return stack[stack.Count - 1].Sequencer.GetFrameOfBar(bar, _sound.Position);
    }

    /// <summary>Silences a layer by name in whatever plays, keeping it on.</summary>
    public void SetLayerMuted(string layer, bool muted)
    {
        if (muted)
        {
            _muted.Add(layer);
        }
        else
        {
            _muted.Remove(layer);
        }

        _shape++;
    }

    /// <summary>While any layer is soloed, only the soloed ones sound.</summary>
    public void SetLayerSoloed(string layer, bool soloed)
    {
        if (soloed)
        {
            _soloed.Add(layer);
        }
        else
        {
            _soloed.Remove(layer);
        }

        _shape++;
    }

    /// <summary>Scales a layer's gain by name in whatever plays, over its file's own.</summary>
    public void SetLayerGain(string layer, float gain)
    {
        _scales[layer] = Math.Max(0, gain);
        _shape++;
    }

    /// <summary>The loudest a layer of the bus's music played in the meters taken; 0 for a layer it has not.</summary>
    public float GetLayerLevel(string layer, AudioBusType bus, SoundMeters meters)
    {
        List<Playing> stack = _stacks[(int)bus];
        if (stack.Count == 0)
        {
            return 0;
        }

        Playing top = stack[stack.Count - 1];
        int index = FindLayer(top.Sequencer, layer);
        if (index < 0)
        {
            return 0;
        }

        return PeakOf(top, index, -1, meters);
    }

    /// <summary>The loudest a shot layer of the bus's music played in the meters taken; 0 for a shot it has not.</summary>
    public float GetShotLevel(Tag shot, AudioBusType bus, SoundMeters meters)
    {
        List<Playing> stack = _stacks[(int)bus];
        if (stack.Count == 0 || shot.IsNone)
        {
            return 0;
        }

        Playing top = stack[stack.Count - 1];
        int index = top.Arrangement.FindShot(shot);
        if (index < 0)
        {
            return 0;
        }

        return PeakOf(top, -1, index, meters);
    }

    /// <summary>The bus's stack from the top down, as many as <paramref name="entries"/> holds; the count written.</summary>
    public int GetStack(AudioBusType bus, Span<MusicStackEntry> entries)
    {
        List<Playing> stack = _stacks[(int)bus];
        int count = 0;
        for (int i = stack.Count - 1; i >= 0 && count < entries.Length; i--)
        {
            Playing playing = stack[i];
            if (playing.Held)
            {
                entries[count] = new MusicStackEntry(playing.Arrangement, true, playing.HeldBar, playing.HeldLayers);
            }
            else
            {
                BarPosition position = playing.Sequencer.GetPosition(_sound.Position);
                entries[count] = new MusicStackEntry(playing.Arrangement, false, position.Bars + 1, CountLayersOn(playing));
            }

            count++;
        }

        return count;
    }

    /// <summary>The arrangements on every stack.</summary>
    public int CountArrangements()
    {
        int count = 0;
        for (int bus = 0; bus < Buses; bus++)
        {
            count += _stacks[bus].Count;
        }

        return count;
    }

    internal void AskArea(Tag tag)
    {
        Count(_areaAsks, tag, 1);
    }

    internal void ForgetAreas()
    {
        _areaAsks.Clear();
    }

    internal void EnterScene()
    {
        _scenes++;
    }

    internal void LeaveScene()
    {
        _scenes--;
        _sceneLeft = true;
    }

    public void GetStatistics(ref MusicStatistics statistics)
    {
        statistics.Voices = _voiceCount;
        statistics.Arrangements = CountArrangements();
        statistics.StretchedClips = _stretched.Count;
        statistics.Lookahead = Ahead;
    }

    /// <summary>
    /// Once a frame: voices that finished are let go, then the bars ahead are decided. <paramref name="seconds"/> are real ones;
    /// scatter layers throw only while simulating.
    /// </summary>
    internal void Update(float seconds, bool simulating)
    {
        ReleaseFinished();
        FollowFiles();
        _events.RemoveRange(0, _told);
        if (simulating)
        {
            _seconds += seconds;
        }

        if (_sceneLeft)
        {
            _sceneLeft = false;
            if (_scenes <= 0)
            {
                Stop(AudioBusType.Music);
                Stop(AudioBusType.Ambience);
            }
        }

        GatherAsked();
        RuleContext context = CreateContext();
        long position = _sound.Position;
        long passed = position - _position;
        _position = position;

        // The longest frame is forgotten slower than the mixer plays, so the horizon never moves back over what was sent.
        long forgotten = Math.Min(_longest / 128, passed / 8);
        _longest = Math.Max(_longest - forgotten, Math.Min(passed, LongestFollowed));
        long horizon = Horizon;
        for (int bus = 0; bus < Buses; bus++)
        {
            List<Playing> stack = _stacks[bus];
            if (stack.Count == 0 || stack[stack.Count - 1].Held)
            {
                continue;
            }

            Playing top = stack[stack.Count - 1];
            top.Sequencer.Hour = _clock.Hour;
            UpdateWants(top, context);
            FireAskedShots(top);
            top.Sequencer.Advance(position, horizon, _output);
            Apply(top);
            StartRefused(top);
            if (top.Shape != _shape)
            {
                ApplyGains(top);
            }

            if (simulating)
            {
                Scatter(top, context);
            }
        }

        _newlyAsked.Clear();
        _told = _events.Count;
    }

    /// <summary>What a save keeps: the tags scripts asked for, then each stack bottom up with the bar it is at and the cue set over the asks.</summary>
    internal void Save(SaveWriter writer)
    {
        writer.Write(_scriptAsks.Count);
        foreach (KeyValuePair<Tag, int> ask in _scriptAsks)
        {
            writer.Write(ask.Key);
            writer.Write(ask.Value);
        }

        writer.Write(CountArrangements());
        for (int bus = 0; bus < Buses; bus++)
        {
            List<Playing> stack = _stacks[bus];
            for (int i = 0; i < stack.Count; i++)
            {
                Playing playing = stack[i];
                double bar = playing.Sequencer.GetSaveBar(_sound.Position);
                if (playing.Held)
                {
                    bar = Math.Floor(playing.HeldBar);
                }

                Tag cue = Tag.None;
                if (playing.PickedCue >= 0)
                {
                    cue = playing.Arrangement.Cues[playing.PickedCue].Name;
                }

                writer.Write(playing.Arrangement.Path);
                writer.Write(bus);
                writer.Write(bar);
                writer.Write(cue);
            }
        }
    }

    /// <summary>Puts a save back: everything stops now, the asks are laid back, and each stack's lower arrangements are held and its top continues from its bar.</summary>
    internal void Load(ref SaveReader reader)
    {
        Reset();
        int asks = reader.ReadInt();
        for (int i = 0; i < asks; i++)
        {
            Tag tag = reader.ReadTag();
            int count = reader.ReadInt();
            if (!tag.IsNone && count > 0)
            {
                _scriptAsks[tag] = count;
            }
        }

        GatherAsked();
        long start = Horizon;
        int arrangements = reader.ReadInt();
        for (int i = 0; i < arrangements; i++)
        {
            string path = reader.ReadText();
            int bus = reader.ReadInt();
            double bar = reader.ReadDouble();
            Tag cue = reader.ReadTag();
            MusicArrangement? arrangement = _library.Find(path);
            if (arrangement is null || bus < 0 || bus >= Buses)
            {
                continue;
            }

            List<Playing> stack = _stacks[bus];
            if (stack.Count > 0)
            {
                Playing below = stack[stack.Count - 1];
                if (!below.Held)
                {
                    Halt(below, start, false);
                }

                below.HeldBar = below.StartBar;
                below.Held = true;
            }

            Playing playing = CreatePlaying(arrangement);
            playing.StartBar = Math.Max(1, bar);
            Pick(playing, cue);
            Begin(playing, start, playing.StartBar, false);
            stack.Add(playing);
        }
    }

    /// <summary>A new game: every bus stops now and no script asks for anything.</summary>
    internal void Reset()
    {
        for (int bus = 0; bus < Buses; bus++)
        {
            StopNow((AudioBusType)bus);
        }

        _scriptAsks.Clear();
    }

    /// <summary>As the game is taken down: every voice it plays stops at once, and every stack is let go.</summary>
    internal void StopAll()
    {
        for (int slot = 0; slot < SoundManager.MaxVoices; slot++)
        {
            VoiceHandle voice = _voices[slot];
            if (!voice.IsNone)
            {
                _sound.Stop(voice, 0);
                _voices[slot] = VoiceHandle.None;
                _sources[slot] = null;
            }
        }

        _voiceCount = 0;
        for (int bus = 0; bus < Buses; bus++)
        {
            _stacks[bus].Clear();
        }
    }

    private static void Count(Dictionary<Tag, int> asks, Tag tag, int change)
    {
        if (tag.IsNone)
        {
            return;
        }

        int count;
        asks.TryGetValue(tag, out count);
        count += change;
        if (count <= 0)
        {
            asks.Remove(tag);
        }
        else
        {
            asks[tag] = count;
        }
    }

    private static bool IsSame(MusicArrangement a, MusicArrangement b)
    {
        return ReferenceEquals(a, b) || string.Equals(a.Path, b.Path, StringComparison.OrdinalIgnoreCase);
    }

    private static int FindLayer(MusicSequencer sequencer, string layer)
    {
        ReadOnlySpan<MusicLayer> layers = sequencer.Layers;
        for (int i = 0; i < layers.Length; i++)
        {
            if (string.Equals(layers[i].Name, layer, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private static int CountLayersOn(Playing playing)
    {
        int count = 0;
        int layers = playing.Arrangement.Layers.Count;
        for (int layer = 0; layer < layers; layer++)
        {
            if (playing.Sequencer.IsLayerOn(layer))
            {
                count++;
            }
        }

        return count;
    }

    private static AudioBusType BusOf(MusicArrangement arrangement, int layer, int shot)
    {
        if (layer >= 0)
        {
            AudioBusType? own = arrangement.Layers[layer].Bus;
            if (own.HasValue)
            {
                return own.Value;
            }

            return arrangement.Bus;
        }

        if (shot >= 0)
        {
            AudioBusType? own = arrangement.Shots[shot].Bus;
            if (own.HasValue)
            {
                return own.Value;
            }
        }

        return arrangement.Bus;
    }

    private static float GainOf(MusicArrangement arrangement, int layer, int shot)
    {
        if (layer >= 0)
        {
            return arrangement.Gain * arrangement.Layers[layer].Gain;
        }

        if (shot >= 0)
        {
            return arrangement.Gain * arrangement.Shots[shot].Gain;
        }

        return arrangement.Gain;
    }

    // Every sound the arrangement can play is loaded at once, stretched to its tempo, so the sequencer knows each one's length.
    private Playing CreatePlaying(MusicArrangement arrangement)
    {
        MusicLengths lengths = new MusicLengths(arrangement);
        int layers = arrangement.Layers.Count;

        // Two loop players a layer wait in the pool, for a loop and the one taking its place at a cue change.
        while (_pool.Count < layers * 2)
        {
            _pool.Add(new ClipPatternSource());
        }

        MusicSequencer sequencer = new MusicSequencer(arrangement, lengths, DeclickFrames);
        Playing playing = new Playing(arrangement, sequencer, lengths);
        LoadClips(playing);
        return playing;
    }

    private void LoadClips(Playing playing)
    {
        MusicArrangement arrangement = playing.Arrangement;
        MusicLengths lengths = playing.Lengths;
        for (int i = 0; i < playing.Clips.Length; i++)
        {
            MusicLayer layer = arrangement.Layers[i];
            if (!layer.Scatters)
            {
                for (int c = 0; c < layer.Clips.Count; c++)
                {
                    SoundClip? clip = LoadClip(arrangement, layer.Tempo, layer.Clips[c].Sound);
                    playing.Clips[i][c] = clip;
                    lengths.Clips[i][c] = Length(clip);
                }
            }

            for (int f = 0; f < layer.Fills.Count; f++)
            {
                SoundClip? fill = LoadClip(arrangement, layer.Tempo, layer.Fills[f].Sound);
                playing.Fills[i][f] = fill;
                lengths.Fills[i][f] = Length(fill);
            }
        }

        for (int s = 0; s < playing.Shots.Length; s++)
        {
            SoundClip? shot = LoadClip(arrangement, 0, arrangement.Shots[s].Sound);
            playing.Shots[s] = shot;
            lengths.Shots[s] = Length(shot);
        }
    }

    /// <summary>Once a sound file changed: the stretches of the clips the Engine let go are let go too, and what plays takes the new clips for its next starts.</summary>
    private void FollowFiles()
    {
        if (_files == _sounds.Version)
        {
            return;
        }

        _files = _sounds.Version;
        foreach (KeyValuePair<StretchKey, SoundClip> pair in _stretched)
        {
            if (pair.Key.Clip.IsDisposed)
            {
                pair.Value.Dispose();
                _stretched.Remove(pair.Key);
            }
        }

        for (int bus = 0; bus < Buses; bus++)
        {
            List<Playing> stack = _stacks[bus];
            for (int i = 0; i < stack.Count; i++)
            {
                LoadClips(stack[i]);
            }
        }
    }

    private static long Length(SoundClip? clip)
    {
        if (clip is null)
        {
            return 0;
        }

        return clip.Frames;
    }

    /// <summary>A sound's clip, stretched from a layer's own tempo to the arrangement's (each stretch made once and kept).</summary>
    private SoundClip? LoadClip(MusicArrangement arrangement, float tempo, string sound)
    {
        SoundClip? clip = _sounds.FindClip(sound);
        if (clip is null || tempo <= 0 || arrangement.BeatsPerMinute <= 0 || MathF.Abs(tempo - arrangement.BeatsPerMinute) < 0.01f)
        {
            return clip;
        }

        double ratio = tempo / (double)arrangement.BeatsPerMinute;
        if (ratio < 1 / MostStretch || ratio > MostStretch)
        {
            _library.Warn(arrangement.Path + ": a layer's own tempo is not within a quarter to four times the tempo it plays at, so its sounds play as they are.");
            return clip;
        }

        StretchKey key = new StretchKey(clip, ratio);
        SoundClip? stretched;
        if (!_stretched.TryGetValue(key, out stretched))
        {
            stretched = TimeStretch.Stretch(_sound, clip, ratio);
            _stretched[key] = stretched;
        }

        return stretched;
    }

    /// <summary>Starts an arrangement's sequencer on a frame, from a bar or its start, with the layers and cue wanted now.</summary>
    private void Begin(Playing playing, long frame, double bar, bool fillIns)
    {
        GatherAsked();
        UpdateWants(playing, CreateContext());
        playing.Sequencer.Hour = _clock.Hour;
        playing.Sequencer.Start(frame, _output, bar, fillIns);
        Apply(playing);
    }

    private double Halt(Playing playing, long frame, bool fillOuts)
    {
        double bar = playing.Sequencer.Stop(frame, _output, fillOuts, false);
        Apply(playing);
        return bar;
    }

    private bool Fire(AudioBusType bus, Tag shot)
    {
        List<Playing> stack = _stacks[(int)bus];
        if (stack.Count == 0 || shot.IsNone)
        {
            return false;
        }

        Playing top = stack[stack.Count - 1];
        List<MusicShot> shots = top.Arrangement.Shots;
        bool found = false;
        top.Sequencer.Hour = _clock.Hour;
        for (int i = 0; i < shots.Count; i++)
        {
            if (_tags.IsA(shot, shots[i].Name))
            {
                top.Sequencer.FireShot(i, _output);
                found = true;
            }
        }

        if (found)
        {
            Apply(top);
        }

        return found;
    }

    /// <summary>The tags asked now, by scripts and areas, each newly asked one numbered after the rest and kept for the shots it fires.</summary>
    private void GatherAsked()
    {
        for (int i = _asked.Count - 1; i >= 0; i--)
        {
            Tag tag = _asked[i].Tag;
            if (!_scriptAsks.ContainsKey(tag) && !_areaAsks.ContainsKey(tag))
            {
                _asked.RemoveAt(i);
            }
        }

        foreach (KeyValuePair<Tag, int> ask in _scriptAsks)
        {
            Note(ask.Key);
        }

        foreach (KeyValuePair<Tag, int> ask in _areaAsks)
        {
            Note(ask.Key);
        }
    }

    private void Note(Tag tag)
    {
        for (int i = 0; i < _asked.Count; i++)
        {
            if (_asked[i].Tag == tag)
            {
                return;
            }
        }

        _askCount++;
        _asked.Add(new Asked(tag, _askCount));
        _newlyAsked.Add(tag);
    }

    /// <summary>Who the layers' conditions are about: the listener.</summary>
    private RuleContext CreateContext()
    {
        return new RuleContext(_audio.Listener, Entity.None, _facts, _entityTags, _entities);
    }

    /// <summary>Tells a sequencer which of its layers are wanted and which cue: the one set, else the one nearest the tag asked most recently, else its first.</summary>
    private void UpdateWants(Playing playing, in RuleContext context)
    {
        MusicArrangement arrangement = playing.Arrangement;
        int layers = arrangement.Layers.Count;
        for (int layer = 0; layer < layers; layer++)
        {
            bool wanted = IsWanted(arrangement.Layers[layer], in context);
            playing.Sequencer.SetLayerWanted(layer, wanted);
        }

        int cue = -1;
        long latest = -1;
        for (int a = 0; a < _asked.Count; a++)
        {
            Asked asked = _asked[a];
            if (asked.Order <= latest)
            {
                continue;
            }

            int nearest = FindCue(arrangement, asked.Tag);
            if (nearest >= 0)
            {
                cue = nearest;
                latest = asked.Order;
            }
        }

        if (playing.PickedCue >= 0)
        {
            cue = playing.PickedCue;
        }

        if (cue != playing.ChosenCue)
        {
            playing.ChosenCue = cue;
            playing.Sequencer.Want(cue);
        }
    }

    private static void Pick(Playing playing, Tag cue)
    {
        List<MusicCue> cues = playing.Arrangement.Cues;
        playing.PickedCue = -1;
        for (int i = 0; i < cues.Count; i++)
        {
            if (!cue.IsNone && cues[i].Name == cue)
            {
                playing.PickedCue = i;
            }
        }
    }

    /// <summary>The cue a tag asks for: of those whose name it is or is under, the one named most nearly; -1 for none.</summary>
    private int FindCue(MusicArrangement arrangement, Tag tag)
    {
        List<MusicCue> cues = arrangement.Cues;
        int found = -1;
        for (int i = 0; i < cues.Count; i++)
        {
            Tag name = cues[i].Name;
            if (!_tags.IsA(tag, name))
            {
                continue;
            }

            if (found < 0 || _tags.IsA(name, cues[found].Name))
            {
                found = i;
            }
        }

        return found;
    }

    private bool IsWanted(MusicLayer layer, in RuleContext context)
    {
        bool asked = layer.Triggers.Count == 0;
        for (int a = 0; a < _asked.Count && !asked; a++)
        {
            Tag tag = _asked[a].Tag;
            for (int t = 0; t < layer.Triggers.Count; t++)
            {
                if (_tags.IsA(tag, layer.Triggers[t]))
                {
                    asked = true;
                    break;
                }
            }
        }

        if (!asked)
        {
            return false;
        }

        return IgnoreConditions || layer.When.Conditions.Length == 0 || layer.When.Evaluate(in context);
    }

    private void FireAskedShots(Playing playing)
    {
        List<MusicShot> shots = playing.Arrangement.Shots;
        if (shots.Count == 0)
        {
            return;
        }

        for (int a = 0; a < _newlyAsked.Count; a++)
        {
            Tag tag = _newlyAsked[a];
            for (int i = 0; i < shots.Count; i++)
            {
                if (_tags.IsA(tag, shots[i].Name))
                {
                    playing.Sequencer.FireShot(i, _output);
                }
            }
        }
    }

    /// <summary>Starts a voice a sequencer asked for; false when it got none, every one being taken.</summary>
    private bool TryStart(Playing playing, in MusicVoiceStart start)
    {
        SoundClip? clip = ClipOf(playing, in start);
        if (clip is null)
        {
            return true;
        }

        MusicArrangement arrangement = playing.Arrangement;
        VoiceDescription description = new VoiceDescription(BusOf(arrangement, start.Layer, start.Shot));
        float gain = GainOf(arrangement, start.Layer, start.Shot) * Shape(arrangement, start.Layer);
        description.Left = gain;
        description.Right = gain;
        description.StartFrame = start.Frame;
        description.FadeInFrames = start.FadeIn;
        description.CatchUp = true;
        ClipPatternSource? source = null;
        VoiceHandle voice;
        long end = long.MaxValue;
        if (start.HasPattern)
        {
            source = TakeSource();
            source.Set(clip, in start.Pattern, DeclickFrames);
            voice = _sound.Play(source, in description);
        }
        else
        {
            end = start.Frame + clip.Frames;
            if (end < _sound.Position)
            {
                return true;
            }

            voice = _sound.Play(clip, in description);
        }

        if (voice.IsNone)
        {
            if (source is not null)
            {
                _pool.Add(source);
            }

            return false;
        }

        Hold(voice, source);
        playing.Voices.Add(new PlayedVoice(start.Id, voice, end, start.Layer, start.Shot, gain));
        return true;
    }

    /// <summary>Asks again for the voices refused, now that some are free: each joins in where it would be.</summary>
    private void StartRefused(Playing playing)
    {
        List<MusicVoiceStart> refused = playing.Refused;
        for (int i = refused.Count - 1; i >= 0 && _sound.VoicesPlaying < SoundManager.MaxVoices; i--)
        {
            MusicVoiceStart start = refused[i];
            if (TryStart(playing, in start))
            {
                refused.RemoveAt(i);
            }
        }
    }

    /// <summary>Sends what a sequencer decided to the Sound Manager and its events to the list, and clears it.</summary>
    private void Apply(Playing playing)
    {
        List<MusicVoiceStart> starts = _output.Starts;
        for (int i = 0; i < starts.Count; i++)
        {
            MusicVoiceStart start = starts[i];
            if (!TryStart(playing, in start))
            {
                playing.Refused.Add(start);
                _library.Warn(playing.Arrangement.Path + ": a layer got no voice, every one being taken; it joins in when one is free.");
            }
        }

        List<MusicVoiceStop> stops = _output.Stops;
        for (int i = 0; i < stops.Count; i++)
        {
            MusicVoiceStop stop = stops[i];
            playing.ForgetRefused(stop.Id);
            int at = playing.FindVoice(stop.Id);
            if (at >= 0)
            {
                _sound.StopAt(playing.Voices[at].Voice, stop.Frame, stop.Fade);
                playing.Voices.RemoveAt(at);
            }
        }

        List<MusicEvent> events = _output.Events;
        for (int i = 0; i < events.Count; i++)
        {
            _events.Add(events[i]);
        }

        if (_output.HasBeat)
        {
            _events.Add(_output.Beat);
        }

        _output.Clear();
        long position = _sound.Position;
        for (int i = playing.Voices.Count - 1; i >= 0; i--)
        {
            if (playing.Voices[i].End < position)
            {
                playing.Voices.RemoveAt(i);
            }
        }
    }

    /// <summary>What a tool's mute, solo and scale make of a layer's gain: 1 for none and for what is not a layer.</summary>
    private float Shape(MusicArrangement arrangement, int layer)
    {
        if (layer < 0 || _shape == 0)
        {
            return 1;
        }

        string name = arrangement.Layers[layer].Name;
        if (_muted.Contains(name) || (_soloed.Count > 0 && !_soloed.Contains(name)))
        {
            return 0;
        }

        float scale;
        if (_scales.TryGetValue(name, out scale))
        {
            return scale;
        }

        return 1;
    }

    /// <summary>Sets the gain of every layer voice an arrangement plays to its shaped one, after a tool changed mute, solo or a scale.</summary>
    private void ApplyGains(Playing playing)
    {
        playing.Shape = _shape;
        MusicArrangement arrangement = playing.Arrangement;
        for (int i = 0; i < playing.Voices.Count; i++)
        {
            PlayedVoice played = playing.Voices[i];
            if (played.Layer < 0)
            {
                continue;
            }

            float gain = GainOf(arrangement, played.Layer, -1) * Shape(arrangement, played.Layer);
            if (MathF.Abs(gain - played.Gain) < 0.0001f)
            {
                continue;
            }

            _sound.SetVoice(played.Voice, gain, gain);
            playing.Voices[i] = new PlayedVoice(played.Id, played.Voice, played.End, played.Layer, played.Shot, gain);
        }
    }

    private static float PeakOf(Playing playing, int layer, int shot, SoundMeters meters)
    {
        float peak = 0;
        for (int i = 0; i < playing.Voices.Count; i++)
        {
            PlayedVoice played = playing.Voices[i];
            bool layerVoice = layer >= 0 && played.Layer == layer;
            bool shotVoice = shot >= 0 && played.Layer < 0 && played.Shot == shot;
            if (layerVoice || shotVoice)
            {
                float level = meters.GetPeak(played.Voice);
                peak = MathF.Max(peak, level);
            }
        }

        return peak;
    }

    private static SoundClip? ClipOf(Playing playing, in MusicVoiceStart start)
    {
        if (start.Shot >= 0)
        {
            return playing.Shots[start.Shot];
        }

        if (start.Fill >= 0)
        {
            return playing.Fills[start.Layer][start.Fill];
        }

        return playing.Clips[start.Layer][start.Clip];
    }

    /// <summary>Keeps a voice it started in its slot's row; a row still held there belonged to a voice that ended, and is let go first.</summary>
    private void Hold(VoiceHandle voice, ClipPatternSource? source)
    {
        int slot = voice.Slot;
        if (!_voices[slot].IsNone)
        {
            LetGo(slot);
        }

        _voices[slot] = voice;
        _sources[slot] = source;
        _voiceCount++;
    }

    /// <summary>A voice it started ended: its loop's reader goes back to the pool, as the mixer no longer reads it.</summary>
    private void LetGo(int slot)
    {
        _voices[slot] = VoiceHandle.None;
        _voiceCount--;
        ClipPatternSource? source = _sources[slot];
        if (source is not null)
        {
            _sources[slot] = null;
            _pool.Add(source);
        }
    }

    private void ReleaseFinished()
    {
        if (_voiceCount == 0)
        {
            return;
        }

        ReadOnlySpan<VoiceHandle> finished = _sound.Finished;
        for (int i = 0; i < finished.Length; i++)
        {
            VoiceHandle voice = finished[i];
            if (!voice.IsNone && _voices[voice.Slot] == voice)
            {
                LetGo(voice.Slot);
            }
        }
    }

    private ClipPatternSource TakeSource()
    {
        int last = _pool.Count - 1;
        if (last < 0)
        {
            return new ClipPatternSource();
        }

        ClipPatternSource source = _pool[last];
        _pool.RemoveAt(last);
        return source;
    }

    private static double NextWait(MusicLayer layer, ref SeededRandom random)
    {
        float longest = MathF.Max(layer.EveryMin, layer.EveryMax);
        return layer.EveryMin + (random.NextDouble() * (longest - layer.EveryMin));
    }

    /// <summary>
    /// Whether the music heard lies in one of a scatter layer's regions (its clips, whose sounds it never plays): their bars, or
    /// without a tempo their hours of the day (bar 1 is midnight), a region past midnight going on into the next day.
    /// </summary>
    private bool IsInRegion(MusicSequencer sequencer, MusicLayer layer)
    {
        double at = _clock.Hour;
        double period = HoursInDay;
        if (sequencer.HasGrid)
        {
            BarPosition position = sequencer.GetPosition(_sound.Position);
            at = position.Bars;
            period = double.PositiveInfinity;
        }

        for (int i = 0; i < layer.Clips.Count; i++)
        {
            MusicClip clip = layer.Clips[i];
            double start = clip.Bar - 1;
            double end = start + clip.Bars;
            bool inside = at >= start && at < end;
            bool nextDay = at + period >= start && at + period < end;
            if (inside || nextDay)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Throws the sounds of the scatter layers wanted around the ears, each after a wait, in the layer's order.</summary>
    private void Scatter(Playing playing, in RuleContext context)
    {
        List<MusicLayer> layers = playing.Arrangement.Layers;
        for (int index = 0; index < layers.Count; index++)
        {
            MusicLayer layer = layers[index];
            ref ScatterState scatter = ref playing.Scatters[index];
            bool wanted = layer.IsScattering && IsInRegion(playing.Sequencer, layer) && IsWanted(layer, in context);
            if (!wanted)
            {
                scatter.Active = false;
                continue;
            }

            if (!scatter.Active)
            {
                ulong seed = (ulong)(uint)layer.ScatterSeed;
                if (layer.ScatterSeed == 0)
                {
                    seed = _random.NextUInt64();
                }

                scatter.Random = new SeededRandom(seed);
                scatter.Picker = new MusicScatterPicker(layer.ScatterOrder, layer.ScatterSounds.Count);
                scatter.Next = _seconds + NextWait(layer, ref scatter.Random);
                scatter.Active = true;
            }

            if (_seconds < scatter.Next)
            {
                continue;
            }

            scatter.Next = _seconds + NextWait(layer, ref scatter.Random);
            int pick = scatter.Picker.Next(ref scatter.Random);
            int last = layer.ScatterSounds.Count - 1;
            SoundDefinition? sound = _sounds.FindSound(layer.ScatterSounds[Math.Min(pick, last)]);
            double angle = scatter.Random.NextDouble() * Math.Tau;
            float farthest = MathF.Max(layer.NearDistance, layer.FarDistance);
            float distance = layer.NearDistance + (scatter.Random.NextSingle() * (farthest - layer.NearDistance));
            if (sound is null)
            {
                continue;
            }

            float x = (float)Math.Cos(angle) * distance;
            float z = (float)Math.Sin(angle) * distance;
            Vector3 point = _audio.ListenerPosition + new Vector3(x, 0, z);
            _audio.Play(sound, point);
        }
    }

    /// <summary>A tag asked now and when it was first asked, counted.</summary>
    private readonly struct Asked
    {
        public readonly Tag Tag;
        public readonly long Order;

        public Asked(Tag tag, long order)
        {
            Tag = tag;
            Order = order;
        }
    }

    /// <summary>A clip stretched by a ratio.</summary>
    private readonly struct StretchKey : IEquatable<StretchKey>
    {
        public readonly SoundClip Clip;
        public readonly double Ratio;

        public StretchKey(SoundClip clip, double ratio)
        {
            Clip = clip;
            Ratio = ratio;
        }

        public bool Equals(StretchKey other)
        {
            return ReferenceEquals(Clip, other.Clip) && Ratio == other.Ratio;
        }

        public override bool Equals(object? obj)
        {
            return obj is StretchKey && Equals((StretchKey)obj);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Clip), Ratio);
        }
    }

    /// <summary>A voice a sequencer started: the sequencer's id for it, the Engine's voice, and when it ends (a loop never does by itself).</summary>
    private readonly struct PlayedVoice
    {
        public readonly int Id;
        public readonly VoiceHandle Voice;
        public readonly long End;
        public readonly int Layer;
        public readonly int Shot;
        public readonly float Gain;

        public PlayedVoice(int id, VoiceHandle voice, long end, int layer, int shot, float gain)
        {
            Id = id;
            Voice = voice;
            End = end;
            Layer = layer;
            Shot = shot;
            Gain = gain;
        }
    }

    /// <summary>A scatter layer's random, the picker of its next sound and when it throws it, while it is wanted.</summary>
    private struct ScatterState
    {
        public bool Active;
        public SeededRandom Random;
        public MusicScatterPicker Picker;
        public double Next;
    }

    /// <summary>An arrangement on a bus's stack: its sequencer, its loaded sounds, the voices it started, and where it was held.</summary>
    private sealed class Playing
    {
        public readonly MusicArrangement Arrangement;
        public readonly MusicSequencer Sequencer;
        public readonly MusicLengths Lengths;
        public readonly SoundClip?[][] Clips;
        public readonly SoundClip?[][] Fills;
        public readonly SoundClip?[] Shots;
        public readonly List<PlayedVoice> Voices = new List<PlayedVoice>(Room * 2);
        public readonly ScatterState[] Scatters;

        /// <summary>The voices asked for that found every one taken.</summary>
        public readonly List<MusicVoiceStart> Refused = new List<MusicVoiceStart>();

        /// <summary>The cue set over the asks, or -1.</summary>
        public int PickedCue = -1;

        /// <summary>The cue the sequencer was last told; -2 before it was.</summary>
        public int ChosenCue = -2;
        public bool Held;

        /// <summary>The bar of the arrangement it was held at, counted from 1, to continue from.</summary>
        public double HeldBar = 1;
        public int HeldLayers;

        /// <summary>The bar a restored arrangement started from.</summary>
        public double StartBar = 1;

        /// <summary>The tool's mute, solo and scales last applied to its voices.</summary>
        public int Shape;

        public Playing(MusicArrangement arrangement, MusicSequencer sequencer, MusicLengths lengths)
        {
            Arrangement = arrangement;
            Sequencer = sequencer;
            Lengths = lengths;
            int layers = arrangement.Layers.Count;
            Clips = new SoundClip?[layers][];
            Fills = new SoundClip?[layers][];
            for (int i = 0; i < layers; i++)
            {
                Clips[i] = new SoundClip?[lengths.Clips[i].Length];
                Fills[i] = new SoundClip?[lengths.Fills[i].Length];
            }

            Shots = new SoundClip?[lengths.Shots.Length];
            Scatters = new ScatterState[layers];
        }

        public void ForgetRefused(int id)
        {
            for (int i = Refused.Count - 1; i >= 0; i--)
            {
                if (Refused[i].Id == id)
                {
                    Refused.RemoveAt(i);
                }
            }
        }

        public int FindVoice(int id)
        {
            for (int i = 0; i < Voices.Count; i++)
            {
                if (Voices[i].Id == id)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
