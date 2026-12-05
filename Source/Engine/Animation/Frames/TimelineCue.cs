using FlickerVoid.Engine.Animation.Animators;
using FlickerVoid.Engine.Animation.Playables;
using FlickerVoid.Engine.Gameplay.Tags;

namespace FlickerVoid.Engine.Animation.Frames;

/// <summary>What the timelines give a character for one frame: places for its procedural nodes in the world, warp windows and tags.</summary>
internal sealed class TimelineCue
{
    public Dictionary<string, AnimationTarget> Targets { get; } = new(StringComparer.Ordinal);

    public List<OpenWarp> Warps { get; } = [];

    public List<Tag> Tags { get; } = [];

    /// <summary>The frame of the timelines' step that last cued the character.</summary>
    public int Frame { get; set; } = -1;

    public void Clear()
    {
        Targets.Clear();
        Warps.Clear();
        Tags.Clear();
    }
}
