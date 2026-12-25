using System.Globalization;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Timelines;

namespace Straylight.Editor.Core.Setups.Timelines;

/// <summary>The Timelines view's transport: the time shown, playing it on at a speed, going round, and what drags snap to.</summary>
public sealed partial class SetupTimelinesViewModel : ITransport
{
    private double _roundStart;
    private double _roundEnd;

    /// <summary>The time shown, from the timeline's start, in seconds.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PositionText), nameof(TimeText))]
    public partial double Time { get; set; }

    [ObservableProperty]
    public partial bool IsPlaying { get; private set; }

    [ObservableProperty]
    public partial bool IsLooping { get; set; }

    /// <summary>How fast playing goes, 1 at the timeline's own pace.</summary>
    [ObservableProperty]
    public partial double Speed { get; set; } = 1;

    public IReadOnlyList<double> Speeds { get; } = [0.25, 0.5, 1, 2];

    [ObservableProperty]
    public partial AnimationSnap Snap { get; set; } = AnimationSnap.Frame;

    public IReadOnlyList<AnimationSnap> Snaps { get; } = Enum.GetValues<AnimationSnap>();

    /// <summary>The time as a clock (<c>0:01.05</c>).</summary>
    public string PositionText => TimelineLabels.Clock(Time);

    /// <summary>The frame shown of the timeline's frames at 30 a second (<c>frame 32 of 72</c>).</summary>
    public string TimeText
    {
        get
        {
            double length = Length;
            int frames = Math.Max((int)Math.Round(length * FramesPerSecond), 1);
            int frame = Math.Clamp((int)Math.Floor((Time * FramesPerSecond) + 1e-6) + 1, 1, frames);
            string shown = frame.ToString(CultureInfo.InvariantCulture);
            string all = frames.ToString(CultureInfo.InvariantCulture);
            return $"frame {shown} of {all}";
        }
    }

    /// <summary>When the timeline's last clip ends or its last event is.</summary>
    public double Length => File is { } file ? TimelineLabels.Measure(file) : 0;

    /// <summary>Plays from the time shown, from the start again at the end, or pauses.</summary>
    public void TogglePlay()
    {
        if (File is null)
        {
            return;
        }

        if (!IsPlaying && Time >= Length - 1e-6)
        {
            Time = 0;
        }

        IsPlaying = !IsPlaying;
    }

    /// <summary>Stops playing where it is; stopped, goes back to the start.</summary>
    public void Stop()
    {
        if (IsPlaying)
        {
            IsPlaying = false;
            return;
        }

        Time = 0;
    }

    [RelayCommand]
    public void ToStart() => Time = 0;

    public void ToEnd()
    {
        Time = Length;
    }

    /// <summary>Goes so many frames on, or back for fewer than none, within the timeline.</summary>
    public void StepFrames(int frames)
    {
        double time = (Math.Round(Time * FramesPerSecond) + frames) / FramesPerSecond;
        Time = Math.Clamp(time, 0, Math.Max(Length, 0));
    }

    /// <summary>The stretch that goes round while looping, as an act's hold; the whole timeline while its end is not after its start.</summary>
    public void SetRound(double start, double end)
    {
        _roundStart = start;
        _roundEnd = end;
    }

    /// <summary>Plays on by the seconds passed, at the speed: at the end it stops there, or goes round when looping.</summary>
    public void Tick(double seconds)
    {
        if (!IsPlaying)
        {
            return;
        }

        double length = Length;
        if (length <= 0)
        {
            IsPlaying = false;
            return;
        }

        double start = 0;
        double end = length;
        if (IsLooping && _roundEnd > _roundStart && Time < _roundEnd)
        {
            start = _roundStart;
            end = _roundEnd;
        }

        double next = Time + (seconds * Speed);
        if (next >= end)
        {
            if (IsLooping)
            {
                next = start + ((next - start) % (end - start));
            }
            else
            {
                next = length;
                IsPlaying = false;
            }
        }

        Time = next;
    }

    partial void OnTimeChanged(double value)
    {
        if (Math.Abs(Timeline.Cursor - value) > 1e-9)
        {
            Timeline.Cursor = value;
        }

        Refresh();
    }

    partial void OnSnapChanged(AnimationSnap value)
    {
        _scale.Snap = value;
        Timeline.Snaps = value != AnimationSnap.Off;
    }
}
