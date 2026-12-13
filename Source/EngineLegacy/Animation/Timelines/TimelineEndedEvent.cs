using Arch.Core;

namespace FlickerVoid.EngineLegacy.Animation.Timelines;

/// <summary>Sent when a timeline ends: played to its end, cut short or stopped.</summary>
public readonly record struct TimelineEndedEvent(Entity Player, string Timeline, bool Cut);
