using System.Globalization;
using Straylight.Extensions.Gameplay.Character.Feet;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Assets.Clips;
using Straylight.Editor.Core.Timelines;
using Straylight.Framework.Gameplay.Animation.BlendSpaces;
using FlickerVoid.Tools.Builder.Formats;
using Straylight.Framework.Gameplay.Animation.Clips;

namespace Straylight.Editor.Assets.BlendSpaces;

/// <summary>
/// The Phases dock under the blend space (board 6): the transport over the blend space's phase, and on the timeline kit a lane for
/// each example weighing at the cursor, with how fast its clip plays in the cycle, its weight and its footsteps where they fall in
/// the phase, then the blended lane with the cycle's length and the heaviest clip's footsteps. Unsynced, the phase is seconds.
/// </summary>
public sealed partial class BlendSpacePhasesViewModel : ObservableObject, ITransport
{
    private const double LaneHeight = 28;

    /// <summary>The weight below which an example has no lane.</summary>
    private const float Weighs = 0.005f;

    private readonly BlendSpaceToolViewModel _space;
    private readonly Dictionary<Clip, IReadOnlyList<ClipFootstep>> _footsteps = [];
    private readonly PhaseScale _phaseScale = new();
    private readonly SecondScale _secondScale = new();
    private bool _unsynced;

    public BlendSpacePhasesViewModel(BlendSpaceToolViewModel space)
    {
        _space = space;
        Timeline = new TimelineViewModel(_phaseScale) { KeepsFit = true, FitInset = 8, LeadLabel = "phase" };
        Timeline.PropertyChanged += HandleTimelineChanged;
    }

    public TimelineViewModel Timeline { get; }

    /// <summary>The blend space the dock plays, whose Phases it picks too.</summary>
    public BlendSpaceToolViewModel Space => _space;

    /// <summary>
    /// Where the blend space is in its cycle, from 0 to 1; unsynced, the seconds played, coming round only after
    /// <see cref="BlendSpace.UnsyncedTurn"/> as the engine's do, while the ruler shows where they are in the cycle.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PositionText))]
    public partial double Phase { get; private set; }

    [ObservableProperty]
    public partial bool IsPlaying { get; private set; }

    /// <summary>The phase always goes round.</summary>
    public bool IsLooping
    {
        get => true;
        set
        {
        }
    }

    /// <summary>How many cycles play in a cycle's length.</summary>
    [ObservableProperty]
    public partial double Speed { get; set; } = 1;

    /// <summary>The cycle's length in seconds at the cursor; for an unsynced blend space, its longest clip's at its rate.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CycleText), nameof(TimeText))]
    public partial double Cycle { get; private set; } = 1;

    public string CycleText => string.Create(CultureInfo.InvariantCulture, $"cycle {Cycle:0.00} s");

    public string PositionText => Phase.ToString("0.00", CultureInfo.InvariantCulture);

    public string TimeText => CycleText;

    public void TogglePlay() => IsPlaying = !IsPlaying;

    public void Stop()
    {
        IsPlaying = false;
        MoveTo(0);
    }

    /// <summary>Moves the phase on by the time gone while it plays, round again at the cycle's end.</summary>
    public void Tick(TimeSpan elapsed)
    {
        if (!IsPlaying || Cycle <= 0)
        {
            return;
        }

        double seconds = elapsed.TotalSeconds * Speed;
        if (_unsynced)
        {
            double played = Wrap(Phase + seconds, BlendSpace.UnsyncedTurn);
            MoveTo(played);
            return;
        }

        double next = Wrap(Phase + (seconds / Cycle), 1);
        MoveTo(next);
    }

    /// <summary>Puts the phase there, as a scrub of the ruler does.</summary>
    public void MoveTo(double phase)
    {
        Phase = phase;
        double shown = Show(phase);
        Timeline.Playhead = shown;
        Timeline.Cursor = shown;
    }

    /// <summary>Where the phase shows on the ruler: itself, or unsynced its seconds within the cycle.</summary>
    private double Show(double phase)
    {
        if (!_unsynced || Cycle <= 0)
        {
            return phase;
        }

        return Wrap(phase, Cycle);
    }

    /// <summary>Lays the lanes out again for the blend space as built and the cursor's weights.</summary>
    internal void Refresh()
    {
        Timeline.Lanes.Clear();
        if (_space.Built is not { } space)
        {
            Timeline.Invalidate();
            return;
        }

        ForgetFootsteps(space);
        bool unsynced = space.Sync == BlendSpaceSync.None;
        bool switched = unsynced != _unsynced;
        _unsynced = unsynced;
        Timeline.Scale = unsynced ? _secondScale : _phaseScale;
        Timeline.LeadLabel = $"{_space.Name} {(unsynced ? "seconds" : "phase")}";
        float[] point = [_space.Cursor.X, _space.Cursor.Y, 0];
        float[] weights = new float[space.Clips.Count];
        ReadOnlySpan<float> place = point.AsSpan(0, space.Axes.Count);
        WeighClips(space, place, weights);
        double length = 0;
        double longest = 0;
        int heaviest = 0;
        for (int clip = 0; clip < weights.Length; clip++)
        {
            double clipLength = space.Clips[clip].Duration / space.GetClipRate(clip);
            length += weights[clip] * clipLength;
            longest = Math.Max(longest, clipLength);
            if (weights[clip] > weights[heaviest])
            {
                heaviest = clip;
            }
        }

        Cycle = unsynced ? longest : length;
        for (int clip = 0; clip < weights.Length; clip++)
        {
            if (weights[clip] < Weighs)
            {
                continue;
            }

            double rate = space.GetClipRate(clip);
            if (!unsynced && length > 0)
            {
                rate = space.Clips[clip].Duration / length;
            }

            string detail = string.Create(CultureInfo.InvariantCulture, $"×{rate:0.00}  {weights[clip]:0.00}");
            TimelineLane lane = new() { Name = _space.GetClipName(clip), Icon = "Takes", Tint = "EditorTrack4", Height = LaneHeight, Detail = detail };
            AddFootsteps(lane, space, clip);
            Timeline.Lanes.Add(lane);
        }

        string cycle = string.Create(CultureInfo.InvariantCulture, $"{Cycle:0.00} s");
        TimelineLane blended = new() { Name = _space.Name, Icon = "Tiles", Tint = "EditorTrack1", Height = LaneHeight, Detail = cycle };
        AddFootsteps(blended, space, heaviest);
        Timeline.Lanes.Add(blended);
        double end = 1;
        if (unsynced)
        {
            end = Math.Max(Cycle, 0.1);
        }

        Timeline.Range.Frame(0, end, inset: Timeline.FitInset);
        if (switched)
        {
            // A phase is not seconds, so the play starts again from the start of the cycle.
            MoveTo(0);
        }

        Timeline.Invalidate();
    }

    /// <summary>The ruler scrubbed: the phase follows the cursor while nothing plays.</summary>
    private void HandleTimelineChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(TimelineViewModel.Cursor) || IsPlaying || Timeline.Cursor == Show(Phase))
        {
            return;
        }

        MoveTo(Timeline.Cursor);
    }

    private static void WeighClips(BlendSpace space, ReadOnlySpan<float> point, Span<float> clips)
    {
        Span<float> examples = stackalloc float[space.ExampleCount];
        space.Weigh(point, examples);
        clips.Clear();
        for (int example = 0; example < examples.Length; example++)
        {
            clips[space.GetClipIndex(example)] += examples[example];
        }
    }

    /// <summary>Forgets the footsteps of the clips the blend space no longer plays, read again since or taken out.</summary>
    private void ForgetFootsteps(BlendSpace space)
    {
        List<Clip> gone = [.. _footsteps.Keys.Where(clip => !space.Clips.Contains(clip))];
        foreach (Clip clip in gone)
        {
            _footsteps.Remove(clip);
        }
    }

    /// <summary>The clip's footsteps as two rows of spans where they fall in the phase, one cut in two where it goes round.</summary>
    private void AddFootsteps(TimelineLane lane, BlendSpace space, int clip)
    {
        Clip played = space.Clips[clip];
        if (!_footsteps.TryGetValue(played, out IReadOnlyList<ClipFootstep>? steps))
        {
            steps = ClipFootsteps.Measure(played);
            _footsteps[played] = steps;
        }

        foreach (ClipFootstep step in steps)
        {
            double start = space.GetPhase(clip, (float)step.Start);
            double end = space.GetPhase(clip, (float)step.End);
            int row = step.Side == "Left" ? 0 : 1;
            if (end <= start)
            {
                double turn = EndOfTurn(space, clip);
                AddStep(lane, step.Side, row, start, turn);
                AddStep(lane, step.Side, row, 0, end);
                continue;
            }

            AddStep(lane, step.Side, row, start, end);
        }
    }

    /// <summary>Where the phase comes round: 1, or for an unsynced blend space the clip's length at its rate.</summary>
    private static double EndOfTurn(BlendSpace space, int clip)
    {
        if (space.Sync == BlendSpaceSync.None)
        {
            return space.Clips[clip].Duration / space.GetClipRate(clip);
        }

        return 1;
    }

    private static void AddStep(TimelineLane lane, string side, int row, double start, double end)
    {
        if (end - start <= 1e-6)
        {
            return;
        }

        lane.Items.Add(new TimelineItem { Kind = TimelineKinds.Shot, Start = start, Length = end - start, Label = side, Row = row, Rows = 2, CanMove = false });
    }

    private static double Wrap(double value, double length)
    {
        double wrapped = value % length;
        if (wrapped < 0)
        {
            wrapped += length;
        }

        return wrapped;
    }
}
