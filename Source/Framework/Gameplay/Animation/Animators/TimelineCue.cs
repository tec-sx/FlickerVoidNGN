using System;
using System.Collections.Generic;

using Straylight.Framework.Gameplay.Animation.Playables;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Animators;

/// <summary>
/// What the timelines give a character for one frame: places for its looks and reaches and for its warps in the world, warp windows
/// and tags.
/// </summary>
internal sealed class TimelineCue
{
    /// <summary>The places its look and limbs reach for, by target name, which ease out once they are no longer cued.</summary>
    public readonly Dictionary<string, AnimationTarget> Targets = new Dictionary<string, AnimationTarget>(StringComparer.Ordinal);

    /// <summary>The places its warps warp to, by the names the warp windows give, which stop as they are no longer cued.</summary>
    public readonly Dictionary<string, AnimationTarget> WarpTargets = new Dictionary<string, AnimationTarget>(StringComparer.Ordinal);

    public readonly List<OpenWarp> Warps = new List<OpenWarp>();

    public readonly List<Tag> Tags = new List<Tag>();

    /// <summary>The frame of the timelines' step that last cued the character.</summary>
    public int Frame = -1;

    public void Clear()
    {
        Targets.Clear();
        WarpTargets.Clear();
        Warps.Clear();
        Tags.Clear();
    }
}
