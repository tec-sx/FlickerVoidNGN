using FlickerVoid.EditorLegacy.Core.Timelines;
using FlickerVoid.EngineLegacy.Audio.Music;

namespace FlickerVoid.EditorLegacy.Core.Music.Arrangements;

/// <summary>
/// Shows an arrangement on the timeline kit (the adapter between the two models): a lane per layer, with a thin lane of its fills
/// under it when it has any, the passes of its clips' files and its markers as items, the cues as regions with keys 1 to 9, and
/// the row that adds a layer, then a lane per shot layer with its blocks and the row that adds one. A layer or shot lane collapsed
/// shows only its name over a thin meter.
/// Bars are counted from 0 on the timeline and from 1 in the file. An arrangement without a tempo lies on the hours of the day.
/// </summary>
public sealed class ArrangementTimeline
{
    public const string ShotTint = "EditorTrack6";

    public const string ShotIcon = "Zap";

    /// <summary>The height of a collapsed lane: its name over a thin meter.</summary>
    public const double CollapsedHeight = 30;

    /// <summary>The fewest pixels a shot's block is drawn across, so one of a short sound on the hours of the day can be picked.</summary>
    public const double BlockMinWidth = 24;

    /// <summary>What a clip without a sound says, until one is picked from its triangle.</summary>
    public const string EmptyLabel = "Empty";

    /// <summary>The height of the row under the layers that adds one, as a click or a sound dropped on it does.</summary>
    public const double AddLaneHeight = 40;

    private const double SecondsPerHour = 3600;

    /// <summary>The shortest a layer's lane gets with Ctrl and the wheel, where its header shows only its name.</summary>
    public const double MinLaneHeight = 56;

    /// <summary>The tallest a layer's lane gets with Ctrl and the wheel.</summary>
    public const double MaxLaneHeight = 240;

    private const int Keys = 9;
    /// <summary>What the ruler says over the bars before the first cue, which play once on the way in.</summary>
    public const string LeadLabel = "once";

    private const int LayerTints = 6;
    private const double HoursInDay = 24;

    private readonly ClipCatalog _catalog;
    private readonly HashSet<MusicLayer> _asked = [];
    private readonly HashSet<object> _collapsed = [];
    private CuePlayState _state = CuePlayState.Stopped;

    public ArrangementTimeline(MusicArrangement arrangement, ClipCatalog catalog, TimeRange? range = null, string path = "")
    {
        Arrangement = arrangement;
        _catalog = catalog;
        Shots = new ShotPlayback(arrangement, path, MeasureLength);
        Timeline = new TimelineViewModel(MakeScale(arrangement, MusicQuantize.Bar), range ?? new TimeRange { Earliest = 0 });
        Refresh();
    }

    public MusicArrangement Arrangement { get; }

    public TimelineViewModel Timeline { get; }

    /// <summary>What the shot layers do in the preview: their queued and playing blocks.</summary>
    public ShotPlayback Shots { get; }

    /// <summary>The empty row under the layers, above the shot layers, whose header adds a layer and where a sound dropped makes one.</summary>
    public TimelineLane AddLane { get; } = new() { Name = "Add layer", Tint = string.Empty, Height = AddLaneHeight };

    /// <summary>The empty row under the shot layers, whose header adds one and where a sound dropped makes one with a block there.</summary>
    public TimelineLane AddShotLane { get; } = new() { Name = "Add Shot Layer", Tint = string.Empty, Height = AddLaneHeight };

    public bool HasGrid => Arrangement.Tempo > 0;

    /// <summary>How tall each layer's lane and header are; Ctrl with the wheel changes it.</summary>
    public double LaneHeight { get; private set; } = TimelineLane.DefaultHeight;

    /// <summary>What drags and clicks snap to; None lets them go anywhere.</summary>
    public MusicQuantize Snap
    {
        get;
        set
        {
            field = value;
            Timeline.Snaps = value != MusicQuantize.None;
            Timeline.Scale = MakeScale(Arrangement, value);
        }
    } = MusicQuantize.Bar;

    public static string LayerTint(int index) => $"EditorTrack{(index % LayerTints) + 1}";

    /// <summary>Makes the layers' lanes taller by turns of the wheel (shorter for turns back), in whole pixels so the headers keep in line.</summary>
    public void ScaleLanes(double notches)
    {
        double scale = Math.Pow(TimeRange.ZoomPerStep, notches);
        double height = Math.Clamp(LaneHeight * scale, MinLaneHeight, MaxLaneHeight);
        LaneHeight = Math.Round(height);
        foreach (TimelineLane lane in Timeline.Lanes)
        {
            if (lane.Source is MusicLayer or MusicShot)
            {
                lane.Height = HeightOf(lane.Source);
            }
        }

        Timeline.Invalidate();
    }

    /// <summary>Whether a layer's or a shot layer's lane is collapsed to its name over a thin meter.</summary>
    public bool IsCollapsed(object? source) => source is not null && _collapsed.Contains(source);

    public void SetCollapsed(object source, bool collapsed)
    {
        if (collapsed)
        {
            _collapsed.Add(source);
        }
        else
        {
            _collapsed.Remove(source);
        }

        Refresh();
    }

    /// <summary>Lays the arrangement out again after it changed, keeping what was selected.</summary>
    public void Refresh()
    {
        HashSet<object> selected = [.. Timeline.SelectedItems.Select(item => item.Source).OfType<object>()];
        object? region = Timeline.SelectedRegion?.Source;
        Timeline.Scale = MakeScale(Arrangement, Snap);
        Timeline.CanCreateRegions = HasGrid;
        Timeline.RegionsOverlap = false;
        Timeline.LeadLabel = HasGrid ? LeadLabel : null;
        Timeline.Lanes.Clear();
        for (int index = 0; index < Arrangement.Layers.Count; index++)
        {
            TimelineLane lane = MakeLane(Arrangement.Layers[index], index);
            Timeline.Lanes.Add(lane);
        }

        AddMarkers();
        Timeline.Lanes.Add(AddLane);
        foreach (MusicShot shot in Arrangement.Shots)
        {
            TimelineLane lane = MakeShotLane(shot);
            Timeline.Lanes.Add(lane);
        }

        Timeline.Lanes.Add(AddShotLane);

        Timeline.Regions.Clear();
        for (int index = 0; index < Arrangement.Cues.Count; index++)
        {
            TimelineRegion made = MakeRegion(Arrangement.Cues[index], index);
            made.IsSelected = ReferenceEquals(made.Source, region);
            Timeline.Regions.Add(made);
        }

        foreach (TimelineRow row in Timeline.GetRows())
        {
            foreach (TimelineItem item in row.Lane.Items)
            {
                item.IsSelected = item.Source is not null && selected.Contains(item.Source);
            }
        }

        ShowPlaying(_state);
    }

    /// <summary>Marks the cue heard live and the one a change waits for queued, with the bars left, the fills that play next and the layers on request left off.</summary>
    public void ShowPlaying(CuePlayState state)
    {
        _state = state;
        foreach (TimelineRegion region in Timeline.Regions)
        {
            MusicCue cue = (MusicCue)region.Source!;
            region.State = RegionState.Idle;
            region.Note = null;
            if (IsNamed(cue, state.Live))
            {
                region.State = RegionState.Live;
                region.Note = "playing";
            }
            else if (IsNamed(cue, state.Queued))
            {
                region.State = RegionState.Queued;
                string wait = state.DescribeWait();
                region.Note = wait.Length > 0 ? $"starts {wait}" : "queued";
            }
        }

        ShowShots();
        foreach (TimelineRow row in Timeline.GetRows())
        {
            if (row.Lane.Source is MusicShot)
            {
                continue;
            }

            MusicLayer? layer = LayerOf(row.Lane);
            bool off = layer is not null && state.Live is not null && layer.IsRequested && !_asked.Contains(layer);
            foreach (TimelineItem item in row.Lane.Items)
            {
                item.IsDimmed = off && item.Source is ClipPass or MusicFill;
                item.IsQueued = row.Lane.Source is LayerFills fills && item.Source is MusicFill fill && PlaysNext(fills.Layer, fill, state);
            }
        }

        Timeline.Invalidate();
    }

    /// <summary>
    /// Marks the block each shot layer has queued, which pulses, and fills the blocks playing by the share played; says whether any
    /// block looks different.
    /// </summary>
    public bool ShowShots()
    {
        bool changed = false;
        foreach (TimelineLane lane in Timeline.Lanes)
        {
            if (lane.Source is not MusicShot)
            {
                continue;
            }

            foreach (TimelineItem item in lane.Items)
            {
                if (item.Source is ShotBlock block)
                {
                    int index = block.Shot.Blocks.IndexOf(block.Block);
                    bool queued = Shots.IsQueued(block.Shot, index);
                    double progress = Shots.GetProgress(block.Shot, index);
                    changed |= queued != item.IsQueued || !progress.Equals(item.Progress);
                    item.IsQueued = queued;
                    item.Progress = progress;
                }
            }
        }

        return changed;
    }

    /// <summary>Notes whether a layer played on request is asked for, so its clips show off (dimmed) while playing without it.</summary>
    public void ShowAsked(MusicLayer layer, bool on)
    {
        if (on)
        {
            _asked.Add(layer);
        }
        else
        {
            _asked.Remove(layer);
        }

        ShowPlaying(_state);
    }

    private static MusicLayer? LayerOf(TimelineLane lane)
    {
        if (lane.Source is LayerFills fills)
        {
            return fills.Layer;
        }

        return lane.Source as MusicLayer;
    }

    /// <summary>The cue whose bars hold a time of the timeline, or null.</summary>
    public MusicCue? FindCueAt(double time)
    {
        foreach (MusicCue cue in Arrangement.Cues)
        {
            double start = cue.Bar - 1;
            if (time >= start && time < start + cue.Bars)
            {
                return cue;
            }
        }

        return null;
    }

    /// <summary>The peaks of a sound file's waveform, as its clips draw them; null when it can't be read.</summary>
    public float[]? FindPeaks(string sound) => _catalog.Find(sound)?.Peaks;

    /// <summary>A sound's length in whole bars of the arrangement (at least one), stretched by the layer's tempo; null when it can't be read.</summary>
    public double? MeasureBars(MusicLayer layer, string sound)
    {
        ClipInfo? info = _catalog.Find(sound);
        if (info is null || !HasGrid)
        {
            return null;
        }

        double stretch = layer.Tempo > 0 ? layer.Tempo / Arrangement.Tempo : 1;
        double barSeconds = 60 / Arrangement.Tempo * Arrangement.BeatsPerBar;
        double bars = Math.Round(info.Seconds * stretch / barSeconds);
        return Math.Max(1, bars);
    }

    /// <summary>A sound's length in units of the timeline as it plays once: bars, or hours without a tempo; null when it can't be read.</summary>
    public double? MeasureLength(string sound)
    {
        ClipInfo? info = _catalog.Find(sound);
        if (info is null)
        {
            return null;
        }

        if (!HasGrid)
        {
            return info.Seconds / SecondsPerHour;
        }

        double barSeconds = 60 / Arrangement.Tempo * Arrangement.BeatsPerBar;
        return info.Seconds / barSeconds;
    }

    /// <summary>Whether a layer has a clip in a cue's bars.</summary>
    public static bool SoundsIn(MusicLayer layer, MusicCue cue)
    {
        double start = cue.Bar;
        double end = cue.Bar + cue.Bars;
        return layer.Clips.Any(clip => clip.Bar < end && clip.Bar + clip.Bars > start);
    }

    private static ITimeScale MakeScale(MusicArrangement arrangement, MusicQuantize snap)
    {
        if (arrangement.Tempo > 0)
        {
            double step = MusicGrid.GetUnit(arrangement, snap);
            return new BarScale(arrangement.BeatsPerBar, arrangement.PhraseBars, step);
        }

        return new HourScale();
    }

    private static bool IsNamed(MusicCue cue, string? name) => name is not null && string.Equals(cue.Name, name, StringComparison.OrdinalIgnoreCase);

    private bool PlaysNext(MusicLayer layer, MusicFill fill, CuePlayState state)
    {
        MusicCue? live = Arrangement.Cues.FirstOrDefault(cue => IsNamed(cue, state.Live));
        MusicCue? queued = Arrangement.Cues.FirstOrDefault(cue => IsNamed(cue, state.Queued));
        if (queued is null)
        {
            return false;
        }

        bool before = live is not null && SoundsIn(layer, live);
        bool after = SoundsIn(layer, queued);
        if (fill.Kind == MusicFillKind.In)
        {
            return IsNamed(queued, fill.Cue) && after && !before;
        }

        return live is not null && IsNamed(live, fill.Cue) && before && !after;
    }

    private TimelineLane MakeLane(MusicLayer layer, int index)
    {
        TimelineLane lane = new()
        {
            Source = layer,
            Name = layer.Name.Length > 0 ? layer.Name : "Layer",
            Icon = layer.Icon.Length > 0 ? layer.Icon : null,
            Tint = LayerTint(index),
            Height = HeightOf(layer),
        };

        foreach (MusicClip clip in layer.Clips)
        {
            AddPasses(lane, layer, clip);
        }

        if (HasGrid && layer.Fills.Count > 0)
        {
            TimelineLane fills = new()
            {
                Source = new LayerFills(layer),
                Name = "fills",
                Icon = "CornerDownRight",
                Tint = lane.Tint,
                Height = TimelineLane.SubHeight,
                IsRaised = true,
            };
            AddFills(fills, layer);
            lane.Children.Add(fills);
        }

        return lane;
    }

    private void AddPasses(TimelineLane lane, MusicLayer layer, MusicClip clip)
    {
        if (layer.Scatters)
        {
            AddScatterRegion(lane, layer, clip);
            return;
        }

        string name = Path.GetFileNameWithoutExtension(clip.Sound);
        float[]? peaks = _catalog.Find(clip.Sound)?.Peaks;
        if (clip.Sound.Length == 0)
        {
            name = EmptyLabel;
        }

        if (!HasGrid)
        {
            lane.Items.Add(new TimelineItem { Source = new ClipPass(layer, clip, 0, HoursInDay), Start = 0, Length = HoursInDay, Label = name, Look = peaks, CanMove = false });
            return;
        }

        double fileBars = MeasureBars(layer, clip.Sound) ?? clip.Bars;
        string first = clip.Sound.Length == 0 ? name : $"{name} · {DescribeBars(fileBars)}";
        double start = clip.Bar - 1;
        double end = start + clip.Bars;
        int pass = 0;
        for (double at = start; at < end - 1e-6; at += fileBars, pass++)
        {
            double length = Math.Min(fileBars, end - at);
            bool last = at + fileBars >= end - 1e-6;
            lane.Items.Add(new TimelineItem
            {
                Source = new ClipPass(layer, clip, pass, fileBars),
                Kind = TimelineKinds.Clip,
                Start = at,
                Length = length,
                Label = pass == 0 ? first : null,
                IsRepeat = pass > 0,
                HasChoices = true,
                CanResize = last,
                WholeStart = start,
                Look = peaks,
                LookShare = length / fileBars,
            });
        }
    }

    private double HeightOf(object source) => IsCollapsed(source) ? CollapsedHeight : LaneHeight;

    /// <summary>A shot layer's lane: a block per place it may play, as long as its sound and named after it.</summary>
    private TimelineLane MakeShotLane(MusicShot shot)
    {
        TimelineLane lane = new()
        {
            Source = shot,
            Name = shot.Name.Length > 0 ? shot.Name : Path.GetFileNameWithoutExtension(shot.Sound),
            Icon = ShotIcon,
            Tint = ShotTint,
            Height = HeightOf(shot),
        };

        double length = MeasureLength(shot.Sound) ?? 1;
        foreach (MusicShotBlock block in shot.Blocks)
        {
            lane.Items.Add(new TimelineItem
            {
                Source = new ShotBlock(shot, block),
                Kind = TimelineKinds.Shot,
                Start = block.Bar - 1,
                Length = length,
                MinWidth = BlockMinWidth,
            });
        }

        return lane;
    }

    /// <summary>A scatter layer's clip as the region it scatters in: a plain block named after the layer, moved and resized whole.</summary>
    private static void AddScatterRegion(TimelineLane lane, MusicLayer layer, MusicClip clip)
    {
        lane.Items.Add(new TimelineItem
        {
            Source = new ClipPass(layer, clip, 0, clip.Bars),
            Kind = TimelineKinds.Clip,
            Start = clip.Bar - 1,
            Length = clip.Bars,
            Label = lane.Name,
            CanResize = true,
        });
    }

    private void AddFills(TimelineLane lane, MusicLayer layer)
    {
        foreach (MusicFill fill in layer.Fills)
        {
            MusicCue? cue = Arrangement.Cues.FirstOrDefault(each => IsNamed(each, fill.Cue));
            if (cue is null)
            {
                continue;
            }

            double bars = MeasureBars(layer, fill.Sound) ?? 1;
            double start = cue.Bar - 1 - bars;
            string label = "Fill-in";
            if (fill.Kind == MusicFillKind.Out)
            {
                start = cue.Bar - 1 + cue.Bars;
                label = "Fill-out";
            }

            lane.Items.Add(new TimelineItem
            {
                Source = fill,
                Kind = TimelineKinds.Fill,
                Start = start,
                Length = bars,
                Label = label,
                CanMove = false,
            });
        }
    }

    private void AddMarkers()
    {
        if (Timeline.Lanes.Count == 0)
        {
            return;
        }

        foreach (MusicMarker marker in Arrangement.Markers)
        {
            TimelineLane? own = Timeline.Lanes.FirstOrDefault(each => each.Source is MusicLayer layer && marker.Layer.Length > 0 && string.Equals(layer.Name, marker.Layer, StringComparison.OrdinalIgnoreCase));
            bool hollow = own?.Source is MusicLayer kept && !kept.Clips.Any(clip => marker.Bar >= clip.Bar - 1e-6 && marker.Bar < clip.Bar + clip.Bars - 1e-6);
            TimelineLane lane = own ?? Timeline.Lanes[0];
            lane.Items.Add(new TimelineItem { Source = marker, Kind = TimelineKinds.Marker, Start = marker.Bar - 1, Label = marker.Name, IsHollow = hollow });
        }
    }

    private static TimelineRegion MakeRegion(MusicCue cue, int index)
    {
        CueColor color = CuePalette.Nearest(cue.Color);
        return new TimelineRegion
        {
            Source = cue,
            Start = cue.Bar - 1,
            Length = cue.Bars,
            Name = cue.Name,
            Tint = color.ThemeKey,
            Key = index < Keys ? (index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture) : null,
        };
    }

    /// <summary>Bars as the lanes write them: "1 bar", "4 bars".</summary>
    public static string DescribeBars(double bars)
    {
        if (Math.Abs(bars - 1) < 1e-6)
        {
            return "1 bar";
        }

        return $"{bars:0.##} bars";
    }
}
