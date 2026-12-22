using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Physics.Triggers;

/// <summary>Something entered or left an area: the area, who, and the area's kind.</summary>
public readonly struct TriggerEvent
{
    public readonly Entity Trigger;
    public readonly Entity Other;
    public readonly Tag Kind;

    public TriggerEvent(Entity trigger, Entity other, Tag kind)
    {
        Trigger = trigger;
        Other = other;
        Kind = kind;
    }
}
