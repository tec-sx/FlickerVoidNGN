using Arch.Core;

namespace FlickerVoid.EngineLegacy.Animation.Timelines;

/// <summary>Sent as a timeline's <c>Use</c> event passes: the character playing it, what it is played toward, and its name.</summary>
public readonly record struct TimelineUsedEvent(Entity Player, Entity Target, string Timeline);
