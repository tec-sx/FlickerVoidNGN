using System.Globalization;

using FlickerVoid.Editor.Core.Timelines;
using FlickerVoid.Engine.Audio.Music;

namespace FlickerVoid.Editor.Core.Music;

/// <summary>
/// The Shots lane under the layers, outside the loop: a view of the shots the preview fires, fed by the sequencer's shot events. A
/// queued shot pulses at the line it waits for; a playing one is drawn from the bar it started on and fills as it plays, carried on
/// from the loop's start when the loop wraps under it; shots at once stack in up to three rows. Nothing on it is stored or edited.
/// </summary>
public sealed class ShotLaneViewModel
{
    public const string Tint = "EditorTrack6";

    public const double Height = 40;

    public const int MostRows = 3;

    /// <summary>The fewest pixels a shot is drawn across, so one of a few seconds on the hours of the day reads.</summary>
    public const double MinWidth = 88;

    /// <summary>The least step back of the playhead between ticks taken for a wrap of the loop, in bars.</summary>
    public const double WrapJump = 0.25;

    private readonly MusicArrangement _arrangement;
    private readonly string _path;
    private readonly Func<string, float[]?> _peaks;
    private readonly Func<string, double?> _measure;
    private readonly List<Run> _runs = [];
    private double _last = double.NaN;

    /// <param name="measure">A sound's length in units of the timeline, for the shots the music tells no length of (without a tempo).</param>
    public ShotLaneViewModel(MusicArrangement arrangement, string path, Func<string, float[]?>? peaks = null, Func<string, double?>? measure = null)
    {
        _arrangement = arrangement;
        _path = path;
        _peaks = peaks ?? (_ => null);
        _measure = measure ?? (_ => null);
        Lane = new TimelineLane
        {
            Source = this,
            Name = "Shots",
            Detail = "live, outside the loop",
            Icon = "Zap",
            Tint = Tint,
            Height = Height,
            IsRaised = true,
        };
    }

    public TimelineLane Lane { get; }

    /// <summary>Follows a shot of this arrangement being queued, starting or ending, at the playhead's time of the timeline.</summary>
    public void Handle(MusicShotEvent shot, double playhead)
    {
        if (!string.Equals(shot.Arrangement, _path, StringComparison.OrdinalIgnoreCase) || Find(shot.Shot) is not { } definition)
        {
            return;
        }

        switch (shot.Kind)
        {
            case MusicShotEventKind.Queued:
                Queue(definition, shot, playhead);
                break;
            case MusicShotEventKind.Started:
                Start(definition, shot, playhead);
                break;
            case MusicShotEventKind.Ended:
                _runs.RemoveAll(run => run.Shot == definition && !run.IsQueued);
                break;
        }

        Lay();
    }

    /// <summary>Moves on by the bars passed: playing shots fill, waits count down, and a shot under a wrap of the loop is carried on.</summary>
    public void Tick(double playhead, double bars)
    {
        // A wrap jumps back by the loop's length; what is heard runs a little ahead of the playhead, so a small step back is none.
        bool wrapped = playhead < _last - WrapJump;
        _last = playhead;
        foreach (Run run in _runs)
        {
            if (run.IsQueued)
            {
                run.Wait = Math.Max(0, run.Wait - bars);
                continue;
            }

            run.Played += bars;
            if (wrapped && playhead < run.Item.Start - 1e-6)
            {
                double start = FindLoop(playhead)?.Bar - 1 ?? playhead;
                run.Item.Start = start;
                run.Base = run.Played - (playhead - start);
                run.Item.Length = Math.Max(run.Total - run.Base, 1e-6);
            }

            run.Item.Progress = Math.Clamp((run.Played - run.Base) / run.Item.Length, 0, 1);
        }

        int auditions = _runs.RemoveAll(run => run.IsAudition && run.Played >= run.Total - 1e-9);
        if (auditions > 0)
        {
            Lay();
        }
    }

    /// <summary>Shows a shot fired while stopped, which plays at once with no pulse, from a time of the timeline for its length in bars.</summary>
    public void Audition(MusicShot shot, double at, double length)
    {
        _runs.RemoveAll(run => run.Shot == shot && !run.IsQueued);
        Run run = MakeRun(shot, at, Math.Max(length, 0.25), false);
        run.IsAudition = true;
        run.Item.Progress = 0;
        _runs.Add(run);
        Lay();
    }

    /// <summary>Lets every shot go, as the music stops.</summary>
    public void Clear()
    {
        _runs.Clear();
        _last = double.NaN;
        Lay();
    }

    /// <summary>Whether a shot plays, waits for its line (with the bars left) or is idle.</summary>
    public ShotPlay GetPlay(string shot)
    {
        if (_runs.Any(run => !run.IsQueued && IsNamed(run.Shot, shot)))
        {
            return new ShotPlay(RegionState.Live, 0);
        }

        if (_runs.FirstOrDefault(run => run.IsQueued && IsNamed(run.Shot, shot)) is { } queued)
        {
            return new ShotPlay(RegionState.Queued, queued.Wait);
        }

        return ShotPlay.Idle;
    }

    private void Queue(MusicShot definition, MusicShotEvent shot, double playhead)
    {
        _runs.RemoveAll(run => run.Shot == definition && run.IsQueued);
        double line = playhead + shot.Wait;
        if (definition.Snap != MusicQuantize.None && _arrangement.BeatsPerBar > 0)
        {
            // The playhead runs a little behind what is heard, so the line is put on the beat it is nearest.
            line = Math.Round(line * _arrangement.BeatsPerBar) / _arrangement.BeatsPerBar;
        }

        if (FindLoop(playhead) is { } loop)
        {
            double end = loop.Bar - 1 + loop.Bars;
            while (line >= end - 1e-6)
            {
                line -= loop.Bars;
            }
        }

        Run run = MakeRun(definition, line, Length(definition, shot), true);
        run.Wait = shot.Wait;
        _runs.Add(run);
    }

    private void Start(MusicShot definition, MusicShotEvent shot, double playhead)
    {
        double start = playhead;
        if (_runs.FirstOrDefault(run => run.Shot == definition && run.IsQueued) is { } queued)
        {
            start = queued.Item.Start;
        }

        _runs.RemoveAll(run => run.Shot == definition);
        Run playing = MakeRun(definition, start, Length(definition, shot), false);
        playing.Item.Progress = 0;
        _runs.Add(playing);
    }

    /// <summary>The shot's length the music told, else its sound's as measured, else a bar.</summary>
    private double Length(MusicShot definition, MusicShotEvent shot)
    {
        if (shot.Length > 0)
        {
            return shot.Length;
        }

        return _measure(definition.Sound) ?? 1;
    }

    private Run MakeRun(MusicShot shot, double start, double length, bool queued)
    {
        string at = DescribeTime(start);
        TimelineItem item = new()
        {
            Source = shot,
            Kind = TimelineKinds.Shot,
            Start = start,
            Length = length,
            Label = queued ? $"{shot.Name} · {at}" : $"{shot.Name} · from {at}",
            Icon = queued ? "Hourglass" : null,
            IsQueued = queued,
            CanMove = false,
            MinWidth = MinWidth,
            Look = _peaks(shot.Sound),
        };

        return new Run(shot, item) { Total = length };
    }

    /// <summary>Where a shot is on the timeline: "bar 5", or "18:30" on the hours of the day.</summary>
    private string DescribeTime(double start)
    {
        if (_arrangement.Tempo > 0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"bar {start + 1:0.##}");
        }

        int minutes = (int)Math.Round(start * 60);
        int hour = minutes / 60 % 24;
        int minute = minutes % 60;
        return string.Create(CultureInfo.InvariantCulture, $"{hour:00}:{minute:00}");
    }

    /// <summary>Puts the items on the lane, each in the first of three rows where it overlaps no other; the rest share the last.</summary>
    private void Lay()
    {
        Lane.Items.Clear();
        List<TimelineItem>[] rows = [[], [], []];
        int used = 1;
        foreach (Run run in _runs)
        {
            TimelineItem item = run.Item;
            int row = MostRows - 1;
            for (int index = 0; index < MostRows; index++)
            {
                if (!rows[index].Any(other => other.Start < item.End - 1e-6 && item.Start < other.End - 1e-6))
                {
                    row = index;
                    break;
                }
            }

            rows[row].Add(item);
            item.Row = row;
            used = Math.Max(used, row + 1);
            Lane.Items.Add(item);
        }

        foreach (TimelineItem item in Lane.Items)
        {
            item.Rows = used;
        }
    }

    private MusicShot? Find(string name) => _arrangement.Shots.FirstOrDefault(shot => IsNamed(shot, name));

    /// <summary>The cue whose bars hold a time of the timeline, which loops while it is heard; null between cues.</summary>
    private MusicCue? FindLoop(double time)
    {
        foreach (MusicCue cue in _arrangement.Cues)
        {
            double start = cue.Bar - 1;
            if (time >= start - 1e-6 && time < start + cue.Bars)
            {
                return cue;
            }
        }

        return null;
    }

    private static bool IsNamed(MusicShot shot, string name) => string.Equals(shot.Name, name, StringComparison.OrdinalIgnoreCase);

    /// <summary>A shot on the lane: queued at its line, or playing with the bars played and those drawn before the last wrap.</summary>
    private sealed class Run(MusicShot shot, TimelineItem item)
    {
        public MusicShot Shot { get; } = shot;

        public TimelineItem Item { get; } = item;

        public bool IsQueued => Item.IsQueued;

        public bool IsAudition { get; set; }

        public double Total { get; init; }

        public double Wait { get; set; }

        public double Played { get; set; }

        public double Base { get; set; }
    }
}
