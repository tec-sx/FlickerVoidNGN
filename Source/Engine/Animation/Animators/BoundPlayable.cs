using FlickerVoid.Engine.Animation.Playables;

namespace FlickerVoid.Engine.Animation.Animators;

/// <summary>A clip or blend space bound to a setup's body, ready to play in a scope, and whether it scales a joint.</summary>
internal sealed record BoundPlayable(Playable Playable, bool ScalesJoints);
