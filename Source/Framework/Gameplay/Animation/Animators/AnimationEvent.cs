using Straylight.Framework.Entities;

namespace Straylight.Framework.Gameplay.Animation.Animators;

/// <summary>
/// A clip's or a timeline's event an actor passed in the frame: the actor (or the timeline lane's entity), the event's name,
/// the clip's or timeline's, and how far into the frame it was reached, in seconds of game time.
/// </summary>
public readonly struct AnimationEvent
{
    public readonly Entity Actor;

    public readonly string Name;

    public readonly string Clip;

    public readonly float Delay;

    public AnimationEvent(Entity actor, string name, string clip, float delay)
    {
        Actor = actor;
        Name = name;
        Clip = clip;
        Delay = delay;
    }
}
