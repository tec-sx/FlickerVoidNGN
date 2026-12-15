using Straylight.Framework.Entities;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>Sent as a timeline's <c>Use</c> event passes: the character playing it, what it is played toward, and its name.</summary>
public readonly struct TimelineUsedEvent
{
    public readonly Entity Player;

    public readonly Entity Target;

    public readonly string Timeline;

    public TimelineUsedEvent(Entity player, Entity target, string timeline)
    {
        Player = player;
        Target = target;
        Timeline = timeline;
    }
}
