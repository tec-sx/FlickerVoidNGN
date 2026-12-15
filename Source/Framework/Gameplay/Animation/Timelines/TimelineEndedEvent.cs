using Straylight.Framework.Entities;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>Sent when a timeline ends: played to its end, cut short or stopped.</summary>
public readonly struct TimelineEndedEvent
{
    public readonly Entity Player;

    public readonly string Timeline;

    public readonly bool Cut;

    public TimelineEndedEvent(Entity player, string timeline, bool cut)
    {
        Player = player;
        Timeline = timeline;
        Cut = cut;
    }
}
