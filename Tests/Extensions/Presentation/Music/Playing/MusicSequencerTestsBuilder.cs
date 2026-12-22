using System;
using System.Collections.Generic;
using Straylight.Extensions.Presentation.Music.Arrangement;
using Straylight.Extensions.Presentation.Music.Cues;
using Straylight.Extensions.Presentation.Music.Playing;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Presentation.Music.Tests.Playing;

/// <summary>
/// Builds a sequencer over an arrangement at 480 beats a minute (a bar of 24,000 frames) with sounds of whole bars, starts it a
/// lookahead after frame 0 and runs it as a game would, a few hundred frames at a time, keeping everything it decided. Cues,
/// markers and shots are named by tags of their own names.
/// </summary>
internal sealed class MusicSequencerTestsBuilder
{
    public const int BarFrames = 24000;
    public const int Lookahead = 1024;
    public const int Declick = 240;

    private const int Step = 480;

    private readonly MusicArrangement _arrangement = new MusicArrangement();
    private readonly Dictionary<string, long> _sounds = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
    private readonly MusicSequence _output = new MusicSequence();
    private MusicSequencer? _sequencer;

    public MusicSequencerTestsBuilder()
    {
        _arrangement.BeatsPerMinute = 480;
    }

    public TagRegistry Tags { get; } = new TagRegistry();

    public MusicSequencer Sequencer
    {
        get
        {
            return _sequencer!;
        }
    }

    public MusicArrangement Arrangement
    {
        get
        {
            return _arrangement;
        }
    }

    /// <summary>The frame the music started on, bar 1 of its time.</summary>
    public long First
    {
        get
        {
            return Lookahead;
        }
    }

    public long Heard { get; private set; }

    public List<MusicVoiceStart> Starts { get; } = new List<MusicVoiceStart>();

    public List<MusicVoiceStop> Stops { get; } = new List<MusicVoiceStop>();

    public List<MusicEvent> Events { get; } = new List<MusicEvent>();

    public List<MusicEvent> Beats { get; } = new List<MusicEvent>();

    public Tag Name(string name)
    {
        return Tags.Declare(name);
    }

    public MusicSequencerTestsBuilder WithSound(string sound, double bars)
    {
        _sounds[sound] = (long)Math.Round(bars * BarFrames);
        return this;
    }

    public MusicSequencerTestsBuilder WithoutTempo()
    {
        _arrangement.BeatsPerMinute = 0;
        return this;
    }

    public MusicLayer WithLayer(string name, params MusicClip[] clips)
    {
        MusicLayer layer = new MusicLayer(name);
        layer.Clips.AddRange(clips);
        _arrangement.Layers.Add(layer);
        return layer;
    }

    public MusicCue WithCue(string name, double bar, double bars)
    {
        MusicCue cue = new MusicCue(Name(name), bar, bars);
        _arrangement.Cues.Add(cue);
        return cue;
    }

    public MusicSequencerTestsBuilder WithMarker(string name, double bar, string layer)
    {
        _arrangement.Markers.Add(new MusicMarker(Name(name), bar, layer));
        return this;
    }

    /// <summary>Adds a shot layer with blocks on bars of the arrangement (hours plus 1 without a tempo).</summary>
    public MusicSequencerTestsBuilder WithShot(string name, string sound, params double[] bars)
    {
        MusicShot shot = new MusicShot(Name(name), sound);
        shot.Blocks.AddRange(bars);
        _arrangement.Shots.Add(shot);
        return this;
    }

    public MusicFill Fill(string cue, MusicFillKindType kind, string sound)
    {
        return new MusicFill(Name(cue), kind, sound);
    }

    public static MusicClip Clip(string sound, double bar, double bars)
    {
        return new MusicClip(sound, bar, bars);
    }

    /// <summary>Builds the sequencer with every layer wanted, unless named, and starts it on <see cref="First"/>.</summary>
    public MusicSequencer Build(params string[] unwanted)
    {
        _sequencer = new MusicSequencer(_arrangement, MakeLengths(), Declick);
        for (int layer = 0; layer < _arrangement.Layers.Count; layer++)
        {
            bool wanted = Array.IndexOf(unwanted, _arrangement.Layers[layer].Name) < 0;
            _sequencer.SetLayerWanted(layer, wanted);
        }

        _sequencer.Start(First, _output, double.NaN, false);
        Keep();
        return _sequencer;
    }

    public void Want(string cue)
    {
        int index = -1;
        for (int i = 0; i < _arrangement.Cues.Count; i++)
        {
            if (_arrangement.Cues[i].Name == Name(cue))
            {
                index = i;
            }
        }

        Sequencer.Want(index);
    }

    public void SetWanted(string layer, bool wanted)
    {
        Sequencer.SetLayerWanted(FindLayer(layer), wanted);
    }

    public void FireShot(string shot)
    {
        Sequencer.FireShot(_arrangement.FindShot(Name(shot)), _output);
        Keep();
    }

    public void Stop(long frame)
    {
        Sequencer.Stop(frame, _output, false, false);
        Keep();
    }

    public void Start(long frame, double bar)
    {
        Sequencer.Start(frame, _output, bar, false);
        Keep();
    }

    /// <summary>The frame a bar of the time since the start begins on, counted from 1 with fractions.</summary>
    public long Frame(double bar)
    {
        return First + (long)Math.Round((bar - 1) * BarFrames);
    }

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
        int index = FindLayer(layer);
        List<MusicVoiceStart> found = new List<MusicVoiceStart>();
        for (int i = 0; i < Starts.Count; i++)
        {
            if (Starts[i].Layer == index && Starts[i].HasPattern)
            {
                found.Add(Starts[i]);
            }
        }

        return found;
    }

    /// <summary>The voices that play a sound: clips, fills and shots.</summary>
    public List<MusicVoiceStart> StartsOfSound(string sound)
    {
        List<MusicVoiceStart> found = new List<MusicVoiceStart>();
        for (int i = 0; i < Starts.Count; i++)
        {
            if (string.Equals(SoundOf(Starts[i]), sound, StringComparison.OrdinalIgnoreCase))
            {
                found.Add(Starts[i]);
            }
        }

        return found;
    }

    public List<MusicVoiceStop> StopsOf(MusicVoiceStart start)
    {
        List<MusicVoiceStop> found = new List<MusicVoiceStop>();
        for (int i = 0; i < Stops.Count; i++)
        {
            if (Stops[i].Id == start.Id)
            {
                found.Add(Stops[i]);
            }
        }

        return found;
    }

    public List<MusicEventType> EventTypes(MusicEventType from, MusicEventType to)
    {
        List<MusicEventType> found = new List<MusicEventType>();
        for (int i = 0; i < Events.Count; i++)
        {
            if (Events[i].Type >= from && Events[i].Type <= to)
            {
                found.Add(Events[i].Type);
            }
        }

        return found;
    }

    public List<MusicEvent> EventsOf(MusicEventType type)
    {
        List<MusicEvent> found = new List<MusicEvent>();
        for (int i = 0; i < Events.Count; i++)
        {
            if (Events[i].Type == type)
            {
                found.Add(Events[i]);
            }
        }

        return found;
    }

    /// <summary>The names of the cues started, in order.</summary>
    public List<string> StartedCues()
    {
        List<string> names = new List<string>();
        List<MusicEvent> started = EventsOf(MusicEventType.CueStarted);
        for (int i = 0; i < started.Count; i++)
        {
            names.Add(Tags.GetName(started[i].Name));
        }

        return names;
    }

    public string SoundOf(MusicVoiceStart start)
    {
        if (start.Shot >= 0)
        {
            return _arrangement.Shots[start.Shot].Sound;
        }

        MusicLayer layer = _arrangement.Layers[start.Layer];
        if (start.Fill >= 0)
        {
            return layer.Fills[start.Fill].Sound;
        }

        return layer.Clips[start.Clip].Sound;
    }

    private int FindLayer(string name)
    {
        for (int i = 0; i < _arrangement.Layers.Count; i++)
        {
            if (_arrangement.Layers[i].Name == name)
            {
                return i;
            }
        }

        return -1;
    }

    private long Frames(string sound)
    {
        long frames;
        if (_sounds.TryGetValue(sound, out frames))
        {
            return frames;
        }

        return 0;
    }

    private MusicLengths MakeLengths()
    {
        MusicLengths lengths = new MusicLengths(_arrangement);
        for (int layer = 0; layer < _arrangement.Layers.Count; layer++)
        {
            MusicLayer settings = _arrangement.Layers[layer];
            for (int i = 0; i < settings.Clips.Count; i++)
            {
                lengths.Clips[layer][i] = Frames(settings.Clips[i].Sound);
            }

            for (int i = 0; i < settings.Fills.Count; i++)
            {
                lengths.Fills[layer][i] = Frames(settings.Fills[i].Sound);
            }
        }

        for (int i = 0; i < _arrangement.Shots.Count; i++)
        {
            lengths.Shots[i] = Frames(_arrangement.Shots[i].Sound);
        }

        return lengths;
    }

    private void Keep()
    {
        Starts.AddRange(_output.Starts);
        Stops.AddRange(_output.Stops);
        Events.AddRange(_output.Events);
        if (_output.HasBeat)
        {
            Beats.Add(_output.Beat);
        }

        _output.Clear();
    }
}
