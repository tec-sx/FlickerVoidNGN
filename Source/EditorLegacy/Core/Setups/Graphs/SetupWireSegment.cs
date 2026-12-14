using FlickerVoid.EditorLegacy.Core.Flows;

namespace FlickerVoid.EditorLegacy.Core.Setups.Graphs;

/// <summary>
/// A cubic piece of a wire on the Pose graph view: a wire going right is one, bending alike at both ends; a wire going back left is
/// two, out and down beside its start, across the middle and down into its end, so it passes round the nodes and not through them.
/// </summary>
public readonly record struct SetupWireSegment(FlowPoint Start, FlowPoint First, FlowPoint Second, FlowPoint End)
{
    /// <summary>How far a wire going back left reaches out beside its ends.</summary>
    public const double Reach = 80;

    private const double MinimumBend = 40;

    private const int Steps = 24;

    public static IReadOnlyList<SetupWireSegment> Between(FlowPoint start, FlowPoint end)
    {
        if (end.X > start.X)
        {
            double bend = Math.Max(MinimumBend, (end.X - start.X) / 2);
            FlowPoint first = new(start.X + bend, start.Y);
            FlowPoint second = new(end.X - bend, end.Y);
            return [new SetupWireSegment(start, first, second, end)];
        }

        FlowPoint middle = new((start.X + end.X) / 2, (start.Y + end.Y) / 2);
        double right = start.X + Reach;
        double left = end.X - Reach;
        SetupWireSegment down = new(start, new FlowPoint(right, start.Y), new FlowPoint(right, middle.Y), middle);
        SetupWireSegment into = new(middle, new FlowPoint(left, middle.Y), new FlowPoint(left, end.Y), end);
        return [down, into];
    }

    /// <summary>Whether the wire between the ends passes within <paramref name="radius"/> of the point.</summary>
    public static bool IsNear(FlowPoint start, FlowPoint end, double x, double y, double radius)
    {
        IReadOnlyList<SetupWireSegment> segments = Between(start, end);
        foreach (SetupWireSegment segment in segments)
        {
            for (int step = 0; step <= Steps; step++)
            {
                FlowPoint point = segment.At(step / (double)Steps);
                double dx = point.X - x;
                double dy = point.Y - y;
                if ((dx * dx) + (dy * dy) <= radius * radius)
                {
                    return true;
                }
            }
        }

        return false;
    }

    public FlowPoint At(double t)
    {
        double u = 1 - t;
        double a = u * u * u;
        double b = 3 * u * u * t;
        double c = 3 * u * t * t;
        double d = t * t * t;
        double x = (a * Start.X) + (b * First.X) + (c * Second.X) + (d * End.X);
        double y = (a * Start.Y) + (b * First.Y) + (c * Second.Y) + (d * End.Y);
        return new FlowPoint(x, y);
    }
}
