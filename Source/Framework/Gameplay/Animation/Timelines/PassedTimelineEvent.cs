using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Animators;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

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
