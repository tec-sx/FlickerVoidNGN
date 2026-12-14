using FlickerVoid.EditorLegacy.Core.Setups.Timelines;

namespace FlickerVoid.EditorLegacy.Core.Tests.Setups.Timelines;

/// <summary>Stand-ins kept in a dictionary, as the editor's layout keeps them.</summary>
internal sealed class FakeTimelineStandIns : ITimelineStandIns
{
    public Dictionary<(string Setup, string Timeline, string Binding), TimelineChoice> Kept { get; } = [];

    public TimelineChoice? Get(string setup, string timeline, string binding) => Kept.GetValueOrDefault((setup, timeline, binding));

    public void Set(string setup, string timeline, string binding, TimelineChoice choice) => Kept[(setup, timeline, binding)] = choice;
}
