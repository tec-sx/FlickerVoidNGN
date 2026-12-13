using FlickerVoid.EngineLegacy.Audio.Music;

namespace FlickerVoid.EngineLegacy.Audio.Tests.Music;

/// <summary>
/// Builds a sequencer over an arrangement at 480 beats a minute (a bar of 24,000 frames) with sounds of whole bars, starts it a
/// lookahead after frame 0 and runs it as a game would, a few hundred frames at a time, keeping everything it decided.
/// </summary>
internal sealed class MusicSequencerTestsBuilder
{
    public const int BarFrames = 24000;
    public const int Lookahead = 1024;
    public const int Declick = 240;

    private const int Step = 480;

    private readonly MusicArrangement _arrangement = new() { Tempo = 480 };
    private readonly Dictionary<string, long> _sounds = new(StringComparer.OrdinalIgnoreCase);
    private readonly MusicSequence _output = new();
    private MusicSequencer? _sequencer;

    public MusicSequencer Sequencer => _sequencer!;

    public MusicArrangement Arrangement => _arrangement;

    /// <summary>The frame the music started on, bar 1 of its time.</summary>
    public long First => Lookahead;

    public long Heard { get; private set; }

    public List<MusicVoiceStart> Starts { get; } = [];

    public List<MusicVoiceStop> Stops { get; } = [];

    public List<MusicCueEvent> Cues { get; } = [];

    public List<MusicMarkerEvent> Markers { get; } = [];

    public List<MusicShotEvent> Shots { get; } = [];

    public List<MusicBeatEvent> Beats { get; } = [];

    public MusicSequencerTestsBuilder WithSound(string sound, double bars)
    {
        _sounds[sound] = (long)Math.Round(bars * BarFrames);
        return this;
    }

    public MusicSequencerTestsBuilder WithoutTempo()
    {
        _arrangement.Tempo = 0;
        return this;
    }

    public MusicLayer WithLayer(string name, params MusicClip[] clips)
    {
        MusicLayer layer = new() { Name = name, Clips = [.. clips] };
        _arrangement.Layers.Add(layer);
        return layer;
    }

    public MusicCue WithCue(string name, double bar, double bars)
    {
        MusicCue cue = new() { Name = name, Bar = bar, Bars = bars };
        _arrangement.Cues.Add(cue);
        return cue;
    }

    public MusicSequencerTestsBuilder WithMarker(string name, double bar, string layer = "")
    {
        _arrangement.Markers.Add(new MusicMarker { Name = name, Bar = bar, Layer = layer });
        return this;
    }

    /// <summary>Adds a shot layer with blocks on bars of the arrangement (hours plus 1 without a tempo).</summary>
    public MusicSequencerTestsBuilder WithShot(string name, string sound, params double[] bars)
    {
        List<MusicShotBlock> blocks = bars.Select(bar => new MusicShotBlock { Bar = bar }).ToList();
        _arrangement.Shots.Add(new MusicShot { Name = name, Sound = sound, Blocks = blocks });
        return this;
    }

    public static MusicClip Clip(string sound, double bar, double bars) => new() { Sound = sound, Bar = bar, Bars = bars };

    public static MusicFill Fill(string cue, MusicFillKind kind, string sound) => new() { Cue = cue, Kind = kind, Sound = sound };

    /// <summary>Builds the sequencer with every layer wanted, unless named, and starts it on <see cref="First"/>.</summary>
    public MusicSequencer Build(params string[] unwanted)
    {
        _sequencer = new MusicSequencer("Song.fvmusic", _arrangement, Frames, Declick);
        for (int layer = 0; layer < _arrangement.Layers.Count; layer++)
        {
            bool wanted = !unwanted.Contains(_arrangement.Layers[layer].Name);
            _sequencer.SetLayerWanted(layer, wanted);
        }

        _sequencer.Start(First, _output);
        Keep();
        return _sequencer;
    }

    public void Want(string cue)
    {
        int index = _arrangement.Cues.FindIndex(each => each.Name == cue);
        Sequencer.Want(index);
    }

    public void SetWanted(string layer, bool wanted)
    {
        int index = _arrangement.Layers.FindIndex(each => each.Name == layer);
        Sequencer.SetLayerWanted(index, wanted);
    }

    public void FireShot(string shot)
    {
        int index = _arrangement.Shots.FindIndex(each => each.Name == shot);
        Sequencer.FireShot(index, _output);
        Keep();
    }

    public void Stop(long frame)
    {
        Sequencer.Stop(frame, _output);
        Keep();
    }

    public void Start(long frame, double bar)
    {
        Sequencer.Start(frame, _output, bar);
        Keep();
    }

    /// <summary>The frame a bar of the time since the start begins on, counted from 1 with fractions.</summary>
    public long Frame(double bar) => First + (long)Math.Round((bar - 1) * BarFrames);

    /// <summary>Runs until a bar of the time since the start has been heard.</summary>
    public void PlayUntilBar(double bar)
    {
        long frame = Frame(bar);
        while (Heard < frame)
        {
            Heard += Step;
            Sequencer.Advance(Heard, Heard + Lookahead, _output);
            Keep();
        }
    }

    /// <summary>The clips a layer started, without its fills.</summary>
    public List<MusicVoiceStart> StartsOf(string layer)
    {
        int index = _arrangement.Layers.FindIndex(each => each.Name == layer);
        return Starts.Where(start => start.Layer == index && start.Pattern is not null).ToList();
    }

    public List<MusicVoiceStart> StartsOfSound(string sound) => Starts.Where(start => start.Sound == sound).ToList();

    public List<MusicVoiceStop> StopsOf(MusicVoiceStart start) => Stops.Where(stop => stop.Id == start.Id).ToList();

    private long Frames(int layer, string sound) => _sounds.TryGetValue(sound, out long frames) ? frames : 0;

    private void Keep()
    {
        Starts.AddRange(_output.Starts);
        Stops.AddRange(_output.Stops);
        Cues.AddRange(_output.Cues);
        Markers.AddRange(_output.Markers);
        Shots.AddRange(_output.Shots);
        if (_output.Beat is { } beat)
        {
            Beats.Add(beat);
        }

        _output.Clear();
    }
}
