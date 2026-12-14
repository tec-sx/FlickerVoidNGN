namespace FlickerVoid.EditorLegacy.Core.Setups.Timelines;

/// <summary>Stand-ins kept only while the editor runs, for a Timelines view given no place to keep them.</summary>
internal sealed class MemoryStandIns : ITimelineStandIns
{
    private readonly Dictionary<(string, string, string), TimelineChoice> _kept = [];

    public TimelineChoice? Get(string setup, string timeline, string binding) => _kept.GetValueOrDefault((setup, timeline, binding));

    public void Set(string setup, string timeline, string binding, TimelineChoice choice) => _kept[(setup, timeline, binding)] = choice;
}
