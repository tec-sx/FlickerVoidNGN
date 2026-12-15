using Straylight.Framework.Entities;

namespace Straylight.Framework.Gameplay.Animation.Timelines;

/// <summary>
/// What a place finder is asked for: the place of the name on the entity, for the user playing the timeline; the user is none and
/// the timeline null when the game asks outside any play.
/// </summary>
public readonly struct PlaceAsk
{
    public PlaceAsk(Entity entity, string name, Entity user, Timeline? timeline)
    {
        Entity = entity;
        Name = name;
        User = user;
        Timeline = timeline;
    }

    public readonly Entity Entity;

    public readonly string Name;

    public readonly Entity User;

    public readonly Timeline? Timeline;
}
