using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Skeletons;

namespace FlickerVoid.EngineLegacy.Animation.Playables;

/// <summary>
/// A warp window open in this frame's update: the joint bent (empty for the character's root), the game's target it reaches,
/// the seconds left until it must be there and the window's whole length, how the character's root still moves by the clip until
/// then, and what it warps.
/// </summary>
public readonly record struct OpenWarp(string Joint, string Target, float Remaining, float Length, JointTransform Motion, WarpChannels Channels);
