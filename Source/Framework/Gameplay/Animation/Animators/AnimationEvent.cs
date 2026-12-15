using Straylight.Framework.Entities;

namespace Straylight.Framework.Gameplay.Animation.Animators;

/// <summary>
/// A clip's or a timeline's event a character passed in the frame: the character (or the timeline lane's entity), the event's name,
/// the clip's or timeline's, and how far into the frame it was reached, in seconds of game time.
/// </summary>
public readonly struct AnimationEvent
{
    public readonly Entity Character;

    public readonly string Name;

    public readonly string Clip;

    public readonly float Delay;

    public AnimationEvent(Entity character, string name, string clip, float delay)
    {
        Character = character;
        Name = name;
        Clip = clip;
        Delay = delay;
    }
}
