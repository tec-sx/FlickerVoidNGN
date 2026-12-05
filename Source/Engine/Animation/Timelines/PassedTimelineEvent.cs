using Arch.Core;

using FlickerVoid.Engine.Animation.Frames;

namespace FlickerVoid.Engine.Animation.Timelines;

/// <summary>A timeline's event passed this frame: sent as the lane entity's animation event, its effects applied with the player acting.</summary>
internal readonly record struct PassedTimelineEvent(AnimationEvent Event, Entity Player, TimelineEvent Moment);
