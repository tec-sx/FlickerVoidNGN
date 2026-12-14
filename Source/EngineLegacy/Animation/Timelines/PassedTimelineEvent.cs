using Arch.Core;

using FlickerVoid.EngineLegacy.Animation.Frames;

namespace FlickerVoid.EngineLegacy.Animation.Timelines;

/// <summary>A timeline's event passed this frame: sent as the lane entity's animation event, its effects applied with the player acting.</summary>
internal readonly record struct PassedTimelineEvent(AnimationEvent Event, Entity Player, TimelineEvent Moment);
