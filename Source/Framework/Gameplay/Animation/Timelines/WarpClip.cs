using System.Text.Json;

using Straylight.Framework.Gameplay.Animation.Clips;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>A warp window: bends a joint, or the character's root where it names none, to reach a place by the clip's end.</summary>
public sealed class WarpClip : TimelineClip
{
    /// <summary>The joint that ends a limb of the character's rig; empty warps the root.</summary>
    public string Joint = "";

    public TimelinePlace Target = new TimelinePlace();

    public WarpChannels Channels = WarpChannels.Both;

    protected override void ReadFields(JsonElement data, AnimationReader reader)
    {
        Joint = reader.ReadString(data, "joint", Joint);
        Target = reader.ReadObject(data, "target", Target);
        Channels = reader.ReadEnum(data, "channels", Channels);
    }
}
