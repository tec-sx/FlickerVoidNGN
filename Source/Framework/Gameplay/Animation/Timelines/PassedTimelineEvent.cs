using Straylight.Framework.Animation.Animators;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Animation.Timelines;

/// <summary>A timeline's event passed this frame: given as the lane entity's animation event, its effects applied with the player acting.</summary>
internal readonly struct PassedTimelineEvent
{
    public readonly AnimationEvent Event;

    public readonly Entity Player;

    public readonly TimelineEvent Moment;

    public PassedTimelineEvent(AnimationEvent passed, Entity player, TimelineEvent moment)
    {
        Event = passed;
        Player = player;
        Moment = moment;
    }
}
