using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Playables;

/// <summary>
/// A warp window open in this frame's update: the joint bent (empty for the character's root), the game's target it reaches,
/// the seconds left until it must be there and the window's whole length, how the character's root still moves by the clip until
/// then, and what it warps.
/// </summary>
public readonly struct OpenWarp
{
    public readonly string Joint;

    public readonly string Target;

    public readonly float Remaining;

    public readonly float Length;

    public readonly JointTransform Motion;

    public readonly WarpChannels Channels;

    public OpenWarp(string joint, string target, float remaining, float length, JointTransform motion, WarpChannels channels)
    {
        Joint = joint;
        Target = target;
        Remaining = remaining;
        Length = length;
        Motion = motion;
        Channels = channels;
    }
}
