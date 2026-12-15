using Straylight.Framework.Entities;

namespace Straylight.Framework.Gameplay.Animation.Animators;

/// <summary>A sound an animation asks to be played on an entity, such as a timeline's sound clip; the audio plays it there.</summary>
public readonly struct AnimationSound
{
    public readonly Entity Entity;

    public readonly string Sound;

    public readonly float Delay;

    public AnimationSound(Entity entity, string sound, float delay)
    {
        Entity = entity;
        Sound = sound;
        Delay = delay;
    }
}
