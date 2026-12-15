using System.Collections.Generic;

using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Playables;

/// <summary>Opens the warp windows of a clip that its time is inside, played at a rate.</summary>
internal static class ClipWarps
{
    public static void Open(Clip clip, float time, float rate, List<OpenWarp> open)
    {
        if (rate <= 0)
        {
            return;
        }

        foreach (ClipWarp warp in clip.Warps)
        {
            if (time < warp.From || time >= warp.To)
            {
                continue;
            }

            JointTransform motion = JointTransform.Identity;
            if (clip.RootMotion == RootMotionMode.Animation)
            {
                motion = clip.GetRootMotion(time, warp.To, 0);
            }

            float remaining = (warp.To - time) / rate;
            float length = (warp.To - warp.From) / rate;
            open.Add(new OpenWarp(warp.Joint, warp.Target, remaining, length, motion, warp.Channels));
        }
    }
}
