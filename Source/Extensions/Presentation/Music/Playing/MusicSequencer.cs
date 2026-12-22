using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Straylight.Engine.Managers.Sound;
using Straylight.Extensions.Presentation.Music.Arrangement;
using Straylight.Extensions.Presentation.Music.Cues;
using Straylight.Framework.Presentation.Audio.Tempo;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Presentation.Music.Playing;

/// <summary>
/// Decides what one arrangement plays, frame by frame, without touching sound or entities. Its bars are cut into regions: each cue
/// loops, and the bars outside any cue play once when passed through (with no cues, the whole arrangement is one looping cue). It
/// plays one region at a time as a segment of the mixer's timeline: every clip of a sounding layer is one voice on a
/// <see cref="ClipPattern"/>, so a loop wraps on its exact frame. A change of cue waits for the cue's next exit line that leaves
/// room for the fill-ins of the layers coming in, plays them over the bars before it and the fill-outs of the layers going out
/// after it; until anything of it is sent it can still be replaced. <see cref="Advance"/> sends what starts and stops before a
/// horizon ahead of the mixer, and what the music heard passed: cues starting, markers, beats and shots.
/// </summary>
public sealed class MusicSequencer
{
    public const int DeclickFrames = 240;

    private const double Epsilon = 0.000001;
    private const double HoursInDay = 24;

    /// <summary>The hour of the game's clock, which the blocks of shots wait for without a tempo.</summary>
    public double Hour;

    private readonly MusicArrangement _arrangement;
    private readonly MusicLayer[] _layers;
    private readonly MusicLengths _lengths;
    private readonly long _declick;
    private readonly double _barFrames;
    private readonly Region[] _regions;
    private readonly int[] _markerLayers;
    private readonly bool[] _wanted;
    private readonly bool[] _on;
    private readonly bool[] _was;
    private readonly LayerChange[] _changes;
    private readonly List<Voice> _voices = new List<Voice>(32);
    private readonly List<Segment> _segments = new List<Segment>(8);
    private readonly List<ShotState> _shots = new List<ShotState>(8);
    private readonly List<PendingFill> _fillIns = new List<PendingFill>(8);
    private readonly List<PendingFill> _transitionFills = new List<PendingFill>(8);
    private bool _hasTransition;
    private int _transitionTarget;
    private long _transitionExit;
    private bool _transitionCommitted;
    private int _wantedRegion;
    private bool _wantChanged;
    private int _behind = -1;
    private long _scheduled;
    private long _heard = long.MinValue;
    private long _lastBeat = long.MinValue;
    private int _lastBeatSegment = -1;
    private int _segmentSerial;
    private int _nextId = 1;

    /// <param name="lengths">The mixer frames each of its sounds lasts, as the player loaded them.</param>
    public MusicSequencer(MusicArrangement arrangement, MusicLengths lengths, int declickFrames)
    {
        _arrangement = arrangement;
        _lengths = lengths;
        _declick = declickFrames;
        if (arrangement.BeatsPerMinute > 0)
        {
            _barFrames = AudioFormat.SampleRate * 60.0 / arrangement.BeatsPerMinute * arrangement.BeatsPerBar;
        }

        _layers = arrangement.Layers.ToArray();
        _wanted = new bool[_layers.Length];
        _on = new bool[_layers.Length];
        _was = new bool[_layers.Length];
        _changes = new LayerChange[_layers.Length];
        _regions = BuildRegions();
        _markerLayers = FindMarkerLayers();
        _wantedRegion = FirstCueRegion();
    }

    public MusicArrangement Arrangement
    {
        get
        {
            return _arrangement;
        }
    }

    /// <summary>The layers as they were when the sequencer was made; the indexes every per-layer call takes.</summary>
    public ReadOnlySpan<MusicLayer> Layers
    {
        get
        {
            return _layers;
        }
    }

    public bool IsPlaying
    {
        get
        {
            return _segments.Count > 0;
        }
    }

    /// <summary>The mixer frames of a bar; 0 without a tempo.</summary>
    public double BarFrames
    {
        get
        {
            return _barFrames;
        }
    }

    /// <summary>Whether the arrangement has a tempo, so its bars lie on a grid of frames.</summary>
    public bool HasGrid
    {
        get
        {
            return _barFrames > 0;
        }
    }

    /// <summary>The index of the cue wanted, of the arrangement's cues; -1 when it has none.</summary>
    public int WantedCue
    {
        get
        {
            return _regions[_wantedRegion].Cue;
        }
    }

    public void SetLayerWanted(int layer, bool wanted)
    {
        if (layer < _wanted.Length)
        {
            _wanted[layer] = wanted;
        }
    }

    public bool IsLayerWanted(int layer)
    {
        return layer < _wanted.Length && _wanted[layer];
    }

    /// <summary>Asks for a cue by its index (-1 for the first); the change is decided on the next advance.</summary>
    public void Want(int cue)
    {
        int region = FirstCueRegion();
        for (int i = 0; i < _regions.Length; i++)
        {
            if (cue >= 0 && _regions[i].Cue == cue)
            {
                region = i;
            }
        }

        if (region != _wantedRegion)
        {
            _wantedRegion = region;
            _wantChanged = true;
        }
    }

    /// <summary>
    /// Starts playing on a frame from a bar of the arrangement (counted from 1; NaN for its start or the wanted cue's); with
    /// <paramref name="fillIns"/> the fill-ins of its layers play over the bars before the frame.
    /// </summary>
    public void Start(long frame, MusicSequence output, double bar, bool fillIns)
    {
        int region = _wantedRegion;
        double entry = 0;
        if (!double.IsNaN(bar))
        {
            region = FindRegion(bar - 1);
            entry = Math.Max(0, bar - 1 - _regions[region].Bar);
        }
        else if (_regions[0].Cue < 0 && _wantedRegion == FirstCueRegion())
        {
            region = 0;
        }

        _scheduled = Math.Max(_scheduled, frame);
        if (fillIns && HasGrid)
        {
            FillInsFor(region, -1, _fillIns);
            for (int i = 0; i < _fillIns.Count; i++)
            {
                PendingFill fill = _fillIns[i];
                long length = FillFrames(fill.Layer, fill.Fill);
                StartOnce(fill.Layer, fill.Fill, -1, frame - length, length, output);
            }
        }

        Enter(region, frame, entry, -1, output);
        _wantChanged = _regions[region].Loops && _wantedRegion != region;
    }

    /// <summary>Jumps to a bar (counted from 1) on a frame, at once and without fills, and wants the cue there, so it stays.</summary>
    public void Seek(long frame, double bar, MusicSequence output)
    {
        Stop(frame, output, false, true);
        int region = FindRegion(bar - 1);
        if (_regions[region].Loops)
        {
            _wantedRegion = region;
        }

        Start(frame, output, bar, false);
    }

    /// <summary>The frame a change already scheduled leaves the cue heard on; -1 when none is.</summary>
    public long GetQueuedExit()
    {
        if (!IsPlaying || !_hasTransition)
        {
            return -1;
        }

        return _transitionExit;
    }

    /// <summary>The frame a bar of the arrangement (counted from 1) is reached on in the region heard, this pass; -1 when nothing plays or without a tempo.</summary>
    public long GetFrameOfBar(double bar, long heard)
    {
        if (!IsPlaying || !HasGrid)
        {
            return -1;
        }

        Segment segment = SegmentAt(Math.Max(heard, _segments[0].Start));
        Region region = _regions[segment.Region];
        double local = bar - 1 - region.Bar;
        double elapsed = local;
        if (region.Loops && local >= 0 && local < region.Bars)
        {
            double now = Elapsed(segment, Math.Max(heard, segment.Start));
            double pass = Math.Floor((now / region.Bars) + Epsilon);
            elapsed = (pass * region.Bars) + local;
        }

        return FrameOf(segment, elapsed);
    }

    /// <summary>The frames the fill-ins of a start with them play before its frame: the longest of the layers coming in.</summary>
    public long GetFillInFrames()
    {
        if (!HasGrid)
        {
            return 0;
        }

        int region = _wantedRegion;
        if (_regions[0].Cue < 0)
        {
            region = 0;
        }

        long longest = 0;
        FillInsFor(region, -1, _fillIns);
        for (int i = 0; i < _fillIns.Count; i++)
        {
            longest = Math.Max(longest, FillFrames(_fillIns[i].Layer, _fillIns[i].Fill));
        }

        return longest;
    }

    /// <summary>
    /// Ends everything from a frame (what would start no sooner never sounds) and returns the bar of the arrangement it reached
    /// there, counted from 1, to start from again; the cue wanted is kept, so a change it waited for goes on after a new start.
    /// With <paramref name="fillOuts"/> its sounding layers play their fill-outs from the frame; <paramref name="now"/> ends the
    /// fills and shots sounding too.
    /// </summary>
    public double Stop(long frame, MusicSequence output, bool fillOuts, bool now)
    {
        if (!IsPlaying)
        {
            return 1;
        }

        Segment segment = SegmentAt(frame);
        double bar = _regions[segment.Region].Bar + Local(segment, Elapsed(segment, frame)) + 1;
        for (int i = _voices.Count - 1; i >= 0; i--)
        {
            Voice voice = _voices[i];
            if (voice.Kind == VoiceKindType.Clip || now || voice.Start >= frame)
            {
                output.Stops.Add(new MusicVoiceStop(voice.Id, frame, _declick));
                _voices.RemoveAt(i);
            }
        }

        if (fillOuts && HasGrid)
        {
            PlayFillOuts(segment.Region, -1, frame, output);
        }

        DropShots(frame, output);
        _shots.Clear();
        Array.Clear(_changes);
        _hasTransition = false;
        _transitionFills.Clear();
        _behind = -1;
        _segments.Clear();
        Array.Clear(_on);
        _lastBeatSegment = -1;
        return bar;
    }

    /// <summary>
    /// Triggers a shot layer by its index: queues its next block after what has been sent, in the cue heard (on the hours of the
    /// day without a tempo, waiting for <see cref="Hour"/>); ignored while one of its blocks is queued or when none lies ahead.
    /// </summary>
    public void FireShot(int shot, MusicSequence output)
    {
        if (!IsPlaying || shot < 0 || shot >= _arrangement.Shots.Count || GetQueuedBlock(shot) >= 0)
        {
            return;
        }

        MusicShot definition = _arrangement.Shots[shot];
        ShotState state;
        bool queued;
        if (HasGrid)
        {
            queued = QueueOnGrid(shot, definition, out state);
        }
        else
        {
            queued = QueueOnHours(shot, definition, out state);
        }

        if (!queued)
        {
            return;
        }

        _shots.Add(state);
        double wait = 0;
        if (HasGrid && _heard > long.MinValue)
        {
            wait = ToBars(Math.Max(0, state.Frame - _heard));
        }

        double bars = ToBars(_lengths.Shots[shot]);
        output.Events.Add(new MusicEvent(MusicEventType.ShotQueued, _arrangement.Bus, definition.Name, 0, 0, state.Block, wait, bars));
    }

    /// <summary>The index of a shot layer's block queued and not yet sounding; -1 when none is.</summary>
    public int GetQueuedBlock(int shot)
    {
        for (int i = 0; i < _shots.Count; i++)
        {
            ShotState state = _shots[i];
            if (state.Shot == shot && !state.Started)
            {
                return state.Block;
            }
        }

        return -1;
    }

    /// <summary>Sends what starts and stops before <paramref name="horizon"/> and what the music passed up to <paramref name="heard"/>.</summary>
    public void Advance(long heard, long horizon, MusicSequence output)
    {
        if (IsPlaying)
        {
            Schedule(horizon, output);
            _scheduled = Math.Max(_scheduled, horizon);
            SendHeard(heard, output);
        }

        _heard = heard;
    }

    /// <summary>The first line of the grid on or after a frame, on the grid of the region playing there; the frame itself without one.</summary>
    public long NextLine(long frame, QuantizeType quantize)
    {
        double unit = BarGrid.GetUnit(_arrangement.BeatsPerBar, _arrangement.PhraseBars, quantize);
        if (!IsPlaying || !HasGrid || unit <= 0)
        {
            return frame;
        }

        Segment segment = SegmentAt(frame);
        long from = Math.Max(frame, segment.Start);
        double line = NextLineIn(segment, Elapsed(segment, from), unit);
        return FrameOf(segment, line);
    }

    public BarPosition GetPosition(long heard)
    {
        if (!IsPlaying || !HasGrid || heard < _segments[0].Start)
        {
            return new BarPosition(1, 1, 0);
        }

        double bars = ArrangementBar(heard);
        int bar = (int)Math.Floor(bars + Epsilon);
        double inBar = Math.Max(0, bars - bar);
        int beat = (int)Math.Floor((inBar * _arrangement.BeatsPerBar) + Epsilon);
        beat = Math.Min(beat, _arrangement.BeatsPerBar - 1);
        return new BarPosition(bar + 1, beat + 1, bars);
    }

    /// <summary>The name of the cue heard; none in bars that play once or when nothing plays.</summary>
    public Tag GetCue(long heard)
    {
        if (!IsPlaying)
        {
            return Tag.None;
        }

        Segment segment = SegmentAt(Math.Max(heard, _segments[0].Start));
        return CueName(segment.Region);
    }

    /// <summary>The name of the cue a change waits to enter; none when none does.</summary>
    public Tag GetQueuedCue()
    {
        if (!IsPlaying)
        {
            return Tag.None;
        }

        int target = -1;
        if (_behind >= 0)
        {
            target = _behind;
        }
        else if (_hasTransition)
        {
            target = _transitionTarget;
        }

        if (target < 0 && _wantChanged && _wantedRegion != _segments[_segments.Count - 1].Region)
        {
            target = _wantedRegion;
        }

        if (target < 0)
        {
            return Tag.None;
        }

        return CueName(target);
    }

    /// <summary>Whether a layer sounds in the region scheduled or is coming in.</summary>
    public bool IsLayerOn(int layer)
    {
        if (layer >= _on.Length)
        {
            return false;
        }

        return _on[layer] || (_changes[layer].Active && _changes[layer].On);
    }

    /// <summary>The bar of the arrangement (counted from 1) a save starts from: the first of the cue being entered, once a change has begun.</summary>
    public double GetSaveBar(long heard)
    {
        if (!IsPlaying)
        {
            return 1;
        }

        if (_hasTransition && _transitionCommitted)
        {
            return _regions[_transitionTarget].Bar + 1;
        }

        double bar;
        if (HasGrid)
        {
            bar = Math.Floor(ArrangementBar(Math.Max(heard, _segments[0].Start)) + Epsilon);
        }
        else
        {
            bar = _regions[_segments[_segments.Count - 1].Region].Bar;
        }

        return bar + 1;
    }

    private static double Mod(double value, double length)
    {
        double result = value % length;
        if (result < 0)
        {
            return result + length;
        }

        return result;
    }

    private static bool Overlaps(MusicClip clip, in Region region)
    {
        double from = Math.Max(clip.Bar - 1, region.Bar);
        double to = Math.Min(clip.Bar - 1 + clip.Bars, region.Bar + region.Bars);
        return to - from > Epsilon;
    }

    private Tag CueName(int region)
    {
        int cue = _regions[region].Cue;
        if (cue < 0)
        {
            return Tag.None;
        }

        return _arrangement.Cues[cue].Name;
    }

    /// <summary>Frames as bars of the grid; 0 without one.</summary>
    private double ToBars(long frames)
    {
        if (!HasGrid)
        {
            return 0;
        }

        return frames / _barFrames;
    }

    private Region[] BuildRegions()
    {
        double end = 0;
        for (int layer = 0; layer < _layers.Length; layer++)
        {
            List<MusicClip> clips = _layers[layer].Clips;
            for (int i = 0; i < clips.Count; i++)
            {
                end = Math.Max(end, clips[i].Bar - 1 + clips[i].Bars);
            }
        }

        List<MusicCue> cues = _arrangement.Cues;
        List<Region> regions = new List<Region>();
        if (cues.Count == 0)
        {
            regions.Add(new Region(-1, 0, Math.Max(1, end), true, MusicCueLeaveType.Bar, MusicCueEnterType.Start));
            return regions.ToArray();
        }

        // The cues by their first bar, those on the same bar in the order written.
        int[] order = new int[cues.Count];
        for (int i = 0; i < order.Length; i++)
        {
            int at = i;
            while (at > 0 && cues[order[at - 1]].Bar > cues[i].Bar)
            {
                order[at] = order[at - 1];
                at--;
            }

            order[at] = i;
        }

        double next = 0;
        for (int i = 0; i < order.Length; i++)
        {
            MusicCue cue = cues[order[i]];
            double start = Math.Max(next, cue.Bar - 1);
            if (start > next + Epsilon)
            {
                regions.Add(new Region(-1, next, start - next, false, MusicCueLeaveType.End, MusicCueEnterType.Start));
            }

            double bars = Math.Max(0.25, cue.Bars);
            regions.Add(new Region(order[i], start, bars, true, cue.Leave, cue.Enter));
            next = start + bars;
        }

        if (end > next + Epsilon)
        {
            regions.Add(new Region(-1, next, end - next, false, MusicCueLeaveType.End, MusicCueEnterType.Start));
        }

        return regions.ToArray();
    }

    private int[] FindMarkerLayers()
    {
        List<MusicMarker> markers = _arrangement.Markers;
        int[] layers = new int[markers.Count];
        for (int i = 0; i < markers.Count; i++)
        {
            layers[i] = -1;
            string name = markers[i].Layer;
            if (name.Length == 0)
            {
                continue;
            }

            // A marker naming a layer there is not is never told.
            layers[i] = -2;
            for (int layer = 0; layer < _layers.Length; layer++)
            {
                if (string.Equals(_layers[layer].Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    layers[i] = layer;
                    break;
                }
            }
        }

        return layers;
    }

    private int FirstCueRegion()
    {
        for (int i = 0; i < _regions.Length; i++)
        {
            if (_regions[i].Loops)
            {
                return i;
            }
        }

        return 0;
    }

    private int FindRegion(double bar)
    {
        for (int i = _regions.Length - 1; i >= 0; i--)
        {
            if (bar >= _regions[i].Bar - Epsilon)
            {
                return i;
            }
        }

        return 0;
    }

    /// <summary>The region a change from one region toward another enters at an exit: the next, when the change leaves at the region's end and only bars that play once lie between.</summary>
    private int NextRegionToward(int from, int target, bool atEnd)
    {
        if (!atEnd || target <= from + 1)
        {
            return target;
        }

        for (int i = from + 1; i < target; i++)
        {
            if (_regions[i].Loops)
            {
                return target;
            }
        }

        return from + 1;
    }

    private Segment SegmentAt(long frame)
    {
        for (int i = _segments.Count - 1; i > 0; i--)
        {
            if (_segments[i].Start <= frame)
            {
                return _segments[i];
            }
        }

        return _segments[0];
    }

    /// <summary>The bars into a segment's region at a frame, counted from the region's start without wrapping.</summary>
    private double Elapsed(Segment segment, long frame)
    {
        if (!HasGrid)
        {
            return segment.Entry;
        }

        return segment.Entry + ((frame - segment.Start) / _barFrames);
    }

    private long FrameOf(Segment segment, double elapsed)
    {
        double frames = (elapsed - segment.Entry) * _barFrames;
        return segment.Start + (long)Math.Round(frames);
    }

    private double Local(Segment segment, double elapsed)
    {
        Region region = _regions[segment.Region];
        if (region.Loops)
        {
            return Mod(elapsed, region.Bars);
        }

        return Math.Min(elapsed, region.Bars);
    }

    private double ArrangementBar(long frame)
    {
        Segment segment = SegmentAt(frame);
        double elapsed = Elapsed(segment, Math.Max(frame, segment.Start));
        return _regions[segment.Region].Bar + Local(segment, elapsed);
    }

    /// <summary>The first line a unit apart from the region's start on or after a point of a segment, a looping region's lines starting over each pass.</summary>
    private double NextLineIn(Segment segment, double elapsed, double unit)
    {
        Region region = _regions[segment.Region];
        if (!region.Loops)
        {
            double line = BarGrid.NextLine(elapsed, unit);
            return Math.Min(line, region.Bars);
        }

        double pass = Math.Floor((elapsed / region.Bars) + Epsilon);
        double local = elapsed - (pass * region.Bars);
        double next = BarGrid.NextLine(local, unit);
        if (next >= region.Bars - Epsilon)
        {
            return (pass + 1) * region.Bars;
        }

        return (pass * region.Bars) + next;
    }

    private double ExitLine(Segment segment, double elapsed)
    {
        Region region = _regions[segment.Region];
        double unit = region.Bars;
        if (region.Loops)
        {
            switch (region.Leave)
            {
                case MusicCueLeaveType.Bar:
                    unit = 1;
                    break;
                case MusicCueLeaveType.Phrase:
                    unit = _arrangement.PhraseBars;
                    break;
            }
        }

        return NextLineIn(segment, elapsed, unit);
    }

    /// <summary>Whether a layer has clips to play in a region's bars; a scatter layer's clips only mark where it scatters.</summary>
    private bool HasClips(int layer, int region)
    {
        MusicLayer settings = _layers[layer];
        if (settings.Scatters)
        {
            return false;
        }

        Region bars = _regions[region];
        long[] lengths = _lengths.Clips[layer];
        for (int i = 0; i < settings.Clips.Count; i++)
        {
            if (Overlaps(settings.Clips[i], in bars) && lengths[i] > 0)
            {
                return true;
            }
        }

        return false;
    }

    private bool Sounds(int layer, int region)
    {
        return _wanted[layer] && HasClips(layer, region);
    }

    /// <summary>The fill-ins of the layers that come in when a region is entered from another (-1 for silence).</summary>
    private void FillInsFor(int region, int from, List<PendingFill> fills)
    {
        fills.Clear();
        Region target = _regions[region];
        if (target.Cue < 0)
        {
            return;
        }

        Tag cue = _arrangement.Cues[target.Cue].Name;
        for (int layer = 0; layer < _layers.Length; layer++)
        {
            bool sounding = from >= 0 && _on[layer];
            if (sounding || !Sounds(layer, region))
            {
                continue;
            }

            int fill = _layers[layer].FindFill(cue, MusicFillKindType.In);
            if (fill >= 0 && FillFrames(layer, fill) > 0)
            {
                fills.Add(new PendingFill(layer, fill, 0));
            }
        }
    }

    /// <summary>A fill's frames on the grid: its length rounded to whole bars, at least one.</summary>
    private long FillFrames(int layer, int fill)
    {
        long frames = _lengths.Fills[layer][fill];
        if (frames <= 0 || !HasGrid)
        {
            return frames;
        }

        double bars = Math.Max(1, Math.Round(frames / _barFrames));
        return (long)Math.Round(bars * _barFrames);
    }

    private void Schedule(long horizon, MusicSequence output)
    {
        for (int guard = 0; guard < 64; guard++)
        {
            if (_wantChanged)
            {
                _wantChanged = false;
                Retarget(horizon, output);
            }

            ScheduleLayerChanges(horizon, output);
            if (!ScheduleTransition(horizon, output))
            {
                break;
            }
        }

        ScheduleShots(horizon, output);
        PruneVoices();
    }

    /// <summary>Starts, replaces, queues or cancels the change of cue for the cue wanted now.</summary>
    private void Retarget(long horizon, MusicSequence output)
    {
        Segment segment = _segments[_segments.Count - 1];
        if (_hasTransition && _transitionCommitted)
        {
            _behind = -1;
            if (_wantedRegion != _transitionTarget)
            {
                _behind = _wantedRegion;
            }

            return;
        }

        Region region = _regions[segment.Region];
        if (_wantedRegion == segment.Region && region.Loops)
        {
            _hasTransition = false;
            _transitionFills.Clear();
            return;
        }

        bool atEnd = region.Leave == MusicCueLeaveType.End || !region.Loops;
        int target = NextRegionToward(segment.Region, _wantedRegion, atEnd);
        CreateTransition(segment, target, horizon, !region.Loops);
        Region wanted = _regions[_wantedRegion];
        if (wanted.Cue >= 0)
        {
            Tag name = _arrangement.Cues[wanted.Cue].Name;
            output.Events.Add(new MusicEvent(MusicEventType.CueQueued, _arrangement.Bus, name, 0, 0, -1, 0, 0));
        }
    }

    /// <summary>A change from a segment to a region, on the first exit line that leaves room for the fill-ins (a region that plays once leaves at its end).</summary>
    private void CreateTransition(Segment segment, int target, long horizon, bool atEnd)
    {
        long earliest = Math.Max(horizon, segment.Start);
        _hasTransition = true;
        _transitionTarget = target;
        _transitionCommitted = false;
        _transitionFills.Clear();
        if (!HasGrid)
        {
            _transitionExit = earliest;
            return;
        }

        FillInsFor(target, segment.Region, _fillIns);
        long longest = 0;
        for (int i = 0; i < _fillIns.Count; i++)
        {
            longest = Math.Max(longest, FillFrames(_fillIns[i].Layer, _fillIns[i].Fill));
        }

        Region region = _regions[segment.Region];
        double exit = region.Bars;
        if (!atEnd || region.Loops)
        {
            double from = Elapsed(segment, earliest + longest);
            exit = ExitLine(segment, from);
        }

        _transitionExit = FrameOf(segment, exit);
        for (int i = 0; i < _fillIns.Count; i++)
        {
            PendingFill fill = _fillIns[i];
            long start = _transitionExit - FillFrames(fill.Layer, fill.Fill);
            if (start >= earliest)
            {
                _transitionFills.Add(new PendingFill(fill.Layer, fill.Fill, start));
            }
        }
    }

    /// <summary>Sends what of the change falls before the horizon; returns whether it entered its region, so another may follow.</summary>
    private bool ScheduleTransition(long horizon, MusicSequence output)
    {
        if (!_hasTransition)
        {
            return false;
        }

        for (int i = _transitionFills.Count - 1; i >= 0; i--)
        {
            PendingFill fill = _transitionFills[i];
            if (fill.Start < horizon)
            {
                long length = FillFrames(fill.Layer, fill.Fill);
                StartOnce(fill.Layer, fill.Fill, -1, fill.Start, length, output);
                _transitionFills.RemoveAt(i);
                _transitionCommitted = true;
            }
        }

        if (_transitionExit >= horizon)
        {
            return false;
        }

        Segment segment = _segments[_segments.Count - 1];
        int targetRegion = _transitionTarget;
        long exit = _transitionExit;
        double entry = 0;
        Region target = _regions[targetRegion];
        if (target.Enter == MusicCueEnterType.SamePosition && HasGrid)
        {
            double left = Local(segment, Elapsed(segment, exit));
            entry = Mod(left, target.Bars);
        }

        _hasTransition = false;
        _transitionFills.Clear();
        if (_behind >= 0)
        {
            _wantedRegion = _behind;
            _behind = -1;
        }

        Enter(targetRegion, exit, entry, segment.Region, output);
        _wantChanged = target.Loops && _wantedRegion != targetRegion;
        return true;
    }

    /// <summary>Begins a segment on a region at a frame: what the last one played stops there, with fill-outs, and the layers sounding in the region start.</summary>
    private void Enter(int region, long frame, double entry, int from, MusicSequence output)
    {
        Array.Copy(_on, _was, _on.Length);
        if (from >= 0)
        {
            DropShots(frame, output);
            if (HasGrid)
            {
                PlayFillOuts(from, region, frame, output);
            }

            for (int i = _voices.Count - 1; i >= 0; i--)
            {
                Voice voice = _voices[i];
                if (voice.Kind != VoiceKindType.Clip)
                {
                    continue;
                }

                long fade = _declick;
                if (!HasGrid)
                {
                    float seconds = _layers[voice.Layer].FadeOut;
                    fade = Math.Max(_declick, (long)(seconds * AudioFormat.SampleRate));
                }

                output.Stops.Add(new MusicVoiceStop(voice.Id, frame, fade));
                _voices.RemoveAt(i);
            }
        }

        _segmentSerial++;
        Segment segment = new Segment(frame, region, entry, _segmentSerial);
        _segments.Add(segment);
        Array.Clear(_changes);
        for (int layer = 0; layer < _on.Length; layer++)
        {
            _on[layer] = Sounds(layer, region);
            if (!_on[layer])
            {
                continue;
            }

            long fadeIn = 0;
            if (!HasGrid)
            {
                fadeIn = (long)(_layers[layer].FadeIn * AudioFormat.SampleRate);
            }
            else if (from >= 0 && _was[layer])
            {
                fadeIn = _declick;
            }

            StartClips(layer, segment, frame, fadeIn, output);
        }

        if (!_regions[region].Loops)
        {
            int target = NextRegionToward(region, _wantedRegion, true);
            CreateTransition(segment, target, frame, true);
        }
    }

    private void PlayFillOuts(int from, int to, long frame, MusicSequence output)
    {
        Region left = _regions[from];
        if (left.Cue < 0)
        {
            return;
        }

        Tag cue = _arrangement.Cues[left.Cue].Name;
        for (int layer = 0; layer < _on.Length; layer++)
        {
            if (!_on[layer] || (to >= 0 && Sounds(layer, to)))
            {
                continue;
            }

            int fill = _layers[layer].FindFill(cue, MusicFillKindType.Out);
            if (fill >= 0)
            {
                long length = FillFrames(layer, fill);
                StartOnce(layer, fill, -1, frame, length, output);
            }
        }
    }

    /// <summary>Starts a voice for each clip of a layer in a segment's region, from a frame of the segment.</summary>
    private void StartClips(int layer, Segment segment, long frame, long fadeIn, MusicSequence output)
    {
        Region region = _regions[segment.Region];
        double at = Local(segment, Elapsed(segment, frame));
        List<MusicClip> clips = _layers[layer].Clips;
        long[] lengths = _lengths.Clips[layer];
        for (int i = 0; i < clips.Count; i++)
        {
            MusicClip clip = clips[i];
            long frames = lengths[i];
            if (frames <= 0 || !Overlaps(clip, in region))
            {
                continue;
            }

            ClipPattern pattern = new ClipPattern(0, 0, double.MaxValue, frames, 0, 0);
            if (HasGrid)
            {
                double begins = Math.Max(clip.Bar - 1, region.Bar);
                double ends = Math.Min(clip.Bar - 1 + clip.Bars, region.Bar + region.Bars);
                if (!region.Loops && ends - region.Bar <= at + Epsilon)
                {
                    continue;
                }

                double periodBars = Math.Max(1, Math.Round(frames / _barFrames));
                double period = periodBars * _barFrames;
                double offset = Mod((begins - (clip.Bar - 1)) * _barFrames, period);
                double length = 0;
                if (region.Loops)
                {
                    length = region.Bars * _barFrames;
                }

                double patternFrom = (begins - region.Bar) * _barFrames;
                double patternTo = (ends - region.Bar) * _barFrames;
                pattern = new ClipPattern(length, patternFrom, patternTo, period, offset, at * _barFrames);
            }

            int id = _nextId;
            _nextId++;
            _voices.Add(new Voice(id, VoiceKindType.Clip, layer, -1, frame, long.MaxValue));
            output.Starts.Add(new MusicVoiceStart(id, layer, i, -1, -1, frame, true, pattern, fadeIn));
        }
    }

    private int StartOnce(int layer, int fill, int shot, long frame, long length, MusicSequence output)
    {
        int id = _nextId;
        _nextId++;
        VoiceKindType kind = VoiceKindType.Fill;
        if (shot >= 0)
        {
            kind = VoiceKindType.Shot;
        }

        _voices.Add(new Voice(id, kind, layer, shot, frame, frame + length));
        output.Starts.Add(new MusicVoiceStart(id, layer, -1, fill, shot, frame, false, default, 0));
        return id;
    }

    /// <summary>Brings layers whose wish changed in or out within the region: on the next bar line (after a fill-in) or, without a grid, at once over their fades.</summary>
    private void ScheduleLayerChanges(long horizon, MusicSequence output)
    {
        Segment segment = _segments[_segments.Count - 1];
        long earliest = Math.Max(horizon, segment.Start);
        for (int layer = 0; layer < _on.Length; layer++)
        {
            bool wanted = Sounds(layer, segment.Region);
            ref LayerChange change = ref _changes[layer];
            if (change.Active && change.On != wanted && !change.FillSent)
            {
                change.Active = false;
            }

            if (!change.Active && wanted != _on[layer])
            {
                CreateLayerChange(segment, layer, wanted, earliest);
            }
        }

        for (int layer = _on.Length - 1; layer >= 0; layer--)
        {
            ref LayerChange change = ref _changes[layer];
            if (!change.Active)
            {
                continue;
            }

            if (change.On && change.Fill >= 0 && !change.FillSent && change.FillStart < horizon)
            {
                long length = FillFrames(layer, change.Fill);
                StartOnce(layer, change.Fill, -1, change.FillStart, length, output);
                change.FillSent = true;
            }

            if (change.Line >= horizon)
            {
                continue;
            }

            change.Active = false;
            bool wanted = Sounds(layer, segment.Region);
            if (wanted != change.On)
            {
                continue;
            }

            MusicLayer settings = _layers[layer];
            _on[layer] = change.On;
            if (change.On)
            {
                long fadeIn = (long)(settings.FadeIn * AudioFormat.SampleRate);
                StartClips(layer, segment, change.Line, fadeIn, output);
                continue;
            }

            long fadeOut = Math.Max(_declick, (long)(settings.FadeOut * AudioFormat.SampleRate));
            for (int i = _voices.Count - 1; i >= 0; i--)
            {
                Voice voice = _voices[i];
                if (voice.Kind == VoiceKindType.Clip && voice.Layer == layer)
                {
                    output.Stops.Add(new MusicVoiceStop(voice.Id, change.Line, fadeOut));
                    _voices.RemoveAt(i);
                }
            }

            if (change.Fill >= 0)
            {
                long length = FillFrames(layer, change.Fill);
                StartOnce(layer, change.Fill, -1, change.Line, length, output);
            }
        }
    }

    private void CreateLayerChange(Segment segment, int layer, bool on, long earliest)
    {
        LayerChange change = new LayerChange();
        change.Active = true;
        change.On = on;
        change.Line = earliest;
        change.Fill = -1;
        if (!HasGrid)
        {
            _changes[layer] = change;
            return;
        }

        Region region = _regions[segment.Region];
        MusicFillKindType kind = MusicFillKindType.Out;
        if (on)
        {
            kind = MusicFillKindType.In;
        }

        int fill = -1;
        if (region.Cue >= 0)
        {
            fill = _layers[layer].FindFill(_arrangement.Cues[region.Cue].Name, kind);
        }

        long length = 0;
        if (fill >= 0)
        {
            length = FillFrames(layer, fill);
        }

        long lead = 0;
        if (on)
        {
            lead = length;
        }

        double line = NextLineIn(segment, Elapsed(segment, earliest + lead), 1);
        change.Line = FrameOf(segment, line);
        if (_hasTransition && change.Line >= _transitionExit)
        {
            return;
        }

        if (fill >= 0 && length > 0)
        {
            change.Fill = fill;
            change.FillStart = change.Line;
            if (on)
            {
                change.FillStart = change.Line - length;
            }
        }

        _changes[layer] = change;
    }

    private bool QueueOnGrid(int shot, MusicShot definition, out ShotState state)
    {
        state = default;
        Segment segment = _segments[_segments.Count - 1];
        Region region = _regions[segment.Region];
        long from = Math.Max(_scheduled, segment.Start);
        double elapsed = Elapsed(segment, from);
        double pass = 0;
        if (region.Loops)
        {
            pass = Math.Floor((elapsed / region.Bars) + Epsilon);
        }

        double best = double.MaxValue;
        int block = -1;
        for (int i = 0; i < definition.Blocks.Count; i++)
        {
            double local = definition.Blocks[i] - 1 - region.Bar;
            if (local < -Epsilon || local >= region.Bars - Epsilon)
            {
                continue;
            }

            double at = (pass * region.Bars) + local;
            if (at < elapsed - Epsilon)
            {
                if (!region.Loops)
                {
                    continue;
                }

                at += region.Bars;
            }

            if (at < best)
            {
                best = at;
                block = i;
            }
        }

        if (block < 0)
        {
            return false;
        }

        state.Shot = shot;
        state.Block = block;
        state.Frame = FrameOf(segment, best);
        return true;
    }

    private bool QueueOnHours(int shot, MusicShot definition, out ShotState state)
    {
        state = default;
        double best = double.MaxValue;
        int block = -1;
        for (int i = 0; i < definition.Blocks.Count; i++)
        {
            double hour = Mod(definition.Blocks[i] - 1, HoursInDay);
            double wait = Mod(hour - Hour, HoursInDay);
            if (wait < best)
            {
                best = wait;
                block = i;
            }
        }

        if (block < 0)
        {
            return false;
        }

        state.Shot = shot;
        state.Block = block;
        state.Frame = long.MaxValue;
        state.HoursLeft = best;
        state.LastHour = Hour;
        return true;
    }

    private void ScheduleShots(long horizon, MusicSequence output)
    {
        Span<ShotState> shots = CollectionsMarshal.AsSpan(_shots);
        for (int i = 0; i < shots.Length; i++)
        {
            ref ShotState shot = ref shots[i];
            if (!HasGrid && !shot.Sent)
            {
                shot.HoursLeft -= Mod(Hour - shot.LastHour, HoursInDay);
                shot.LastHour = Hour;
                if (shot.HoursLeft <= Epsilon)
                {
                    shot.Frame = _scheduled;
                }
            }

            if (shot.Sent || shot.Frame >= horizon)
            {
                continue;
            }

            for (int j = 0; j < shots.Length; j++)
            {
                ref ShotState earlier = ref shots[j];
                if (earlier.Shot == shot.Shot && earlier.Sent && !earlier.Ended && earlier.Id != 0)
                {
                    output.Stops.Add(new MusicVoiceStop(earlier.Id, shot.Frame, _declick));
                    earlier.EndFrame = Math.Min(earlier.EndFrame, shot.Frame);
                    RemoveVoice(earlier.Id);
                }
            }

            long length = _lengths.Shots[shot.Shot];
            shot.Id = StartOnce(-1, -1, shot.Shot, shot.Frame, length, output);
            shot.EndFrame = shot.Frame + length;
            shot.Sent = true;
        }
    }

    /// <summary>Drops the blocks queued to start on or after a frame, stopping any already sent.</summary>
    private void DropShots(long frame, MusicSequence output)
    {
        for (int i = _shots.Count - 1; i >= 0; i--)
        {
            ShotState shot = _shots[i];
            if (shot.Started || (shot.Sent && shot.Frame < frame))
            {
                continue;
            }

            if (shot.Sent)
            {
                output.Stops.Add(new MusicVoiceStop(shot.Id, shot.Frame, _declick));
                RemoveVoice(shot.Id);
            }

            _shots.RemoveAt(i);
            Tag name = _arrangement.Shots[shot.Shot].Name;
            output.Events.Add(new MusicEvent(MusicEventType.ShotDropped, _arrangement.Bus, name, 0, 0, shot.Block, 0, 0));
        }
    }

    private void RemoveVoice(int id)
    {
        for (int i = _voices.Count - 1; i >= 0; i--)
        {
            if (_voices[i].Id == id)
            {
                _voices.RemoveAt(i);
            }
        }
    }

    private void PruneVoices()
    {
        for (int i = _voices.Count - 1; i >= 0; i--)
        {
            Voice voice = _voices[i];
            if (voice.Kind != VoiceKindType.Clip && voice.End < _heard)
            {
                _voices.RemoveAt(i);
            }
        }
    }

    /// <summary>Sends what the music heard passed since the last advance: cues starting, markers, the beat and shots starting and ending.</summary>
    private void SendHeard(long heard, MusicSequence output)
    {
        long last = _heard;
        for (int i = 0; i < _segments.Count; i++)
        {
            Segment segment = _segments[i];
            long end = long.MaxValue;
            if (i + 1 < _segments.Count)
            {
                end = _segments[i + 1].Start;
            }

            long from = Math.Max(last, segment.Start - 1);
            long to = Math.Min(heard, end - 1);
            if (to <= from)
            {
                continue;
            }

            Region region = _regions[segment.Region];
            if (segment.Start > last && segment.Start <= heard && region.Cue >= 0)
            {
                Tag name = _arrangement.Cues[region.Cue].Name;
                output.Events.Add(new MusicEvent(MusicEventType.CueStarted, _arrangement.Bus, name, 0, 0, -1, 0, 0));
            }

            if (HasGrid)
            {
                SendMarkers(segment, from, to, output);
            }
        }

        while (_segments.Count > 1 && _segments[1].Start <= heard)
        {
            _segments.RemoveAt(0);
        }

        SendBeat(heard, output);
        Span<ShotState> shots = CollectionsMarshal.AsSpan(_shots);
        for (int i = 0; i < shots.Length; i++)
        {
            ref ShotState shot = ref shots[i];
            Tag name = _arrangement.Shots[shot.Shot].Name;
            if (shot.Sent && !shot.Started && shot.Frame <= heard)
            {
                shot.Started = true;
                double length = ToBars(shot.EndFrame - shot.Frame);
                output.Events.Add(new MusicEvent(MusicEventType.ShotStarted, _arrangement.Bus, name, 0, 0, shot.Block, 0, length));
            }

            if (shot.Started && !shot.Ended && shot.EndFrame <= heard)
            {
                shot.Ended = true;
                output.Events.Add(new MusicEvent(MusicEventType.ShotEnded, _arrangement.Bus, name, 0, 0, shot.Block, 0, 0));
            }
        }

        for (int i = _shots.Count - 1; i >= 0; i--)
        {
            if (_shots[i].Ended)
            {
                _shots.RemoveAt(i);
            }
        }
    }

    /// <summary>Sends the markers a segment passed between two frames (after the first, up to the second), once each pass.</summary>
    private void SendMarkers(Segment segment, long from, long to, MusicSequence output)
    {
        Region region = _regions[segment.Region];
        double start = Elapsed(segment, from);
        double end = Elapsed(segment, to);
        List<MusicMarker> markers = _arrangement.Markers;
        for (int i = 0; i < markers.Count; i++)
        {
            MusicMarker marker = markers[i];
            double local = marker.Bar - 1 - region.Bar;
            if (local < -Epsilon || local >= region.Bars - Epsilon)
            {
                continue;
            }

            int layer = _markerLayers[i];
            if (layer == -2 || (layer >= 0 && !_on[layer]))
            {
                continue;
            }

            double first = 0;
            double final = 0;
            if (region.Loops)
            {
                first = Math.Floor(start / region.Bars);
                final = Math.Floor(end / region.Bars);
            }

            for (double pass = first; pass <= final; pass++)
            {
                double at = (pass * region.Bars) + local;
                if (at > start + Epsilon && at <= end + Epsilon)
                {
                    int bar = (int)Math.Floor(marker.Bar + Epsilon);
                    output.Events.Add(new MusicEvent(MusicEventType.Marker, _arrangement.Bus, marker.Name, bar, 0, -1, 0, 0));
                }
            }
        }
    }

    private void SendBeat(long heard, MusicSequence output)
    {
        if (!HasGrid || heard < _segments[0].Start)
        {
            return;
        }

        Segment segment = SegmentAt(heard);
        double elapsed = Elapsed(segment, heard);
        long beat = (long)Math.Floor((elapsed * _arrangement.BeatsPerBar) + Epsilon);
        if (beat == _lastBeat && segment.Serial == _lastBeatSegment)
        {
            return;
        }

        _lastBeat = beat;
        _lastBeatSegment = segment.Serial;
        BarPosition position = GetPosition(heard);
        output.HasBeat = true;
        output.Beat = new MusicEvent(MusicEventType.Beat, _arrangement.Bus, Tag.None, position.Bar, position.Beat, -1, 0, 0);
    }

    private enum VoiceKindType : byte
    {
        Clip,
        Fill,
        Shot,
    }

    /// <summary>A run of bars: a cue (looping) or bars between cues (played once), counted from 0.</summary>
    private readonly struct Region
    {
        public readonly int Cue;
        public readonly double Bar;
        public readonly double Bars;
        public readonly bool Loops;
        public readonly MusicCueLeaveType Leave;
        public readonly MusicCueEnterType Enter;

        public Region(int cue, double bar, double bars, bool loops, MusicCueLeaveType leave, MusicCueEnterType enter)
        {
            Cue = cue;
            Bar = bar;
            Bars = bars;
            Loops = loops;
            Leave = leave;
            Enter = enter;
        }
    }

    private readonly struct Voice
    {
        public readonly int Id;
        public readonly VoiceKindType Kind;
        public readonly int Layer;
        public readonly int Shot;
        public readonly long Start;
        public readonly long End;

        public Voice(int id, VoiceKindType kind, int layer, int shot, long start, long end)
        {
            Id = id;
            Kind = kind;
            Layer = layer;
            Shot = shot;
            Start = start;
            End = end;
        }
    }

    private readonly struct PendingFill
    {
        public readonly int Layer;
        public readonly int Fill;
        public readonly long Start;

        public PendingFill(int layer, int fill, long start)
        {
            Layer = layer;
            Fill = fill;
            Start = start;
        }
    }

    /// <summary>A region played from a mixer frame, entered a number of bars into it.</summary>
    private readonly struct Segment
    {
        public readonly long Start;
        public readonly int Region;
        public readonly double Entry;
        public readonly int Serial;

        public Segment(long start, int region, double entry, int serial)
        {
            Start = start;
            Region = region;
            Entry = entry;
            Serial = serial;
        }
    }

    /// <summary>A layer coming in or going out within the region, on its line, with its fill (-1 for none).</summary>
    private struct LayerChange
    {
        public bool Active;
        public bool On;
        public long Line;
        public int Fill;
        public long FillStart;
        public bool FillSent;
    }

    private struct ShotState
    {
        public int Shot;
        public int Block;
        public long Frame;

        /// <summary>Without a tempo, the hours of the clock left until its block.</summary>
        public double HoursLeft;
        public double LastHour;
        public int Id;
        public long EndFrame;
        public bool Sent;
        public bool Started;
        public bool Ended;
    }
}
