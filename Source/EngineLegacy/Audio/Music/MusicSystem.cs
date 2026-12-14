using System.Numerics;

using Arch.Core;
using Arch.System;

using FlickerVoid.EngineLegacy.Audio.Mixing;
using FlickerVoid.EngineLegacy.Audio.Sounds;
using FlickerVoid.EngineLegacy.Cameras.Triggers;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Data;
using FlickerVoid.EngineLegacy.Runtime.Entities;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging;

namespace FlickerVoid.EngineLegacy.Audio.Music;

/// <summary>
/// Plays <c>music</c> data assets (a frame system and the <see cref="IMusicPlayer"/> service). Each bus has a stack of
/// arrangements, the top one heard, each decided by its own <see cref="MusicSequencer"/>. Each frame the system gathers the tags
/// asked for (by the <see cref="MusicArea"/>s someone stands in and by scripts), tells the top sequencers which cue is wanted (the
/// most recently asked) and which layers (asked, passing their conditions), fires the shots of tags newly asked, sends what the
/// sequencers decided to the mixer with each layer's gain, mute and solo on it, raises their events on <c>Game.Events</c>, and
/// throws the scatter layers' sounds around the listener. An arrangement pushed over another holds it at the bar it reached, and
/// it continues from there. Saves keep the arrangements, their bars and the tags scripts asked for.
/// </summary>
public sealed partial class MusicSystem : BaseSystem<World, GameTime>, IMusicPlayer
{
    /// <summary>How far ahead of the mixer a game schedules anything, so the command is there before its frame.</summary>
    public const int LookaheadFrames = 1024;

    /// <summary>The frames a stopped clip fades over at least, so it ends without a click.</summary>
    public const int DeclickFrames = 240;

    private const double HoursInDay = 24;

    private static readonly QueryDescription Areas = new QueryDescription().WithAll<MusicArea, TriggerArea>();
    private static readonly QueryDescription Activators = new QueryDescription().WithAll<TriggerActivator>();
    private static readonly QueryDescription Listeners = new QueryDescription().WithAll<AudioListener>();
    private static readonly QueryDescription Scenes = new QueryDescription().WithAll<SceneMusic>();
    private static readonly AudioBusType[] ShotBuses = [AudioBusType.Music, AudioBusType.Ambience];

    private readonly Game _game;
    private readonly AudioSystem _audio;
    private readonly ILogger _logger;
    private readonly Dictionary<(SoundClip, double), SoundClip> _stretched = [];
    private readonly Random _random;
    private readonly Dictionary<AudioBusType, List<Playing>> _stacks = [];
    private readonly Dictionary<Tag, int> _requests = [];
    private readonly Dictionary<Tag, long> _asked = [];
    private readonly HashSet<Tag> _askedNow = [];
    private readonly List<Tag> _newlyAsked = [];
    private readonly HashSet<string> _warned = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Entity> _activators = [];
    private readonly HashSet<string> _muted = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _soloed = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, float> _scales = new(StringComparer.OrdinalIgnoreCase);
    private readonly MusicSequence _output = new();
    private long _askCount;
    private double _now;
    private bool _sceneLeft;

    public MusicSystem(Game game, AudioSystem audio, Random? random = null)
        : base(game.World)
    {
        _game = game;
        _audio = audio;
        _logger = game.LoggerFactory.CreateLogger<MusicSystem>();
        _random = random ?? new Random();
        game.Lifecycle.OnActivate<SceneMusic>(EnterScene);
        game.Lifecycle.OnDeactivate<SceneMusic>(LeaveScene);
        game.SaveStates.AddGlobal<MusicSaveState>("music", Save, Restore);
    }

    /// <summary>
    /// The frames ahead of the mixer anything is scheduled: more than the longest the program may stall between two updates plus
    /// the device's buffer, or a late command starts its sound cut short.
    /// </summary>
    public int Lookahead { get; set; } = LookaheadFrames;

    /// <summary>Whether the layers' <c>when</c> conditions are taken as true, as an editor auditioning an arrangement wants them.</summary>
    public bool IgnoreConditions { get; set; }

    private Mixer Mixer => _audio.Mixer;

    private long Horizon => Mixer.Position + Lookahead;

    public void Play(string music)
    {
        MusicArrangement? arrangement = FindArrangement(music);
        if (arrangement is null)
        {
            return;
        }

        List<Playing> stack = GetStackState(arrangement.Bus);
        if (stack.Count > 0 && IsNamed(stack[0], music))
        {
            return;
        }

        Playing playing = CreatePlaying(music, arrangement);
        if (stack.Count == 0)
        {
            Begin(playing, Horizon);
            stack.Add(playing);
        }
        else if (stack.Count == 1)
        {
            long at = stack[0].Sequencer.NextLine(Horizon, MusicQuantize.Bar);
            Halt(stack[0], at);
            Begin(playing, at);
            stack[0] = playing;
        }
        else
        {
            playing.Held = true;
            stack[0] = playing;
        }
    }

    public void Stop(AudioBusType bus = AudioBusType.Music)
    {
        List<Playing> stack = GetStackState(bus);
        if (stack.Count == 0)
        {
            return;
        }

        Playing top = stack[^1];
        long at = top.Sequencer.NextLine(Horizon, MusicQuantize.Bar);
        Halt(top, at);
        stack.Clear();
    }

    public void Push(string music)
    {
        MusicArrangement? arrangement = FindArrangement(music);
        if (arrangement is null)
        {
            return;
        }

        List<Playing> stack = GetStackState(arrangement.Bus);
        if (arrangement.TempoFromBelow && stack.Count > 0)
        {
            arrangement = arrangement.WithGridOf(stack[^1].Sequencer.Arrangement);
        }

        Playing playing = CreatePlaying(music, arrangement);
        long start = Horizon;
        bool fills = false;
        if (stack.Count > 0)
        {
            Playing top = stack[^1];
            UpdateWants(playing, MakeContext());
            long lead = playing.Sequencer.GetFillInFrames();
            start = top.Sequencer.NextLine(Horizon + lead, MusicQuantize.Bar);
            top.HeldLayers = CountLayersOn(top);
            top.HeldBar = Halt(top, start);
            top.Held = true;
            fills = true;
        }

        Begin(playing, start, double.NaN, fills);
        stack.Add(playing);
    }

    public void Pop(AudioBusType bus = AudioBusType.Music)
    {
        List<Playing> stack = GetStackState(bus);
        if (stack.Count < 2)
        {
            Stop(bus);
            return;
        }

        Playing top = stack[^1];
        Playing below = stack[^2];
        long resume = top.Sequencer.NextLine(Horizon, MusicQuantize.Bar);
        Halt(top, resume, fillOuts: true);
        below.Held = false;
        Begin(below, resume, below.HeldBar);
        stack.RemoveAt(stack.Count - 1);
    }

    public void Ask(Tag tag)
    {
        _requests.TryGetValue(tag, out int count);
        _requests[tag] = count + 1;
    }

    public void Release(Tag tag)
    {
        if (!_requests.TryGetValue(tag, out int count))
        {
            return;
        }

        if (count <= 1)
        {
            _requests.Remove(tag);
        }
        else
        {
            _requests[tag] = count - 1;
        }
    }

    public void PlayShot(string shot)
    {
        foreach (AudioBusType bus in ShotBuses)
        {
            List<Playing> stack = GetStackState(bus);
            if (stack.Count == 0)
            {
                continue;
            }

            Playing top = stack[^1];
            int index = top.Sequencer.Arrangement.Shots.FindIndex(each => string.Equals(each.Name, shot, StringComparison.OrdinalIgnoreCase));
            if (index >= 0)
            {
                top.Sequencer.Hour = _game.Clock.Hour;
                top.Sequencer.FireShot(index, _output);
                Apply(top);
                return;
            }
        }
    }

    public string? GetCurrent(AudioBusType bus = AudioBusType.Music)
    {
        List<Playing> stack = GetStackState(bus);
        return stack.Count == 0 ? null : stack[^1].Name;
    }

    public string? GetCue(AudioBusType bus = AudioBusType.Music)
    {
        List<Playing> stack = GetStackState(bus);
        return stack.Count == 0 ? null : stack[^1].Sequencer.GetCue(Mixer.Position);
    }

    public string? GetQueuedCue(AudioBusType bus = AudioBusType.Music)
    {
        List<Playing> stack = GetStackState(bus);
        return stack.Count == 0 ? null : stack[^1].Sequencer.GetQueuedCue();
    }

    /// <summary>Plays a cue of the arrangement heard on a bus whatever is asked, as an editor's trigger does; null gives the choice back to the asks.</summary>
    public void PickCue(string? cue, AudioBusType bus = AudioBusType.Music)
    {
        List<Playing> stack = GetStackState(bus);
        if (stack.Count == 0)
        {
            return;
        }

        Playing top = stack[^1];
        int index = -1;
        if (cue is not null)
        {
            index = top.Sequencer.Arrangement.Cues.FindIndex(each => string.Equals(each.Name, cue, StringComparison.OrdinalIgnoreCase));
        }

        top.PickedCue = index >= 0 ? index : null;
        UpdateWants(top, MakeContext());
    }

    /// <summary>The bars heard before a change already scheduled on a bus leaves its cue, or NaN when none is.</summary>
    public double GetBarsToChange(AudioBusType bus = AudioBusType.Music)
    {
        List<Playing> stack = GetStackState(bus);
        if (stack.Count == 0)
        {
            return double.NaN;
        }

        MusicSequencer sequencer = stack[^1].Sequencer;
        long exit = sequencer.GetQueuedExit();
        if (exit < 0 || sequencer.BarFrames <= 0)
        {
            return double.NaN;
        }

        return Math.Max(0, exit - Mixer.Position) / sequencer.BarFrames;
    }

    /// <summary>The arrangements of a bus's stack, the one heard first.</summary>
    public IReadOnlyList<MusicStackEntry> GetStack(AudioBusType bus)
    {
        List<Playing> stack = GetStackState(bus);
        List<MusicStackEntry> entries = [];
        for (int index = stack.Count - 1; index >= 0; index--)
        {
            Playing playing = stack[index];
            if (playing.Held)
            {
                entries.Add(new MusicStackEntry(playing.Name, true, playing.HeldBar, playing.HeldLayers));
                continue;
            }

            MusicPosition position = playing.Sequencer.GetPosition(Mixer.Position);
            entries.Add(new MusicStackEntry(playing.Name, false, position.Bars + 1, CountLayersOn(playing)));
        }

        return entries;
    }

    public MusicPosition GetPosition(AudioBusType bus = AudioBusType.Music)
    {
        List<Playing> stack = GetStackState(bus);
        return stack.Count == 0 ? new MusicPosition(1, 1, 0) : stack[^1].Sequencer.GetPosition(Mixer.Position);
    }

    public bool IsLayerOn(string layer, AudioBusType bus = AudioBusType.Music)
    {
        List<Playing> stack = GetStackState(bus);
        if (stack.Count == 0)
        {
            return false;
        }

        MusicSequencer sequencer = stack[^1].Sequencer;
        int index = FindLayer(sequencer, layer);
        return index >= 0 && sequencer.IsLayerOn(index);
    }

    /// <summary>The mixer frame a bar of the arrangement heard on a bus is reached on this pass, counted from 1 with fractions; -1 without one or a tempo.</summary>
    public long GetFrameOfBar(double bar, AudioBusType bus = AudioBusType.Music)
    {
        List<Playing> stack = GetStackState(bus);
        return stack.Count == 0 ? -1 : stack[^1].Sequencer.GetFrameOfBar(bar, Mixer.Position);
    }

    /// <summary>
    /// Plays an arrangement held in memory, as an editor holds it while it is edited, in place of its bus's music and from a bar, at
    /// once and without fills; the cue there stays wanted until something asks for another.
    /// </summary>
    public void Preview(string name, MusicArrangement arrangement, double bar = 1)
    {
        StopNow(arrangement.Bus);
        Playing playing = CreatePlaying(name, arrangement);
        UpdateWants(playing, MakeContext());
        playing.Sequencer.Seek(Horizon, bar, _output);
        Apply(playing);
        GetStackState(arrangement.Bus).Add(playing);
    }

    public void Seek(double bar, AudioBusType bus = AudioBusType.Music)
    {
        List<Playing> stack = GetStackState(bus);
        if (stack.Count == 0)
        {
            return;
        }

        Playing top = stack[^1];
        top.Sequencer.Seek(Horizon, bar, _output);
        Apply(top);
    }

    public void StopNow(AudioBusType bus = AudioBusType.Music)
    {
        List<Playing> stack = GetStackState(bus);
        foreach (Playing playing in stack)
        {
            playing.Sequencer.Stop(Mixer.Position, _output, now: true);
            Apply(playing);
        }

        stack.Clear();
    }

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
    }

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
    }

    public void SetLayerGain(string layer, float gain)
    {
        _scales[layer] = Math.Max(0, gain);
    }

    /// <summary>The peak a shot layer of the arrangement playing on a bus reached since last asked.</summary>
    public float TakeShotLevel(string shot, AudioBusType bus = AudioBusType.Music)
    {
        List<Playing> stack = GetStackState(bus);
        if (stack.Count == 0)
        {
            return 0;
        }

        Playing top = stack[^1];
        int index = top.Sequencer.Arrangement.Shots.FindIndex(each => string.Equals(each.Name, shot, StringComparison.OrdinalIgnoreCase));
        float peak = 0;
        foreach (PlayedVoice voice in top.Voices.Values)
        {
            if (index >= 0 && voice.Layer < 0 && voice.Shot == index)
            {
                float level = Mixer.TakeVoicePeak(voice.Voice);
                peak = MathF.Max(peak, level);
            }
        }

        return peak;
    }

    public float TakeLayerLevel(string layer, AudioBusType bus = AudioBusType.Music)
    {
        List<Playing> stack = GetStackState(bus);
        if (stack.Count == 0)
        {
            return 0;
        }

        Playing top = stack[^1];
        int index = FindLayer(top.Sequencer, layer);
        float peak = 0;
        foreach (PlayedVoice voice in top.Voices.Values)
        {
            if (index >= 0 && voice.Layer == index)
            {
                float level = Mixer.TakeVoicePeak(voice.Voice);
                peak = MathF.Max(peak, level);
            }
        }

        return peak;
    }

    public override void Update(in GameTime t)
    {
        if (!_game.IsPaused)
        {
            _now += t.Elapsed.TotalSeconds;
        }

        if (_sceneLeft)
        {
            _sceneLeft = false;
            StopWithoutScene();
        }

        FindAsked();
        ConditionContext context = MakeContext();
        long position = Mixer.Position;
        foreach ((AudioBusType bus, List<Playing> stack) in _stacks)
        {
            if (stack.Count == 0 || stack[^1].Held)
            {
                continue;
            }

            Playing top = stack[^1];
            top.Sequencer.Hour = _game.Clock.Hour;
            UpdateWants(top, context);
            FireAskedShots(top);
            top.Sequencer.Advance(position, Horizon, _output);
            if (bus != AudioBusType.Music)
            {
                _output.Beat = null;
            }

            Apply(top);
            ApplyGains(top);
            if (!_game.IsPaused)
            {
                Scatter(top, context);
            }
        }

        _newlyAsked.Clear();
    }

    private static bool IsNamed(Playing playing, string music) => string.Equals(playing.Name, music, StringComparison.OrdinalIgnoreCase);

    private static int FindLayer(MusicSequencer sequencer, string layer)
    {
        for (int index = 0; index < sequencer.Layers.Count; index++)
        {
            if (string.Equals(sequencer.Layers[index].Name, layer, StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return -1;
    }

    private static long ClipFrames(SoundClip clip)
    {
        double frames = clip.Frames * (double)AudioFormat.SampleRate / clip.SampleRate;
        return (long)Math.Round(frames);
    }

    private static int CountLayersOn(Playing playing)
    {
        int count = 0;
        for (int layer = 0; layer < playing.Sequencer.Layers.Count; layer++)
        {
            if (playing.Sequencer.IsLayerOn(layer))
            {
                count++;
            }
        }

        return count;
    }

    private static AudioBusType BusOf(MusicSequencer sequencer, int layer, int shot)
    {
        MusicArrangement arrangement = sequencer.Arrangement;
        if (layer >= 0)
        {
            return sequencer.Layers[layer].Bus ?? arrangement.Bus;
        }

        if (shot >= 0)
        {
            return arrangement.Shots[shot].Bus ?? arrangement.Bus;
        }

        return arrangement.Bus;
    }

    private static float ShotGain(MusicArrangement arrangement, int shot) => shot >= 0 ? arrangement.Gain * arrangement.Shots[shot].Gain : arrangement.Gain;

    private List<Playing> GetStackState(AudioBusType bus)
    {
        if (!_stacks.TryGetValue(bus, out List<Playing>? stack))
        {
            stack = [];
            _stacks[bus] = stack;
        }

        return stack;
    }

    private Playing CreatePlaying(string name, MusicArrangement arrangement)
    {
        Playing playing = new(name, arrangement.Layers.Count);
        playing.Sequencer = new MusicSequencer(name, arrangement, (layer, sound) => SoundFrames(playing, layer, sound), DeclickFrames);
        return playing;
    }

    /// <summary>Starts an arrangement's sequencer on a frame, from a bar or its start, with the layers and cue wanted now.</summary>
    private void Begin(Playing playing, long frame, double bar = double.NaN, bool fillIns = false)
    {
        FindAsked();
        UpdateWants(playing, MakeContext());
        playing.Sequencer.Start(frame, _output, bar, fillIns);
        Apply(playing);
    }

    private double Halt(Playing playing, long frame, bool fillOuts = false)
    {
        double bar = playing.Sequencer.Stop(frame, _output, fillOuts);
        Apply(playing);
        return bar;
    }

    private long SoundFrames(Playing playing, int layer, string sound)
    {
        SoundClip? clip = LoadClip(playing, layer, sound);
        return clip is null ? 0 : ClipFrames(clip);
    }

    /// <summary>The clip of a layer's sound (or a shot's, layer -1), stretched to the arrangement's tempo from the layer's own, and kept.</summary>
    private SoundClip? LoadClip(Playing playing, int layer, string sound)
    {
        if (playing.Clips.TryGetValue((layer, sound), out SoundClip? kept))
        {
            return kept;
        }

        SoundClip? clip = LoadSound(sound);
        MusicArrangement arrangement = playing.Sequencer.Arrangement;
        float tempo = layer >= 0 ? playing.Sequencer.Layers[layer].Tempo : 0;
        if (clip is not null && tempo > 0 && arrangement.Tempo > 0 && Math.Abs(tempo - arrangement.Tempo) >= 0.01f)
        {
            double ratio = tempo / arrangement.Tempo;
            if (!_stretched.TryGetValue((clip, ratio), out SoundClip? stretched))
            {
                stretched = TimeStretch.Stretch(clip, ratio);
                _stretched[(clip, ratio)] = stretched;
            }

            clip = stretched;
        }

        playing.Clips[(layer, sound)] = clip;
        return clip;
    }

    /// <summary>A sound file's clip, or the first file's of a <c>sound</c> data asset.</summary>
    private SoundClip? LoadSound(string sound)
    {
        if (sound.Length == 0)
        {
            return null;
        }

        string extension = Path.GetExtension(sound);
        bool asset = extension.Equals(SoundDefinition.Extension, StringComparison.OrdinalIgnoreCase) || extension.Equals(".fvdata", StringComparison.OrdinalIgnoreCase);
        if (!asset)
        {
            return _audio.LoadClip(sound);
        }

        DataAssets? data = _game.Services.GetService<DataAssets>();
        try
        {
            SoundDefinition? definition = data?.Load<SoundDefinition>(sound);
            if (definition is null || definition.Files.Count == 0)
            {
                return null;
            }

            return _audio.LoadClip(definition.Files[0]);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or System.Text.Json.JsonException)
        {
            WarnOnce(sound, exception.Message);
            return null;
        }
    }

    private MusicArrangement? FindArrangement(string music)
    {
        if (string.IsNullOrEmpty(music))
        {
            return null;
        }

        DataAssets? data = _game.Services.GetService<DataAssets>();
        if (data is null)
        {
            WarnOnce(music, "the game has no data assets service to read it from.");
            return null;
        }

        try
        {
            return data.Load<MusicArrangement>(music);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or System.Text.Json.JsonException)
        {
            WarnOnce(music, exception.Message);
            return null;
        }
    }

    private void WarnOnce(string path, string problem)
    {
        if (_warned.Add(path))
        {
            LogMusicProblem(path, problem);
        }
    }

    /// <summary>Gathers the tags asked for now, by scripts and by the music areas an activator stands in, numbering each newly asked one after the rest (and keeping it for the shots it fires until the next update ends).</summary>
    private void FindAsked()
    {
        _askedNow.Clear();
        _askedNow.UnionWith(_requests.Keys);
        TriggerAreaSystem? triggers = _game.Services.GetService<TriggerAreaSystem>();
        if (triggers is not null)
        {
            _activators.Clear();
            World.Query(in Activators, (Entity entity) => _activators.Add(entity));
            World.Query(in Areas, (Entity entity, ref MusicArea area) =>
            {
                foreach (Entity activator in _activators)
                {
                    if (triggers.IsInside(entity, activator))
                    {
                        _askedNow.UnionWith(area.Asks);
                        return;
                    }
                }
            });
        }

        List<Tag> gone = _asked.Keys.Where(tag => !_askedNow.Contains(tag)).ToList();
        foreach (Tag tag in gone)
        {
            _asked.Remove(tag);
        }

        foreach (Tag tag in _askedNow)
        {
            if (!_asked.ContainsKey(tag))
            {
                _askCount++;
                _asked[tag] = _askCount;
                _newlyAsked.Add(tag);
            }
        }
    }

    /// <summary>A context for the layers' conditions, with the listener as who acts.</summary>
    private ConditionContext MakeContext()
    {
        Entity listener = Entity.Null;
        World.Query(in Listeners, (Entity entity) =>
        {
            if (listener == Entity.Null)
            {
                listener = entity;
            }
        });
        WorldEntityView? view = listener == Entity.Null ? null : new WorldEntityView(World, listener);
        return new ConditionContext(_game.Facts) { Instigator = view, Services = _game.Services };
    }

    /// <summary>Tells a sequencer which of its layers are wanted and which cue: the one asked for most recently, or its first.</summary>
    private void UpdateWants(Playing playing, ConditionContext context)
    {
        MusicArrangement arrangement = playing.Sequencer.Arrangement;
        IReadOnlyList<MusicLayer> layers = playing.Sequencer.Layers;
        for (int layer = 0; layer < layers.Count; layer++)
        {
            bool wanted = IsWanted(layers[layer], context);
            playing.Sequencer.SetLayerWanted(layer, wanted);
        }

        int cue = -1;
        long latest = -1;
        foreach ((Tag tag, long order) in _asked)
        {
            for (int index = 0; index < arrangement.Cues.Count; index++)
            {
                if (order > latest && arrangement.Cues[index].IsAskedBy(tag))
                {
                    cue = index;
                    latest = order;
                }
            }
        }

        if (playing.PickedCue is { } picked)
        {
            cue = picked;
        }

        if (cue != playing.ChosenCue)
        {
            playing.ChosenCue = cue;
            playing.Sequencer.Want(cue);
        }
    }

    private bool IsWanted(MusicLayer layer, ConditionContext context)
    {
        bool asked = !layer.IsRequested;
        foreach (Tag tag in _asked.Keys)
        {
            asked |= layer.IsAskedBy(tag);
        }

        if (!asked)
        {
            return false;
        }

        return IgnoreConditions || layer.When.IsEmpty || layer.When.Evaluate(context);
    }

    private void FireAskedShots(Playing playing)
    {
        List<MusicShot> shots = playing.Sequencer.Arrangement.Shots;
        foreach (Tag tag in _newlyAsked)
        {
            for (int index = 0; index < shots.Count; index++)
            {
                if (shots[index].Triggers.Any(trigger => tag.MatchesTag(trigger)))
                {
                    playing.Sequencer.FireShot(index, _output);
                }
            }
        }
    }

    /// <summary>Sends what a sequencer decided to the mixer and its events to the game, and clears it.</summary>
    private void Apply(Playing playing)
    {
        MusicArrangement arrangement = playing.Sequencer.Arrangement;
        foreach (MusicVoiceStart start in _output.Starts)
        {
            SoundClip? clip = LoadClip(playing, start.Layer, start.Sound);
            if (clip is null)
            {
                continue;
            }

            ISoundSource source = start.Pattern is { } pattern ? new ClipPatternSource(clip, pattern, DeclickFrames) : new SoundClipSource(clip);
            float gain = start.Layer >= 0 ? LayerGain(playing.Sequencer, start.Layer) : ShotGain(arrangement, start.Shot);
            AudioBusType bus = BusOf(playing.Sequencer, start.Layer, start.Shot);
            int voice = _audio.TakeVoiceId();
            long end = start.Pattern is null ? start.Frame + ClipFrames(clip) : long.MaxValue;
            playing.Voices[start.Id] = new PlayedVoice(voice, start.Layer, end, start.Shot) { Gain = gain };
            MixerCommand play = MixerCommand.PlayOnGrid(voice, source, bus, gain, start.Frame, start.FadeIn);
            Mixer.Send(in play);
        }

        foreach (MusicVoiceStop stop in _output.Stops)
        {
            if (playing.Voices.Remove(stop.Id, out PlayedVoice? voice))
            {
                MixerCommand command = MixerCommand.StopAt(voice.Voice, stop.Frame, stop.Fade);
                Mixer.Send(in command);
            }
        }

        foreach (MusicCueEvent cue in _output.Cues)
        {
            _game.Events.Send(cue);
        }

        foreach (MusicMarkerEvent marker in _output.Markers)
        {
            _game.Events.Send(marker);
        }

        foreach (MusicShotEvent shot in _output.Shots)
        {
            _game.Events.Send(shot);
        }

        if (_output.Beat is { } beat)
        {
            _game.Events.Send(beat);
        }

        _output.Clear();
        long position = Mixer.Position;
        List<int> ended = playing.Voices.Where(pair => pair.Value.End < position).Select(pair => pair.Key).ToList();
        foreach (int id in ended)
        {
            playing.Voices.Remove(id);
        }
    }

    /// <summary>A layer's gain with its arrangement's, scaled and with mute and solo on it.</summary>
    private float LayerGain(MusicSequencer sequencer, int layer)
    {
        MusicLayer settings = sequencer.Layers[layer];
        string name = settings.Name;
        if (_muted.Contains(name) || (_soloed.Count > 0 && !_soloed.Contains(name)))
        {
            return 0;
        }

        float scale = _scales.TryGetValue(name, out float own) ? own : 1;
        return sequencer.Arrangement.Gain * settings.Gain * scale;
    }

    private void ApplyGains(Playing playing)
    {
        foreach (PlayedVoice voice in playing.Voices.Values)
        {
            if (voice.Layer < 0)
            {
                continue;
            }

            float gain = LayerGain(playing.Sequencer, voice.Layer);
            if (MathF.Abs(gain - voice.Gain) < 0.0001f)
            {
                continue;
            }

            voice.Gain = gain;
            MixerCommand set = MixerCommand.SetVoice(voice.Voice, gain, gain);
            Mixer.Send(in set);
        }
    }

    private static double NextWait(MusicLayer layer, Random random)
    {
        float longest = Math.Max(layer.EveryMin, layer.EveryMax);
        return layer.EveryMin + (random.NextDouble() * (longest - layer.EveryMin));
    }

    /// <summary>
    /// Whether the music heard lies in one of a scatter layer's regions (its clips, whose sounds it never plays): their bars, or
    /// without a tempo their hours of the day (bar 1 is midnight), a region past midnight going on into the next day.
    /// </summary>
    private bool IsInRegion(MusicSequencer sequencer, MusicLayer layer)
    {
        double at = _game.Clock.Hour;
        double period = HoursInDay;
        if (sequencer.HasGrid)
        {
            MusicPosition position = sequencer.GetPosition(Mixer.Position);
            at = position.Bars;
            period = double.PositiveInfinity;
        }

        foreach (MusicClip clip in layer.Clips)
        {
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

    /// <summary>Throws the sounds of the scatter layers wanted around the listener, each after a wait, in the layer's order.</summary>
    private void Scatter(Playing playing, ConditionContext context)
    {
        IReadOnlyList<MusicLayer> layers = playing.Sequencer.Layers;
        for (int index = 0; index < layers.Count; index++)
        {
            MusicLayer layer = layers[index];
            bool wanted = layer.IsScattering && IsInRegion(playing.Sequencer, layer) && IsWanted(layer, context);
            if (!wanted)
            {
                playing.Scatters[index] = null;
                continue;
            }

            if (playing.Scatters[index] is not { } scatter)
            {
                int seed = layer.ScatterSeed != 0 ? layer.ScatterSeed : _random.Next();
                Random random = new(seed);
                MusicScatterPicker picker = new(layer.ScatterOrder, layer.ScatterSounds.Count, random);
                scatter = new ScatterState(random, picker) { Next = _now + NextWait(layer, random) };
                playing.Scatters[index] = scatter;
            }

            if (_now < scatter.Next)
            {
                continue;
            }

            scatter.Next = _now + NextWait(layer, scatter.Random);
            int pick = scatter.Picker.Next();
            int last = layer.ScatterSounds.Count - 1;
            string sound = layer.ScatterSounds[Math.Min(pick, last)];
            double angle = scatter.Random.NextDouble() * Math.Tau;
            float farthest = Math.Max(layer.NearDistance, layer.FarDistance);
            float distance = layer.NearDistance + (scatter.Random.NextSingle() * (farthest - layer.NearDistance));
            (double sin, double cos) = Math.SinCos(angle);
            Vector3 away = new((float)cos * distance, 0, (float)sin * distance);
            _audio.Play(sound, _audio.Listener + away);
        }
    }

    private void EnterScene(Entity entity, ref SceneMusic scene)
    {
        Play(scene.Music);
        Play(scene.Ambience);
    }

    private void LeaveScene(Entity entity, ref SceneMusic scene)
    {
        _sceneLeft = true;
    }

    /// <summary>Stops the music and the ambience when the scene that played them is gone and no other took its place.</summary>
    private void StopWithoutScene()
    {
        int scenes = World.CountEntities(in Scenes);
        if (scenes == 0)
        {
            Stop(AudioBusType.Music);
            Stop(AudioBusType.Ambience);
        }
    }

    private MusicSaveState? Save()
    {
        MusicSaveState state = new();
        state.Asks.AddRange(_requests.Keys.Select(tag => tag.Name));
        foreach ((AudioBusType bus, List<Playing> stack) in _stacks)
        {
            foreach (Playing playing in stack)
            {
                double bar = playing.Held ? Math.Floor(playing.HeldBar) : playing.Sequencer.GetSaveBar(Mixer.Position);
                state.Arrangements.Add(new SavedArrangement { Arrangement = playing.Name, Bus = bus, Bar = bar });
            }
        }

        return state.Arrangements.Count == 0 && state.Asks.Count == 0 ? null : state;
    }

    /// <summary>Puts a save's arrangements back, each bus's lower ones held and its top continuing from the bar it had reached.</summary>
    private void Restore(MusicSaveState state)
    {
        foreach (AudioBusType bus in _stacks.Keys.ToList())
        {
            StopNow(bus);
        }

        _requests.Clear();
        foreach (string tag in state.Asks)
        {
            _requests[new Tag(tag)] = 1;
        }

        FindAsked();
        long start = Horizon;
        foreach (SavedArrangement saved in state.Arrangements)
        {
            MusicArrangement? arrangement = FindArrangement(saved.Arrangement);
            if (arrangement is null)
            {
                continue;
            }

            List<Playing> stack = GetStackState(saved.Bus);
            if (stack.Count > 0)
            {
                Playing below = stack[^1];
                Halt(below, start);
                below.HeldBar = below.StartBar;
                below.Held = true;
            }

            Playing playing = CreatePlaying(saved.Arrangement, arrangement);
            playing.StartBar = Math.Max(1, saved.Bar);
            Begin(playing, start, playing.StartBar);
            stack.Add(playing);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The music {Path} can't be played: {Problem}")]
    private partial void LogMusicProblem(string path, string problem);

    /// <summary>An arrangement on a bus's stack: its sequencer, the mixer voices of what it started, and where it was held.</summary>
    private sealed class Playing(string name, int layers)
    {
        public string Name { get; } = name;

        public MusicSequencer Sequencer { get; set; } = null!;

        public Dictionary<int, PlayedVoice> Voices { get; } = [];

        public Dictionary<(int Layer, string Sound), SoundClip?> Clips { get; } = [];

        /// <summary>The cue an editor picked over the asks, or null.</summary>
        public int? PickedCue { get; set; }

        /// <summary>The cue chosen from the asks when the sequencer was last told; -2 before it was.</summary>
        public int ChosenCue { get; set; } = -2;

        public bool Held { get; set; }

        /// <summary>The bar of the arrangement it was held at, counted from 1, to continue from.</summary>
        public double HeldBar { get; set; } = 1;

        public int HeldLayers { get; set; }

        /// <summary>The bar a restored arrangement started from.</summary>
        public double StartBar { get; set; } = 1;

        /// <summary>Each scatter layer's throws while it is wanted, by layer; null while it is not.</summary>
        public ScatterState?[] Scatters { get; } = new ScatterState?[layers];
    }

    /// <summary>A scatter layer's random, the picker of its next sound and when it throws it.</summary>
    private sealed class ScatterState(Random random, MusicScatterPicker picker)
    {
        public Random Random { get; } = random;

        public MusicScatterPicker Picker { get; } = picker;

        public double Next { get; set; }
    }

    /// <summary>A mixer voice a sequencer started: its layer (-1 for a shot), when it ends (a clip never does by itself) and the gain last sent.</summary>
    private sealed class PlayedVoice(int voice, int layer, long end, int shot = -1)
    {
        public int Voice { get; } = voice;

        public int Layer { get; } = layer;

        public int Shot { get; } = shot;

        public long End { get; } = end;

        public float Gain { get; set; }
    }
}
