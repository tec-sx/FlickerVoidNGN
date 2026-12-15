using System;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>Who waits for a timeline asked for and what to call once it ends, or once it is refused without playing.</summary>
public sealed class TimelineWait
{
    public readonly object Owner;

    public readonly Action Done;

    public TimelineWait(object owner, Action done)
    {
        Owner = owner;
        Done = done;
    }
}
