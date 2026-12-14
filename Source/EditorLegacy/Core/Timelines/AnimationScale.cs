using System.Globalization;

namespace FlickerVoid.EditorLegacy.Core.Timelines;

/// <summary>
/// The seconds of an animation, labelled at round steps from <c>0.0</c> with lines between; a drag snaps to its frames or to tenths
/// of a second, as <see cref="Snap"/> says.
/// </summary>
public sealed class AnimationScale(double framesPerSecond) : ITimeScale
{
    /// <summary>The fewest pixels between two labels.</summary>
    public const double LabelSpacing = 96;

    public double FramesPerSecond => framesPerSecond;

    public AnimationSnap Snap { get; set; } = AnimationSnap.Frame;

    public string Unit => "seconds";

    public double? Period => null;

    public void GetTicks(TimeRange range, List<TimeTick> ticks)
    {
        ticks.Clear();
        double labelStep = TimeScales.PickRoundStep(range.PixelsPerUnit, LabelSpacing);
        int parts = labelStep / 4 * range.PixelsPerUnit >= TimeScales.MinorSpacing ? 4 : 1;
        double step = labelStep / parts;
        long first = (long)Math.Floor(range.MinTime / step);
        long last = (long)Math.Ceiling(range.MaxTime / step);
        for (long index = Math.Max(first, 0); index <= last; index++)
        {
            double time = index * step;
            if (index % parts != 0)
            {
                ticks.Add(new TimeTick(time, TickLevel.Minor, null));
                continue;
            }

            ticks.Add(new TimeTick(time, TickLevel.Major, Format(time)));
        }
    }

    /// <summary>A frame, a tenth of a second, or a frame for nudges when drags do not snap.</summary>
    public double GetSnapStep(TimeRange range)
    {
        if (Snap == AnimationSnap.Tenth)
        {
            return 0.1;
        }

        return 1 / framesPerSecond;
    }

    public string Format(double time) => time.ToString("0.0#", CultureInfo.InvariantCulture);
}
