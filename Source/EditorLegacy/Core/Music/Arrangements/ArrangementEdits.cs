using FlickerVoid.EditorLegacy.Core.Timelines;
using FlickerVoid.EditorLegacy.Core.Undo;
using FlickerVoid.EngineLegacy.Audio.Music;

namespace FlickerVoid.EditorLegacy.Core.Music.Arrangements;

/// <summary>
/// Turns the timeline's edits into changes of the arrangement, each checked first: cues are made, resized and moved without
/// covering their neighbours (a moved cue takes its clips and markers along), clips move and resize by any of their passes, a
/// section of a loop is deleted or given another sound alone, and what is deleted goes, a cue that holds clips only after asking.
/// A drag is one undo step; every change is reported to the owner.
/// </summary>
public sealed class ArrangementEdits : ITimelineEditor
{
    private const double MinBars = 0.25;

    /// <summary>How long a scatter region is when added on the hours of the day.</summary>
    private const double ScatterHours = 6;

    private const double HoursInDay = 24;

    /// <summary>The step a block is put on without a tempo: a quarter of an hour.</summary>
    private const double HourStep = 0.25;

    private const double Epsilon = 1e-6;

    private readonly ArrangementTimeline _timeline;
    private readonly Action _edited;
    private readonly UndoHistory? _history;
    private readonly IArrangementPrompts? _prompts;
    private bool _grouping;
    private (MusicCue Cue, double Bar)? _moving;

    public ArrangementEdits(ArrangementTimeline timeline, Action edited, UndoHistory? history = null, IArrangementPrompts? prompts = null)
    {
        _timeline = timeline;
        _edited = edited;
        _history = history;
        _prompts = prompts;
    }

    private MusicArrangement Arrangement => _timeline.Arrangement;

    public void Apply(TimelineChange change)
    {
        switch (change.Kind)
        {
            case TimelineChangeKind.CreateRegion:
                AddCue(change.Start, change.Length);
                break;
            case TimelineChangeKind.MoveRegion when change.Region?.Source is MusicCue cue:
                BeginDrag("Move cue");
                MoveCue(cue, change.Start);
                break;
            case TimelineChangeKind.ResizeRegion when change.Region?.Source is MusicCue cue:
                BeginDrag("Resize cue");
                ResizeCue(cue, change.Start, change.Length);
                break;
            case TimelineChangeKind.DeleteRegion when change.Region?.Source is MusicCue cue:
                _ = DeleteCueAsking(cue);
                break;
            case TimelineChangeKind.MoveItem:
                BeginDrag("Move");
                MoveItem(change);
                break;
            case TimelineChangeKind.ResizeItem when change.Item?.Source is ClipPass { Layer.Scatters: true } region:
                BeginDrag("Resize region");
                region.Clip.Bar = Math.Max(0, change.Start) + 1;
                region.Clip.Bars = Math.Max(MinBars, change.Length);
                Changed();
                break;
            case TimelineChangeKind.ResizeItem when change.Item?.Source is ClipPass pass:
                BeginDrag("Resize clip");
                pass.Clip.Bars = Math.Max(MinBars, change.Start + change.Length - (pass.Clip.Bar - 1));
                Changed();
                break;
            case TimelineChangeKind.DeleteItem when change.Item is { } item:
                DeleteItem(item);
                break;
            case TimelineChangeKind.DeleteWhole when change.Item?.Source is ClipPass pass:
                pass.Layer.Clips.Remove(pass.Clip);
                Changed();
                break;
            case TimelineChangeKind.DeleteWhole when change.Item is { } item:
                DeleteItem(item);
                break;
        }
    }

    public void Complete()
    {
        _moving = null;
        if (_grouping)
        {
            _grouping = false;
            _history?.EndGroup();
        }
    }

    /// <summary>Makes a cue over the bars given, cut short at the next cue; refused where a cue already is. It is selected.</summary>
    public MusicCue? AddCue(double start, double length)
    {
        double from = Math.Max(0, start);
        if (_timeline.FindCueAt(from) is not null)
        {
            return null;
        }

        double to = from + Math.Max(length, 1);
        foreach (MusicCue other in Arrangement.Cues)
        {
            double otherStart = other.Bar - 1;
            if (otherStart >= from)
            {
                to = Math.Min(to, otherStart);
            }
        }

        if (to - from < MinBars)
        {
            return null;
        }

        CueColor color = CuePalette.ForNew(Arrangement.Cues.Select(cue => cue.Color).ToList());
        MusicCue made = new() { Name = $"Cue {Arrangement.Cues.Count + 1}", Bar = from + 1, Bars = to - from, Color = color.Value };
        Arrangement.Cues.Add(made);
        Arrangement.Cues.Sort((a, b) => a.Bar.CompareTo(b.Bar));
        Changed();
        TimelineRegion? region = _timeline.Timeline.Regions.FirstOrDefault(each => ReferenceEquals(each.Source, made));
        _timeline.Timeline.SelectRegion(region);
        return made;
    }

    /// <summary>Removes a cue, asking first what happens to its clips when it holds any.</summary>
    public async Task DeleteCueAsking(MusicCue cue)
    {
        int clips = CountClips(cue);
        if (clips == 0 || _prompts is null)
        {
            DeleteCue(cue, removeClips: false);
            return;
        }

        CueDeleteChoice choice = await _prompts.AskDeleteCue(cue.Name, clips);
        if (choice == CueDeleteChoice.Cancel)
        {
            return;
        }

        DeleteCue(cue, choice == CueDeleteChoice.RemoveClips);
    }

    /// <summary>Removes a cue and its fills; its clips stay as bars that play once, or go with it.</summary>
    public void DeleteCue(MusicCue cue, bool removeClips)
    {
        if (removeClips)
        {
            foreach (MusicLayer layer in Arrangement.Layers)
            {
                layer.Clips.RemoveAll(clip => IsInside(cue, clip.Bar));
            }

            foreach (MusicShot shot in Arrangement.Shots)
            {
                shot.Blocks.RemoveAll(block => IsInside(cue, block.Bar));
            }
        }

        foreach (MusicLayer layer in Arrangement.Layers)
        {
            layer.Fills.RemoveAll(fill => string.Equals(fill.Cue, cue.Name, StringComparison.OrdinalIgnoreCase));
        }

        Arrangement.Cues.Remove(cue);
        Changed();
    }

    /// <summary>Puts a sound on a layer as a clip from the bar it was dropped on, as long as its file, cut to the cue it was dropped in.</summary>
    public MusicClip DropClip(MusicLayer layer, string sound, double time)
    {
        double start = Math.Max(0, Math.Floor(time));
        double bars = _timeline.MeasureBars(layer, sound) ?? 4;
        double end = start + bars;
        if (_timeline.FindCueAt(time) is { } cue)
        {
            start = Math.Max(start, cue.Bar - 1);
            end = Math.Min(end, cue.Bar - 1 + cue.Bars);
        }

        MusicClip clip = new() { Sound = sound, Bar = start + 1, Bars = Math.Max(MinBars, end - start) };
        layer.Clips.Add(clip);
        Changed();
        return clip;
    }

    /// <summary>
    /// Gives one section of a loop another sound, keeping its bars: a shorter sound repeats to fill them, a longer one is cut, and
    /// the sections before and after keep theirs, so the sounds play one after another. A clip of one section is changed in place;
    /// an empty one takes the sound's whole length, up to the next clip. Returns the clip that plays the section now.
    /// </summary>
    public MusicClip SwapSound(ClipPass pass, string sound)
    {
        MusicClip clip = pass.Clip;
        double start = clip.Bar - 1;
        double end = start + clip.Bars;
        if (pass.Start <= start + Epsilon && pass.End >= end - Epsilon)
        {
            if (clip.Sound.Length == 0)
            {
                double bars = _timeline.MeasureBars(pass.Layer, sound) ?? clip.Bars;
                double next = FindNextStart(pass.Layer, start, clip);
                double fits = Math.Min(bars, next - start);
                clip.Bars = Math.Max(MinBars, fits);
            }

            clip.Sound = sound;
            Changed();
            return clip;
        }

        double from = pass.Start;
        double to = pass.End;
        CutOut(pass.Layer, from, to);
        MusicClip made = new() { Sound = sound, Bar = from + 1, Bars = to - from };
        pass.Layer.Clips.Add(made);
        pass.Layer.Clips.Sort((first, second) => first.Bar.CompareTo(second.Bar));
        Changed();
        return made;
    }

    /// <summary>
    /// Puts an empty clip of one bar on a layer from the beat at a time, cut short at the next clip, and selects it; refused where a
    /// clip already plays. Its triangle then lists the sounds to pick from. On a scatter layer it adds a region instead.
    /// </summary>
    public MusicClip? AddEmptyClip(MusicLayer layer, double time)
    {
        if (layer.Scatters)
        {
            return AddScatterRegion(layer, time);
        }

        if (!_timeline.HasGrid)
        {
            return null;
        }

        double beat = 1.0 / Math.Max(Arrangement.BeatsPerBar, 1);
        double beats = Math.Floor((time / beat) + Epsilon);
        double start = Math.Max(0, beats * beat);
        bool covered = layer.Clips.Any(clip => start >= clip.Bar - 1 - Epsilon && start < clip.Bar - 1 + clip.Bars - Epsilon);
        if (covered)
        {
            return null;
        }

        double next = FindNextStart(layer, start, null);
        double bars = Math.Min(1, next - start);
        if (bars < MinBars - Epsilon)
        {
            return null;
        }

        MusicClip made = new() { Sound = string.Empty, Bar = start + 1, Bars = bars };
        layer.Clips.Add(made);
        layer.Clips.Sort((first, second) => first.Bar.CompareTo(second.Bar));
        Changed();
        TimelineItem? item = _timeline.Timeline.GetRows()
            .SelectMany(row => row.Lane.Items)
            .FirstOrDefault(each => each.Source is ClipPass pass && ReferenceEquals(pass.Clip, made));
        _timeline.Timeline.Select(item);
        return made;
    }

    /// <summary>
    /// Puts a region where a scatter layer scatters from the bar clicked (the hour without a tempo), a phrase long (six hours, up to
    /// midnight), cut short at its next region, and selects it; refused where one already is.
    /// </summary>
    public MusicClip? AddScatterRegion(MusicLayer layer, double time)
    {
        double bar = Math.Floor(time + Epsilon);
        double start = Math.Max(0, bar);
        bool covered = layer.Clips.Any(clip => start >= clip.Bar - 1 - Epsilon && start < clip.Bar - 1 + clip.Bars - Epsilon);
        if (covered)
        {
            return null;
        }

        double length = Math.Max(Arrangement.PhraseBars, 1);
        double end = double.PositiveInfinity;
        if (!_timeline.HasGrid)
        {
            length = ScatterHours;
            end = HoursInDay;
        }

        double next = FindNextStart(layer, start, null);
        double limit = Math.Min(next, end);
        double bars = Math.Min(length, limit - start);
        if (bars < MinBars - Epsilon)
        {
            return null;
        }

        MusicClip made = new() { Sound = string.Empty, Bar = start + 1, Bars = bars };
        layer.Clips.Add(made);
        layer.Clips.Sort((first, second) => first.Bar.CompareTo(second.Bar));
        Changed();
        TimelineItem? item = _timeline.Timeline.GetRows()
            .SelectMany(row => row.Lane.Items)
            .FirstOrDefault(each => each.Source is ClipPass pass && ReferenceEquals(pass.Clip, made));
        _timeline.Timeline.Select(item);
        return made;
    }

    /// <summary>
    /// Puts a block on a shot layer from the beat at a time (the quarter hour without a tempo) and selects it; refused where a block
    /// already starts or past the day's end.
    /// </summary>
    public MusicShotBlock? AddShotBlock(MusicShot shot, double time)
    {
        double step = _timeline.HasGrid ? 1.0 / Math.Max(Arrangement.BeatsPerBar, 1) : HourStep;
        double steps = Math.Floor((time / step) + Epsilon);
        double start = Math.Max(0, steps * step);
        bool taken = shot.Blocks.Any(block => Math.Abs(block.Bar - 1 - start) < Epsilon);
        if (taken || (!_timeline.HasGrid && start >= HoursInDay - Epsilon))
        {
            return null;
        }

        MusicShotBlock made = new() { Bar = start + 1 };
        shot.Blocks.Add(made);
        shot.Blocks.Sort((first, second) => first.Bar.CompareTo(second.Bar));
        Changed();
        TimelineItem? item = _timeline.Timeline.GetRows()
            .SelectMany(row => row.Lane.Items)
            .FirstOrDefault(each => each.Source is ShotBlock block && ReferenceEquals(block.Block, made));
        _timeline.Timeline.Select(item);
        return made;
    }

    /// <summary>The shot layer of a sound file, made with no blocks and named after the file when the arrangement has none.</summary>
    public MusicShot AddShotLayer(string sound)
    {
        MusicShot? own = Arrangement.Shots.FirstOrDefault(shot => string.Equals(shot.Sound, sound, StringComparison.OrdinalIgnoreCase));
        if (own is not null)
        {
            return own;
        }

        string name = Path.GetFileNameWithoutExtension(sound);
        string unique = name;
        for (int number = 2; Arrangement.Shots.Any(shot => string.Equals(shot.Name, unique, StringComparison.OrdinalIgnoreCase)); number++)
        {
            unique = $"{name} {number}";
        }

        MusicShot made = new() { Name = unique, Sound = sound };
        Arrangement.Shots.Add(made);
        Changed();
        return made;
    }

    /// <summary>
    /// A region over the whole arrangement, which a layer turned to scatter starts with: the day without a tempo, else up to the end
    /// of its last cue or clip, or a phrase in an empty one.
    /// </summary>
    public MusicClip MakeWholeRegion()
    {
        if (!_timeline.HasGrid)
        {
            return new MusicClip { Bar = 1, Bars = HoursInDay };
        }

        double end = 0;
        foreach (MusicCue cue in Arrangement.Cues)
        {
            end = Math.Max(end, cue.Bar - 1 + cue.Bars);
        }

        foreach (MusicLayer layer in Arrangement.Layers)
        {
            foreach (MusicClip clip in layer.Clips)
            {
                end = Math.Max(end, clip.Bar - 1 + clip.Bars);
            }
        }

        if (end <= 0)
        {
            end = Math.Max(Arrangement.PhraseBars, 1);
        }

        return new MusicClip { Bar = 1, Bars = end };
    }

    /// <summary>Gives a layer a fill at the cue edge nearest the drop: a fill-in at a cue's start, a fill-out at its end; null without cues.</summary>
    public MusicFill? DropFill(MusicLayer layer, string sound, double time)
    {
        (MusicCue? nearest, MusicFillKind kind) = FindFillEdge(time);
        if (nearest is null)
        {
            return null;
        }

        MusicFill? fill = layer.Fills.FirstOrDefault(each => each.Kind == kind && string.Equals(each.Cue, nearest.Name, StringComparison.OrdinalIgnoreCase));
        if (fill is null)
        {
            fill = new MusicFill { Cue = nearest.Name, Kind = kind };
            layer.Fills.Add(fill);
        }

        fill.Sound = sound;
        Changed();
        return fill;
    }

    /// <summary>
    /// The cue edge a fill dropped at a time belongs to: the cue whose bar before it holds the time (a fill-in), else the cue whose
    /// bar after it does (a fill-out), else the nearest edge.
    /// </summary>
    private (MusicCue? Cue, MusicFillKind Kind) FindFillEdge(double time)
    {
        foreach (MusicCue cue in Arrangement.Cues)
        {
            double start = cue.Bar - 1;
            if (time >= start - 1 && time < start)
            {
                return (cue, MusicFillKind.In);
            }
        }

        foreach (MusicCue cue in Arrangement.Cues)
        {
            double end = cue.Bar - 1 + cue.Bars;
            if (time >= end && time < end + 1)
            {
                return (cue, MusicFillKind.Out);
            }
        }

        MusicCue? nearest = null;
        MusicFillKind kind = MusicFillKind.In;
        double distance = double.MaxValue;
        foreach (MusicCue cue in Arrangement.Cues)
        {
            double start = cue.Bar - 1;
            double end = start + cue.Bars;
            if (Math.Abs(time - start) < distance)
            {
                distance = Math.Abs(time - start);
                nearest = cue;
                kind = MusicFillKind.In;
            }

            if (Math.Abs(time - end) < distance)
            {
                distance = Math.Abs(time - end);
                nearest = cue;
                kind = MusicFillKind.Out;
            }
        }

        return (nearest, kind);
    }

    /// <summary>Places a marker at a time of the timeline, on a layer or the whole arrangement.</summary>
    public MusicMarker AddMarker(double time, MusicLayer? layer)
    {
        MusicMarker marker = new() { Name = $"Marker {Arrangement.Markers.Count + 1}", Bar = Math.Max(0, time) + 1, Layer = layer?.Name ?? string.Empty };
        Arrangement.Markers.Add(marker);
        Changed();
        return marker;
    }

    private void MoveCue(MusicCue cue, double start)
    {
        _moving ??= (cue, cue.Bar);
        double length = cue.Bars;
        double earliest = 0;
        double latest = double.MaxValue;
        foreach (MusicCue other in Arrangement.Cues)
        {
            if (ReferenceEquals(other, cue))
            {
                continue;
            }

            double otherStart = other.Bar - 1;
            double otherEnd = otherStart + other.Bars;
            if (otherEnd <= cue.Bar - 1 + 1e-6)
            {
                earliest = Math.Max(earliest, otherEnd);
            }
            else
            {
                latest = Math.Min(latest, otherStart - length);
            }
        }

        double clamped = Math.Clamp(start, earliest, Math.Max(earliest, latest));
        double shift = clamped + 1 - cue.Bar;
        if (Math.Abs(shift) < 1e-9)
        {
            return;
        }

        foreach (MusicLayer layer in Arrangement.Layers)
        {
            foreach (MusicClip clip in layer.Clips.Where(clip => IsInside(cue, clip.Bar)))
            {
                clip.Bar += shift;
            }
        }

        foreach (MusicMarker marker in Arrangement.Markers.Where(marker => IsInside(cue, marker.Bar)))
        {
            marker.Bar += shift;
        }

        foreach (MusicShotBlock block in Arrangement.Shots.SelectMany(shot => shot.Blocks).Where(block => IsInside(cue, block.Bar)))
        {
            block.Bar += shift;
        }

        cue.Bar += shift;
        Changed();
    }

    private void ResizeCue(MusicCue cue, double start, double length)
    {
        double from = Math.Max(0, start);
        double to = from + length;
        foreach (MusicCue other in Arrangement.Cues)
        {
            if (ReferenceEquals(other, cue))
            {
                continue;
            }

            double otherStart = other.Bar - 1;
            double otherEnd = otherStart + other.Bars;
            if (otherEnd <= cue.Bar - 1 + 1e-6)
            {
                from = Math.Max(from, otherEnd);
            }
            else
            {
                to = Math.Min(to, otherStart);
            }
        }

        if (to - from < MinBars)
        {
            return;
        }

        cue.Bar = from + 1;
        cue.Bars = to - from;
        Changed();
    }

    private void MoveItem(TimelineChange change)
    {
        switch (change.Item?.Source)
        {
            case ClipPass pass:
                pass.Clip.Bar = Math.Max(0, change.Start - (pass.Pass * pass.FileBars)) + 1;
                Changed();
                break;
            case MusicMarker marker:
                marker.Bar = Math.Max(0, change.Start) + 1;
                Changed();
                break;
            case ShotBlock block:
                double latest = _timeline.HasGrid ? double.MaxValue : HoursInDay - HourStep;
                block.Block.Bar = Math.Clamp(change.Start, 0, latest) + 1;
                Changed();
                break;
        }
    }

    private void DeleteItem(TimelineItem item)
    {
        switch (item.Source)
        {
            case ClipPass pass:
                double from = pass.Start;
                double to = pass.End;
                CutOut(pass.Layer, from, to);
                break;
            case MusicFill fill:
                foreach (MusicLayer layer in Arrangement.Layers)
                {
                    layer.Fills.Remove(fill);
                }

                break;
            case MusicMarker marker:
                Arrangement.Markers.Remove(marker);
                break;
            case ShotBlock block:
                block.Shot.Blocks.Remove(block.Block);
                break;
            default:
                return;
        }

        Changed();
    }

    /// <summary>
    /// Cuts the bars between two times out of a layer's clips: a clip over them keeps what lies before, and what lies after becomes
    /// a clip of its own from the cut's end, its file starting there as its pass did.
    /// </summary>
    private static void CutOut(MusicLayer layer, double from, double to)
    {
        List<MusicClip> clips = [.. layer.Clips];
        foreach (MusicClip clip in clips)
        {
            double start = clip.Bar - 1;
            double end = start + clip.Bars;
            if (end <= from + Epsilon || start >= to - Epsilon)
            {
                continue;
            }

            if (end > to + Epsilon)
            {
                layer.Clips.Add(new MusicClip { Sound = clip.Sound, Bar = to + 1, Bars = end - to });
            }

            if (start < from - Epsilon)
            {
                clip.Bars = from - start;
            }
            else
            {
                layer.Clips.Remove(clip);
            }
        }

        layer.Clips.Sort((first, second) => first.Bar.CompareTo(second.Bar));
    }

    /// <summary>Where the first clip of a layer after a time starts, leaving one out, or no end when none does.</summary>
    private static double FindNextStart(MusicLayer layer, double time, MusicClip? except)
    {
        double next = double.PositiveInfinity;
        foreach (MusicClip clip in layer.Clips)
        {
            double start = clip.Bar - 1;
            if (!ReferenceEquals(clip, except) && start > time + Epsilon)
            {
                next = Math.Min(next, start);
            }
        }

        return next;
    }

    private void BeginDrag(string name)
    {
        if (!_grouping && _history is not null)
        {
            _grouping = true;
            _history.BeginGroup(name);
        }
    }

    /// <summary>Whether a bar of the file (from 1) lies in a cue, by where the cue was when a move of it began.</summary>
    private bool IsInside(MusicCue cue, double bar)
    {
        double start = cue.Bar;
        if (_moving is { } moving && ReferenceEquals(moving.Cue, cue))
        {
            double moved = cue.Bar - moving.Bar;
            start = moving.Bar + moved;
        }

        return bar >= start - 1e-6 && bar < start + cue.Bars - 1e-6;
    }

    private int CountClips(MusicCue cue) => Arrangement.Layers.Sum(layer => layer.Clips.Count(clip => IsInside(cue, clip.Bar)));

    private void Changed()
    {
        _edited();
        _timeline.Refresh();
    }
}
