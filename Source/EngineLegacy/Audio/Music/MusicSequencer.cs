using FlickerVoid.EngineLegacy.Audio.Mixing;

namespace FlickerVoid.EngineLegacy.Audio.Music;

/// <summary>
/// Decides what one arrangement plays, frame by frame, without touching audio or entities. Its bars are cut into regions: each cue
/// loops, and the bars outside any cue play once when passed through (with no cues, the whole arrangement is one looping cue).
/// The sequencer plays one region at a time as a segment of the mixer's timeline: every clip of a sounding layer is one voice on a
/// <see cref="ClipPattern"/>, so a loop wraps on its exact frame. A change of cue waits for the cue's next exit line that leaves
/// room for the fill-ins of the layers coming in, plays them over the bars before it and the fill-outs of the layers going out
/// after it; until anything of it is sent it can still be replaced. <see cref="Advance"/> sends what starts and stops before a
/// horizon ahead of the mixer, and what the music heard passed: cues starting, markers, beats and shots.
/// </summary>
public sealed class MusicSequencer
{
    private const double Epsilon = 0.000001;
    private const double HoursInDay = 24;

    private readonly MusicArrangement _arrangement;
    private readonly MusicLayer[] _layers;
    private readonly Func<int, string, long> _soundFrames;
    private readonly long _declick;
    private readonly double _barFrames;
    private readonly List<Region> _regions = [];
    private readonly bool[] _wanted;
    private readonly bool[] _on;
    private readonly List<Voice> _voices = [];
    private readonly List<LayerChange> _layerChanges = [];
    private readonly List<Segment> _segments = [];
    private readonly List<ShotState> _shots = [];
    private Transition? _transition;
    private int _wantedRegion;
    private bool _wantChanged;
    private int _behind = -1;
    private long _scheduled;
    private long _heard = long.MinValue;
    private long _lastBeat = long.MinValue;
    private Segment? _lastBeatSegment;
    private int _nextId = 1;

    /// <param name="soundFrames">The mixer frames a sound of a layer lasts (layer -1 for a shot), as the player loaded it; 0 for none.</param>
    public MusicSequencer(string name, MusicArrangement arrangement, Func<int, string, long> soundFrames, int declickFrames = 240)
    {
        Name = name;
        _arrangement = arrangement;
        _soundFrames = soundFrames;
        _declick = declickFrames;
        _barFrames = arrangement.Tempo > 0 ? AudioFormat.SampleRate * 60.0 / arrangement.Tempo * arrangement.BeatsPerBar : 0;
        _layers = [.. arrangement.Layers];
        _wanted = new bool[_layers.Length];
        _on = new bool[_layers.Length];
        BuildRegions();
        _wantedRegion = FirstCueRegion();
    }

    public string Name { get; }

    public MusicArrangement Arrangement => _arrangement;

    /// <summary>The layers as they were when the sequencer was made; the indexes every per-layer call takes.</summary>
    /// <remarks>The editor edits the arrangement while it plays; a layer added or removed counts from the next start.</remarks>
    public IReadOnlyList<MusicLayer> Layers => _layers;

    public bool IsPlaying => _segments.Count > 0;

    /// <summary>The mixer frames of a bar; 0 without a tempo.</summary>
    public double BarFrames => _barFrames;

    /// <summary>The index of the cue wanted, of the arrangement's cues; -1 when it has none.</summary>
    public int WantedCue => _regions[_wantedRegion].Cue;

    public void SetLayerWanted(int layer, bool wanted)
    {
        if (layer < _wanted.Length)
        {
            _wanted[layer] = wanted;
        }
    }

    /// <summary>Asks for a cue by its index (-1 for the first); the change is decided on the next advance.</summary>
    public void Want(int cue)
    {
        int region = FirstCueRegion();
        for (int index = 0; index < _regions.Count; index++)
        {
            if (cue >= 0 && _regions[index].Cue == cue)
            {
                region = index;
            }
        }

        if (region != _wantedRegion)
        {
            _wantedRegion = region;
            _wantChanged = true;
        }
    }

    /// <summary>
    /// Starts playing on a frame from a bar of the arrangement (counted from 1), or from its start or the wanted cue's when none is
    /// given; with <paramref name="fillIns"/> the fill-ins of its layers play over the bars before the frame.
    /// </summary>
    public void Start(long frame, MusicSequence output, double bar = double.NaN, bool fillIns = false)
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
            foreach ((int layer, MusicFill fill) in FillInsFor(region, -1))
            {
                long length = FillFrames(layer, fill.Sound);
                StartOnce(layer, -1, fill.Sound, frame - length, length, output);
            }
        }

        Enter(region, frame, entry, -1, output);
        _wantChanged = _regions[region].Loops && _wantedRegion != region;
    }

    /// <summary>Jumps to a bar (counted from 1) on a frame, at once and without fills, and wants the cue there, so it stays.</summary>
    public void Seek(long frame, double bar, MusicSequence output)
    {
        Stop(frame, output, now: true);
        int region = FindRegion(bar - 1);
        if (_regions[region].Loops)
        {
            _wantedRegion = region;
        }

        Start(frame, output, bar);
    }

    /// <summary>The frames the fill-ins a start with them plays before its frame: the longest of the layers coming in.</summary>
    public long GetFillInFrames()
    {
        long longest = 0;
        if (!HasGrid)
        {
            return 0;
        }

        int region = _wantedRegion;
        if (_regions[0].Cue < 0)
        {
            region = 0;
        }

        foreach ((int layer, MusicFill fill) in FillInsFor(region, -1))
        {
            longest = Math.Max(longest, FillFrames(layer, fill.Sound));
        }

        return longest;
    }

    /// <summary>
    /// Ends everything from a frame (what would start no sooner never sounds) and returns the bar of the arrangement it reached there,
    /// counted from 1, to start from again; the cue wanted is kept, so a change it was waiting for continues after a new start.
    /// With <paramref name="fillOuts"/> its sounding layers play their fill-outs from the frame; <paramref name="now"/> ends the fills
    /// and shots sounding too.
    /// </summary>
    public double Stop(long frame, MusicSequence output, bool fillOuts = false, bool now = false)
    {
        if (!IsPlaying)
        {
            return 1;
        }

        Segment segment = SegmentAt(frame);
        double bar = _regions[segment.Region].Bar + Local(segment, Elapsed(segment, frame)) + 1;
        for (int index = _voices.Count - 1; index >= 0; index--)
        {
            Voice voice = _voices[index];
            if (voice.Kind == VoiceKind.Clip || now || voice.Start >= frame)
            {
                output.Stops.Add(new MusicVoiceStop(voice.Id, frame, _declick));
                _voices.RemoveAt(index);
            }
        }

        if (fillOuts && HasGrid)
        {
            PlayFillOuts(segment.Region, -1, frame, output);
        }

        DropShots(frame, output);
        _shots.Clear();
        _layerChanges.Clear();
        _transition = null;
        _behind = -1;
        _segments.Clear();
        Array.Clear(_on);
        _lastBeatSegment = null;
        return bar;
    }

    /// <summary>
    /// Triggers a shot layer by its index: queues its next block after what has been sent, in the cue heard (on the hours of the day
    /// without a tempo, waiting for <see cref="Hour"/>); ignored while one of its blocks is queued or when none lies ahead in the cue.
    /// </summary>
    public void FireShot(int shot, MusicSequence output)
    {
        if (!IsPlaying || shot < 0 || shot >= _arrangement.Shots.Count || GetQueuedBlock(shot) >= 0)
        {
            return;
        }

        MusicShot definition = _arrangement.Shots[shot];
        ShotState? state = HasGrid ? QueueOnGrid(shot, definition) : QueueOnHours(shot, definition);
        if (state is null)
        {
            return;
        }

        _shots.Add(state);
        long length = _soundFrames(-1, definition.Sound);
        double wait = HasGrid && _heard > long.MinValue ? ToBars(Math.Max(0, state.Frame - _heard)) : 0;
        double bars = ToBars(length);
        output.Shots.Add(new MusicShotEvent(Name, definition.Name, MusicShotEventKind.Queued, wait, bars, state.Block));
    }

    /// <summary>The index of a shot layer's block queued and not yet sounding; -1 when none is.</summary>
    public int GetQueuedBlock(int shot)
    {
        foreach (ShotState state in _shots)
        {
            if (state.Shot == shot && !state.Started)
            {
                return state.Block;
            }
        }

        return -1;
    }

    /// <summary>The hour of the game's clock, which the blocks of shots wait for without a tempo.</summary>
    public double Hour { get; set; }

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
    public long NextLine(long frame, MusicQuantize quantize)
    {
        double unit = MusicGrid.GetUnit(_arrangement, quantize);
        if (!IsPlaying || !HasGrid || unit <= 0)
        {
            return frame;
        }

        Segment segment = SegmentAt(frame);
        long from = Math.Max(frame, segment.Start);
        double line = NextLineIn(segment, Elapsed(segment, from), unit);
        return FrameOf(segment, line);
    }

    public MusicPosition GetPosition(long heard)
    {
        if (!IsPlaying || !HasGrid || heard < _segments[0].Start)
        {
            return new MusicPosition(1, 1, 0);
        }

        double bars = ArrangementBar(heard);
        int bar = (int)Math.Floor(bars + Epsilon);
        double inBar = Math.Max(0, bars - bar);
        int beat = (int)Math.Floor((inBar * _arrangement.BeatsPerBar) + Epsilon);
        beat = Math.Min(beat, _arrangement.BeatsPerBar - 1);
        return new MusicPosition(bar + 1, beat + 1, bars);
    }

    /// <summary>The name of the cue heard; null in bars that play once or when nothing plays.</summary>
    public string? GetCue(long heard)
    {
        if (!IsPlaying)
        {
            return null;
        }

        Segment segment = SegmentAt(Math.Max(heard, _segments[0].Start));
        Region region = _regions[segment.Region];
        return region.Cue >= 0 ? region.Name : null;
    }

    /// <summary>The name of the cue a change is waiting to enter; null when none is.</summary>
    public string? GetQueuedCue()
    {
        if (!IsPlaying)
        {
            return null;
        }

        int target = _behind >= 0 ? _behind : _transition?.Target ?? -1;
        if (target < 0 && _wantChanged && _wantedRegion != _segments[^1].Region)
        {
            target = _wantedRegion;
        }

        if (target < 0 || _regions[target].Cue < 0)
        {
            return null;
        }

        return _regions[target].Name;
    }

    /// <summary>Whether a layer sounds in the region scheduled or is coming in.</summary>
    /// <summary>The frame a change already scheduled leaves the cue heard on, or -1 when none is.</summary>
    public long GetQueuedExit() => IsPlaying && _transition is { } transition ? transition.Exit : -1;

    public bool IsLayerOn(int layer)
    {
        if (layer >= _on.Length)
        {
            return false;
        }

        if (_on[layer])
        {
            return true;
        }

        return _layerChanges.Any(change => change.Layer == layer && change.On);
    }

    /// <summary>The ids of the voices a layer plays now, its clips and fills.</summary>
    public IEnumerable<int> GetLayerVoices(int layer) => _voices.Where(voice => voice.Layer == layer).Select(voice => voice.Id);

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

    /// <summary>The bar of the arrangement (counted from 1) a save starts from: the cue being entered's first during a change that has begun.</summary>
    public double GetSaveBar(long heard)
    {
        if (!IsPlaying)
        {
            return 1;
        }

        if (_transition is { Committed: true } transition)
        {
            return _regions[transition.Target].Bar + 1;
        }

        double bar = HasGrid ? Math.Floor(ArrangementBar(Math.Max(heard, _segments[0].Start)) + Epsilon) : _regions[_segments[^1].Region].Bar;
        return bar + 1;
    }

    /// <summary>Whether the arrangement has a tempo, so its bars lie on a grid of frames.</summary>
    public bool HasGrid => _barFrames > 0;

    /// <summary>Frames as bars of the grid; 0 without one.</summary>
    private double ToBars(long frames) => HasGrid ? frames / _barFrames : 0;

    private static double Mod(double value, double length)
    {
        double result = value % length;
        return result < 0 ? result + length : result;
    }

    private void BuildRegions()
    {
        double end = 0;
        foreach (MusicLayer layer in _layers)
        {
            foreach (MusicClip clip in layer.Clips)
            {
                end = Math.Max(end, clip.Bar - 1 + clip.Bars);
            }
        }

        List<(MusicCue Cue, int Index)> cues = _arrangement.Cues.Select((cue, index) => (cue, index)).OrderBy(each => each.cue.Bar).ToList();
        if (cues.Count == 0)
        {
            _regions.Add(new Region(-1, string.Empty, 0, Math.Max(1, end), true, MusicCueLeave.Bar, MusicCueEnter.Start));
            return;
        }

        double at = 0;
        foreach ((MusicCue cue, int index) in cues)
        {
            double start = Math.Max(at, cue.Bar - 1);
            if (start > at + Epsilon)
            {
                _regions.Add(new Region(-1, string.Empty, at, start - at, false, MusicCueLeave.End, MusicCueEnter.Start));
            }

            _regions.Add(new Region(index, cue.Name, start, Math.Max(0.25, cue.Bars), true, cue.Leave, cue.Enter));
            at = start + Math.Max(0.25, cue.Bars);
        }

        if (end > at + Epsilon)
        {
            _regions.Add(new Region(-1, string.Empty, at, end - at, false, MusicCueLeave.End, MusicCueEnter.Start));
        }
    }

    private int FirstCueRegion()
    {
        for (int index = 0; index < _regions.Count; index++)
        {
            if (_regions[index].Loops)
            {
                return index;
            }
        }

        return 0;
    }

    private int FindRegion(double bar)
    {
        for (int index = _regions.Count - 1; index >= 0; index--)
        {
            if (bar >= _regions[index].Bar - Epsilon)
            {
                return index;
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

        for (int index = from + 1; index < target; index++)
        {
            if (_regions[index].Loops)
            {
                return target;
            }
        }

        return from + 1;
    }

    private Segment SegmentAt(long frame)
    {
        for (int index = _segments.Count - 1; index > 0; index--)
        {
            if (_segments[index].Start <= frame)
            {
                return _segments[index];
            }
        }

        return _segments[0];
    }

    /// <summary>The bars into a segment's region at a frame, counted from the region's start without wrapping.</summary>
    private double Elapsed(Segment segment, long frame) => HasGrid ? segment.Entry + ((frame - segment.Start) / _barFrames) : segment.Entry;

    private long FrameOf(Segment segment, double elapsed)
    {
        double frames = (elapsed - segment.Entry) * _barFrames;
        return segment.Start + (long)Math.Round(frames);
    }

    private double Local(Segment segment, double elapsed)
    {
        Region region = _regions[segment.Region];
        return region.Loops ? Mod(elapsed, region.Bars) : Math.Min(elapsed, region.Bars);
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
            return Math.Min(MusicGrid.NextLine(elapsed, unit), region.Bars);
        }

        double pass = Math.Floor((elapsed / region.Bars) + Epsilon);
        double local = elapsed - (pass * region.Bars);
        double line = MusicGrid.NextLine(local, unit);
        if (line >= region.Bars - Epsilon)
        {
            return (pass + 1) * region.Bars;
        }

        return (pass * region.Bars) + line;
    }

    private double ExitLine(Segment segment, double elapsed)
    {
        Region region = _regions[segment.Region];
        double unit = region.Bars;
        if (region.Loops)
        {
            switch (region.Leave)
            {
                case MusicCueLeave.Bar:
                    unit = 1;
                    break;
                case MusicCueLeave.Phrase:
                    unit = _arrangement.PhraseBars;
                    break;
            }
        }

        return NextLineIn(segment, elapsed, unit);
    }

    /// <summary>Whether a layer has clips to play in a region's bars; a scatter layer's clips are only where it scatters.</summary>
    private bool HasClips(int layer, int region)
    {
        if (_layers[layer].Scatters)
        {
            return false;
        }

        Region bars = _regions[region];
        foreach (MusicClip clip in _layers[layer].Clips)
        {
            if (Overlaps(clip, bars) && _soundFrames(layer, clip.Sound) > 0)
            {
                return true;
            }
        }

        return false;
    }

    private static bool Overlaps(MusicClip clip, Region region)
    {
        double from = Math.Max(clip.Bar - 1, region.Bar);
        double to = Math.Min(clip.Bar - 1 + clip.Bars, region.Bar + region.Bars);
        return to - from > Epsilon;
    }

    private bool Sounds(int layer, int region) => _wanted[layer] && HasClips(layer, region);

    /// <summary>The fill-ins of the layers that come in when a region is entered from another (-1 for silence).</summary>
    private List<(int Layer, MusicFill Fill)> FillInsFor(int region, int from)
    {
        List<(int, MusicFill)> fills = [];
        Region target = _regions[region];
        if (target.Cue < 0)
        {
            return fills;
        }

        for (int layer = 0; layer < _layers.Length; layer++)
        {
            bool sounding = from >= 0 && _on[layer];
            if (sounding || !Sounds(layer, region))
            {
                continue;
            }

            MusicFill? fill = _layers[layer].FindFill(target.Name, MusicFillKind.In);
            if (fill is not null && FillFrames(layer, fill.Sound) > 0)
            {
                fills.Add((layer, fill));
            }
        }

        return fills;
    }

    /// <summary>A fill's frames on the grid: its length rounded to whole bars, at least one.</summary>
    private long FillFrames(int layer, string sound)
    {
        long frames = _soundFrames(layer, sound);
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
        Segment segment = _segments[^1];
        if (_transition is { Committed: true } committed)
        {
            _behind = _wantedRegion == committed.Target ? -1 : _wantedRegion;
            return;
        }

        Region region = _regions[segment.Region];
        if (_wantedRegion == segment.Region && region.Loops)
        {
            _transition = null;
            return;
        }

        int target = NextRegionToward(segment.Region, _wantedRegion, region.Leave == MusicCueLeave.End || !region.Loops);
        _transition = CreateTransition(segment, target, horizon, !region.Loops);
        Region wanted = _regions[_wantedRegion];
        if (wanted.Cue >= 0)
        {
            output.Cues.Add(new MusicCueEvent(Name, wanted.Name, MusicCueEventKind.Queued));
        }
    }

    /// <summary>A change from a segment to a region, on the first exit line that leaves room for the fill-ins (a region that plays once leaves at its end).</summary>
    private Transition CreateTransition(Segment segment, int target, long horizon, bool atEnd)
    {
        long earliest = Math.Max(horizon, segment.Start);
        Transition transition = new() { Target = target };
        if (!HasGrid)
        {
            transition.Exit = earliest;
            return transition;
        }

        List<(int Layer, MusicFill Fill)> fills = FillInsFor(target, segment.Region);
        long longest = 0;
        foreach ((int layer, MusicFill fill) in fills)
        {
            longest = Math.Max(longest, FillFrames(layer, fill.Sound));
        }

        Region region = _regions[segment.Region];
        double exit = region.Bars;
        if (!atEnd || region.Loops)
        {
            double from = Elapsed(segment, earliest + longest);
            exit = ExitLine(segment, from);
        }

        transition.Exit = FrameOf(segment, exit);
        foreach ((int layer, MusicFill fill) in fills)
        {
            long start = transition.Exit - FillFrames(layer, fill.Sound);
            if (start >= earliest)
            {
                transition.Fills.Add(new PendingFill(layer, fill.Sound, start));
            }
        }

        return transition;
    }

    /// <summary>Sends what of the change falls before the horizon; returns whether it entered its region, so another may follow.</summary>
    private bool ScheduleTransition(long horizon, MusicSequence output)
    {
        if (_transition is not { } transition)
        {
            return false;
        }

        for (int index = transition.Fills.Count - 1; index >= 0; index--)
        {
            PendingFill fill = transition.Fills[index];
            if (fill.Start < horizon)
            {
                long length = FillFrames(fill.Layer, fill.Sound);
                StartOnce(fill.Layer, -1, fill.Sound, fill.Start, length, output);
                transition.Fills.RemoveAt(index);
                transition.Committed = true;
            }
        }

        if (transition.Exit >= horizon)
        {
            return false;
        }

        Segment segment = _segments[^1];
        double entry = 0;
        Region target = _regions[transition.Target];
        if (target.Enter == MusicCueEnter.SamePosition && HasGrid)
        {
            double left = Local(segment, Elapsed(segment, transition.Exit));
            entry = Mod(left, target.Bars);
        }

        _transition = null;
        if (_behind >= 0)
        {
            _wantedRegion = _behind;
            _behind = -1;
        }

        Enter(transition.Target, transition.Exit, entry, segment.Region, output);
        _wantChanged = target.Loops && _wantedRegion != transition.Target;
        return true;
    }

    /// <summary>Begins a segment on a region at a frame: what the last one played stops there, with fill-outs, and the layers sounding in the region start.</summary>
    private void Enter(int region, long frame, double entry, int from, MusicSequence output)
    {
        bool[] was = (bool[])_on.Clone();
        if (from >= 0)
        {
            DropShots(frame, output);
            if (HasGrid)
            {
                PlayFillOuts(from, region, frame, output);
            }

            for (int index = _voices.Count - 1; index >= 0; index--)
            {
                Voice voice = _voices[index];
                if (voice.Kind != VoiceKind.Clip)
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
                _voices.RemoveAt(index);
            }
        }

        Segment segment = new() { Start = frame, Region = region, Entry = entry };
        _segments.Add(segment);
        _layerChanges.Clear();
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
            else if (from >= 0 && was[layer])
            {
                fadeIn = _declick;
            }

            StartClips(layer, segment, frame, fadeIn, output);
        }

        Region entered = _regions[region];
        if (!entered.Loops)
        {
            int target = NextRegionToward(region, _wantedRegion, true);
            _transition = CreateTransition(segment, target, frame, true);
        }
    }

    private void PlayFillOuts(int from, int to, long frame, MusicSequence output)
    {
        Region left = _regions[from];
        if (left.Cue < 0)
        {
            return;
        }

        for (int layer = 0; layer < _on.Length; layer++)
        {
            if (!_on[layer] || (to >= 0 && Sounds(layer, to)))
            {
                continue;
            }

            MusicFill? fill = _layers[layer].FindFill(left.Name, MusicFillKind.Out);
            if (fill is not null)
            {
                long length = FillFrames(layer, fill.Sound);
                StartOnce(layer, -1, fill.Sound, frame, length, output);
            }
        }
    }

    /// <summary>Starts a voice for each clip of a layer in a segment's region, from a frame of the segment.</summary>
    private void StartClips(int layer, Segment segment, long frame, long fadeIn, MusicSequence output)
    {
        Region region = _regions[segment.Region];
        double at = Local(segment, Elapsed(segment, frame));
        foreach (MusicClip clip in _layers[layer].Clips)
        {
            long frames = _soundFrames(layer, clip.Sound);
            if (frames <= 0 || !Overlaps(clip, region))
            {
                continue;
            }

            ClipPattern pattern = new(0, 0, double.MaxValue, frames);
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
                double length = region.Loops ? region.Bars * _barFrames : 0;
                pattern = new ClipPattern(length, (begins - region.Bar) * _barFrames, (ends - region.Bar) * _barFrames, period, offset, at * _barFrames);
            }

            int id = _nextId++;
            _voices.Add(new Voice(id, VoiceKind.Clip, layer, -1, frame, long.MaxValue));
            output.Starts.Add(new MusicVoiceStart(id, layer, -1, clip.Sound, frame, pattern, fadeIn));
        }
    }

    private int StartOnce(int layer, int shot, string sound, long frame, long length, MusicSequence output)
    {
        int id = _nextId++;
        VoiceKind kind = shot >= 0 ? VoiceKind.Shot : VoiceKind.Fill;
        _voices.Add(new Voice(id, kind, layer, shot, frame, frame + length));
        output.Starts.Add(new MusicVoiceStart(id, layer, shot, sound, frame, null));
        return id;
    }

    /// <summary>Brings layers whose wish changed in or out within the region: on the next bar line (after a fill-in) or, without a grid, at once over their fades.</summary>
    private void ScheduleLayerChanges(long horizon, MusicSequence output)
    {
        Segment segment = _segments[^1];
        long earliest = Math.Max(horizon, segment.Start);
        for (int layer = 0; layer < _on.Length; layer++)
        {
            bool wanted = Sounds(layer, segment.Region);
            LayerChange? change = _layerChanges.FirstOrDefault(each => each.Layer == layer);
            if (change is not null && change.On != wanted && !change.FillSent)
            {
                _layerChanges.Remove(change);
                change = null;
            }

            if (change is null && wanted != _on[layer])
            {
                change = CreateLayerChange(segment, layer, wanted, earliest);
                if (change is not null)
                {
                    _layerChanges.Add(change);
                }
            }
        }

        for (int index = _layerChanges.Count - 1; index >= 0; index--)
        {
            LayerChange change = _layerChanges[index];
            if (change.On && change.FillSound.Length > 0 && !change.FillSent && change.FillStart < horizon)
            {
                long length = FillFrames(change.Layer, change.FillSound);
                StartOnce(change.Layer, -1, change.FillSound, change.FillStart, length, output);
                change.FillSent = true;
            }

            if (change.Line >= horizon)
            {
                continue;
            }

            _layerChanges.RemoveAt(index);
            bool wanted = Sounds(change.Layer, segment.Region);
            if (wanted != change.On)
            {
                continue;
            }

            MusicLayer settings = _layers[change.Layer];
            _on[change.Layer] = change.On;
            if (change.On)
            {
                long fadeIn = (long)(settings.FadeIn * AudioFormat.SampleRate);
                StartClips(change.Layer, segment, change.Line, fadeIn, output);
                continue;
            }

            long fadeOut = Math.Max(_declick, (long)(settings.FadeOut * AudioFormat.SampleRate));
            for (int each = _voices.Count - 1; each >= 0; each--)
            {
                Voice voice = _voices[each];
                if (voice.Kind == VoiceKind.Clip && voice.Layer == change.Layer)
                {
                    output.Stops.Add(new MusicVoiceStop(voice.Id, change.Line, fadeOut));
                    _voices.RemoveAt(each);
                }
            }

            if (change.FillSound.Length > 0)
            {
                long length = FillFrames(change.Layer, change.FillSound);
                StartOnce(change.Layer, -1, change.FillSound, change.Line, length, output);
            }
        }
    }

    private LayerChange? CreateLayerChange(Segment segment, int layer, bool on, long earliest)
    {
        LayerChange change = new() { Layer = layer, On = on, Line = earliest };
        if (!HasGrid)
        {
            return change;
        }

        Region region = _regions[segment.Region];
        MusicFillKind kind = on ? MusicFillKind.In : MusicFillKind.Out;
        MusicFill? fill = region.Cue >= 0 ? _layers[layer].FindFill(region.Name, kind) : null;
        long length = fill is null ? 0 : FillFrames(layer, fill.Sound);
        long lead = on ? length : 0;
        double line = NextLineIn(segment, Elapsed(segment, earliest + lead), 1);
        change.Line = FrameOf(segment, line);
        if (_transition is { } transition && change.Line >= transition.Exit)
        {
            return null;
        }

        if (fill is not null && length > 0)
        {
            change.FillSound = fill.Sound;
            change.FillStart = on ? change.Line - length : change.Line;
        }

        return change;
    }

    private ShotState? QueueOnGrid(int shot, MusicShot definition)
    {
        Segment segment = _segments[^1];
        Region region = _regions[segment.Region];
        long from = Math.Max(_scheduled, segment.Start);
        double elapsed = Elapsed(segment, from);
        double pass = region.Loops ? Math.Floor((elapsed / region.Bars) + Epsilon) : 0;
        double best = double.MaxValue;
        int block = -1;
        for (int index = 0; index < definition.Blocks.Count; index++)
        {
            double local = definition.Blocks[index].Bar - 1 - region.Bar;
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
                block = index;
            }
        }

        if (block < 0)
        {
            return null;
        }

        long frame = FrameOf(segment, best);
        return new ShotState { Shot = shot, Block = block, Frame = frame };
    }

    private ShotState? QueueOnHours(int shot, MusicShot definition)
    {
        double best = double.MaxValue;
        int block = -1;
        for (int index = 0; index < definition.Blocks.Count; index++)
        {
            double hour = Mod(definition.Blocks[index].Bar - 1, HoursInDay);
            double wait = Mod(hour - Hour, HoursInDay);
            if (wait < best)
            {
                best = wait;
                block = index;
            }
        }

        if (block < 0)
        {
            return null;
        }

        return new ShotState { Shot = shot, Block = block, Frame = long.MaxValue, HoursLeft = best, LastHour = Hour };
    }

    private void ScheduleShots(long horizon, MusicSequence output)
    {
        foreach (ShotState shot in _shots)
        {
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

            MusicShot definition = _arrangement.Shots[shot.Shot];
            foreach (ShotState earlier in _shots)
            {
                if (earlier.Shot == shot.Shot && earlier.Sent && !earlier.Ended && earlier.Id != 0)
                {
                    output.Stops.Add(new MusicVoiceStop(earlier.Id, shot.Frame, _declick));
                    earlier.EndFrame = Math.Min(earlier.EndFrame, shot.Frame);
                    _voices.RemoveAll(voice => voice.Id == earlier.Id);
                }
            }

            long length = _soundFrames(-1, definition.Sound);
            shot.Id = StartOnce(-1, shot.Shot, definition.Sound, shot.Frame, length, output);
            shot.EndFrame = shot.Frame + length;
            shot.Sent = true;
        }
    }

    /// <summary>Drops the blocks queued to start on or after a frame, stopping any already sent.</summary>
    private void DropShots(long frame, MusicSequence output)
    {
        for (int index = _shots.Count - 1; index >= 0; index--)
        {
            ShotState shot = _shots[index];
            if (shot.Started || (shot.Sent && shot.Frame < frame))
            {
                continue;
            }

            if (shot.Sent)
            {
                output.Stops.Add(new MusicVoiceStop(shot.Id, shot.Frame, _declick));
                _voices.RemoveAll(voice => voice.Id == shot.Id);
            }

            _shots.RemoveAt(index);
            string name = _arrangement.Shots[shot.Shot].Name;
            output.Shots.Add(new MusicShotEvent(Name, name, MusicShotEventKind.Dropped, 0, 0, shot.Block));
        }
    }

    private void PruneVoices()
    {
        _voices.RemoveAll(voice => voice.Kind != VoiceKind.Clip && voice.End < _heard);
    }

    /// <summary>Sends what the music heard passed since the last advance: cues starting, markers, the beat and shots starting and ending.</summary>
    private void SendHeard(long heard, MusicSequence output)
    {
        long last = _heard;
        for (int index = 0; index < _segments.Count; index++)
        {
            Segment segment = _segments[index];
            long end = index + 1 < _segments.Count ? _segments[index + 1].Start : long.MaxValue;
            long from = Math.Max(last, segment.Start - 1);
            long to = Math.Min(heard, end - 1);
            if (to <= from)
            {
                continue;
            }

            Region region = _regions[segment.Region];
            if (segment.Start > last && segment.Start <= heard && region.Cue >= 0)
            {
                output.Cues.Add(new MusicCueEvent(Name, region.Name, MusicCueEventKind.Started));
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
        foreach (ShotState shot in _shots)
        {
            string name = _arrangement.Shots[shot.Shot].Name;
            if (shot.Sent && !shot.Started && shot.Frame <= heard)
            {
                shot.Started = true;
                double length = ToBars(shot.EndFrame - shot.Frame);
                output.Shots.Add(new MusicShotEvent(Name, name, MusicShotEventKind.Started, 0, length, shot.Block));
            }

            if (shot.Started && !shot.Ended && shot.EndFrame <= heard)
            {
                shot.Ended = true;
                output.Shots.Add(new MusicShotEvent(Name, name, MusicShotEventKind.Ended, 0, 0, shot.Block));
            }
        }

        _shots.RemoveAll(shot => shot.Ended);
    }

    /// <summary>Sends the markers a segment passed between two frames (after the first, up to the second), once each pass.</summary>
    private void SendMarkers(Segment segment, long from, long to, MusicSequence output)
    {
        Region region = _regions[segment.Region];
        double start = Elapsed(segment, from);
        double end = Elapsed(segment, to);
        foreach (MusicMarker marker in _arrangement.Markers)
        {
            double local = marker.Bar - 1 - region.Bar;
            if (local < -Epsilon || local >= region.Bars - Epsilon)
            {
                continue;
            }

            int layer = marker.Layer.Length == 0 ? -1 : Array.FindIndex(_layers, each => string.Equals(each.Name, marker.Layer, StringComparison.OrdinalIgnoreCase));
            if (marker.Layer.Length > 0 && (layer < 0 || !_on[layer]))
            {
                continue;
            }

            double first = region.Loops ? Math.Floor(start / region.Bars) : 0;
            double final = region.Loops ? Math.Floor(end / region.Bars) : 0;
            for (double pass = first; pass <= final; pass++)
            {
                double at = (pass * region.Bars) + local;
                if (at > start + Epsilon && at <= end + Epsilon)
                {
                    int bar = (int)Math.Floor(marker.Bar + Epsilon);
                    output.Markers.Add(new MusicMarkerEvent(Name, marker.Name, bar, marker.Layer));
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
        if (beat == _lastBeat && segment == _lastBeatSegment)
        {
            return;
        }

        _lastBeat = beat;
        _lastBeatSegment = segment;
        MusicPosition position = GetPosition(heard);
        output.Beat = new MusicBeatEvent(Name, position.Bar, position.Beat);
    }

    private enum VoiceKind
    {
        Clip,
        Fill,
        Shot,
    }

    /// <summary>A run of bars: a cue (looping) or bars between cues (played once), counted from 0.</summary>
    private sealed record Region(int Cue, string Name, double Bar, double Bars, bool Loops, MusicCueLeave Leave, MusicCueEnter Enter);

    private sealed record Voice(int Id, VoiceKind Kind, int Layer, int Shot, long Start, long End);

    private sealed record PendingFill(int Layer, string Sound, long Start);

    /// <summary>A region played from a mixer frame, entered a number of bars into it.</summary>
    private sealed class Segment
    {
        public long Start { get; init; }

        public int Region { get; init; }

        public double Entry { get; init; }
    }

    private sealed class Transition
    {
        public int Target { get; init; }

        public long Exit { get; set; }

        /// <summary>Whether any of it was sent, so it can no longer be replaced.</summary>
        public bool Committed { get; set; }

        public List<PendingFill> Fills { get; } = [];
    }

    private sealed class LayerChange
    {
        public int Layer { get; init; }

        public bool On { get; init; }

        public long Line { get; set; }

        public string FillSound { get; set; } = string.Empty;

        public long FillStart { get; set; }

        public bool FillSent { get; set; }
    }

    private sealed class ShotState
    {
        public int Shot { get; init; }

        public int Block { get; init; }

        public long Frame { get; set; }

        /// <summary>Without a tempo, the hours of the clock left until its block.</summary>
        public double HoursLeft { get; set; }

        public double LastHour { get; set; }

        public int Id { get; set; }

        public long EndFrame { get; set; }

        public bool Sent { get; set; }

        public bool Started { get; set; }

        public bool Ended { get; set; }
    }
}
