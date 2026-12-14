using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.Playables;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Animation.Frames;

/// <summary>
/// What the timelines give a character for one frame: places for its looks and reaches and for its warps in the world, warp windows
/// and tags.
/// </summary>
internal sealed class TimelineCue
{
    /// <summary>The places its look and limbs reach for, by target name, which ease out once they are no longer cued.</summary>
    public Dictionary<string, AnimationTarget> Targets { get; } = new(StringComparer.Ordinal);

    /// <summary>The places its warps warp to, by the names the warp windows give, which stop as they are no longer cued.</summary>
    public Dictionary<string, AnimationTarget> WarpTargets { get; } = new(StringComparer.Ordinal);

    public List<OpenWarp> Warps { get; } = [];

    public List<Tag> Tags { get; } = [];

    /// <summary>The frame of the timelines' step that last cued the character.</summary>
    public int Frame { get; set; } = -1;

    public void Clear()
    {
        Targets.Clear();
        WarpTargets.Clear();
        Warps.Clear();
        Tags.Clear();
    }
}
