using System.Numerics;

using FlickerVoid.Engine.Animation.Clips;

namespace FlickerVoid.Engine.Animation.Procedural;

/// <summary>
/// A warp window open this frame: the joint bent toward its target (empty for the character's root), the target in skeleton space,
/// what it warps, how much it counts, and the seconds left until the joint must be on the target.
/// </summary>
public readonly record struct LiveWarp(string Joint, Vector3 Position, Quaternion Rotation, WarpChannels Channels, float Weight, float Remaining);
