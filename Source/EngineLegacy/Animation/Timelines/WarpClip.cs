using FlickerVoid.EngineLegacy.Animation.Clips;

namespace FlickerVoid.EngineLegacy.Animation.Timelines;

/// <summary>A warp window: bends a joint, or the character's root where it names none, to reach a place by the clip's end.</summary>
public sealed class WarpClip : TimelineClip
{
    /// <summary>The joint that ends a limb of the character's rig; empty warps the root.</summary>
    public string Joint { get; set; } = "";

    public TimelinePlace Target { get; set; } = new();

    public WarpChannels Channels { get; set; } = WarpChannels.Both;
}
