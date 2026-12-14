using FlickerVoid.EditorLegacy.Core.Setups.Timelines;
using FlickerVoid.EditorLegacy.Persistence.Layout;

namespace FlickerVoid.EditorLegacy.Setups;

/// <summary>Keeps the timelines' preview stand-ins in the editor's layout, so they come back the next run; nothing is kept without a layout.</summary>
public sealed class LayoutTimelineStandIns(Func<EditorLayout?> layout) : ITimelineStandIns
{
    public TimelineChoice? Get(string setup, string timeline, string binding)
    {
        if (layout() is not { } kept || kept.GetStandIn(setup, timeline, binding) is not { } standIn)
        {
            return null;
        }

        if (standIn.Part.Length == 0)
        {
            return TimelineChoice.Of(standIn.Entity);
        }

        return TimelineChoice.Of(standIn.Entity, standIn.Part);
    }

    public void Set(string setup, string timeline, string binding, TimelineChoice choice)
    {
        TimelineStandIn standIn = new() { Entity = choice.Entity, Part = choice.Part };
        layout()?.SetStandIn(setup, timeline, binding, standIn);
    }
}
