using FlickerVoid.EngineLegacy.Animation.Timelines;

namespace FlickerVoid.EditorLegacy.Core.Setups.Timelines;

/// <summary>What an item on the Timelines view's lanes stands for: a clip or an event, and the lane it is on.</summary>
public sealed record TimelineClipSource(TimelineLane Lane, TimelineClip? Clip, TimelineEvent? Event);
