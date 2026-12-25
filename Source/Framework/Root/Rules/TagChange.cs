using Straylight.Framework.Entities;

namespace Straylight.Framework.Rules;

/// <summary>A tag an entity was given for the first time, or lost when its last grant was taken back.</summary>
public readonly struct TagChange
{
    public readonly Entity Entity;
    public readonly Tag Tag;
    public readonly bool Granted;

    public TagChange(Entity entity, Tag tag, bool granted)
    {
        Entity = entity;
        Tag = tag;
        Granted = granted;
    }
}
