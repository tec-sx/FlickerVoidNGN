using System.Globalization;

namespace FlickerVoid.Editor.Core.Setups.Live;

/// <summary>
/// The replay's rows from its frames, times counted back from the newest: each machine's states with their variations, the tags
/// held as bars stacked one above another, and the curves of up to three parameters that changed.
/// </summary>
public static class ReplayLanes
{
    private const int MostCurves = 3;

    public static IReadOnlyList<ReplayLane> Build(SetupReplay replay, LiveFrame? shown)
    {
        if (replay.Newest is not { } newest)
        {
            return [];
        }

        float now = newest.Time;
        List<ReplayLane> lanes = [];
        foreach (LiveMachine machine in newest.Machines)
        {
            List<ReplaySegment> segments = Spans(replay, now, frame => frame.Find(machine.Name) is { } found ? $"{found.State} · {found.Playing}" : "");
            string note = shown?.Find(machine.Name)?.State ?? machine.State;
            lanes.Add(new ReplayLane(ReplayLaneKind.Machine, machine.Name, note, segments, []));
        }

        List<ReplaySegment> tags = [];
        SortedSet<string> names = new(StringComparer.Ordinal);
        foreach (LiveFrame frame in replay.Frames)
        {
            names.UnionWith(frame.Tags);
        }

        foreach (string tag in names)
        {
            tags.AddRange(Spans(replay, now, frame => frame.Tags.Contains(tag) ? tag : ""));
        }

        int held = shown?.Tags.Count ?? newest.Tags.Count;
        lanes.Add(new ReplayLane(ReplayLaneKind.Tags, "Tags", held.ToString(CultureInfo.InvariantCulture), tags, []));
        foreach (string parameter in newest.Parameters.Keys.Where(name => Changes(replay, name)).Take(MostCurves))
        {
            List<(float, float)> points = [.. replay.Frames.Select(frame => (frame.Time - now, frame.Parameters.GetValueOrDefault(parameter)))];
            float value = (shown ?? newest).Parameters.GetValueOrDefault(parameter);
            lanes.Add(new ReplayLane(ReplayLaneKind.Curve, parameter, value.ToString("0.##", CultureInfo.InvariantCulture), [], points));
        }

        return lanes;
    }

    private static bool Changes(SetupReplay replay, string parameter)
    {
        float first = replay.Frames[0].Parameters.GetValueOrDefault(parameter);
        return replay.Frames.Any(frame => frame.Parameters.GetValueOrDefault(parameter) != first);
    }

    /// <summary>The stretches over which <paramref name="text"/> says the same, leaving out those where it says nothing.</summary>
    private static List<ReplaySegment> Spans(SetupReplay replay, float now, Func<LiveFrame, string> text)
    {
        List<ReplaySegment> spans = [];
        IReadOnlyList<LiveFrame> frames = replay.Frames;
        int start = 0;
        for (int index = 1; index <= frames.Count; index++)
        {
            string said = text(frames[start]);
            if (index < frames.Count && text(frames[index]) == said)
            {
                continue;
            }

            float to = index < frames.Count ? frames[index].Time : frames[^1].Time;
            if (said.Length > 0)
            {
                spans.Add(new ReplaySegment(frames[start].Time - now, to - now, said));
            }

            start = index;
        }

        return spans;
    }
}
