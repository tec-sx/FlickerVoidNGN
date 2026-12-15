namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>
/// A timeline's lane, checked: the binding it plays on by index, its clips and events in order, and for each clip the binding of its
/// item (an attachment's) and of its place (a warp's, look's or reach's), -1 where it has none, and the name a warp clip's place is
/// given to the characters' warp nodes under.
/// </summary>
public sealed class TimelineTrack
{
    public readonly TimelineLane Lane;

    public readonly int Binding;

    public readonly TimelineClip[] Clips;

    public readonly int[] Items;

    public readonly int[] Places;

    public readonly TimelineEvent[] Events;

    public readonly string[] WarpNames;

    public TimelineTrack(TimelineLane lane, int binding, TimelineClip[] clips, int[] items, int[] places, TimelineEvent[] events, string[] warpNames)
    {
        Lane = lane;
        Binding = binding;
        Clips = clips;
        Items = items;
        Places = places;
        Events = events;
        WarpNames = warpNames;
    }
}
