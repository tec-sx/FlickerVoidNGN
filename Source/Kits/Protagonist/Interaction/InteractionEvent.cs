using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Interaction;

/// <summary>One thing that happened to an interactor this frame, in the kit's event list.</summary>
public struct InteractionEvent
{
    public InteractionEventType Type;
    public Entity Interactor;
    public Entity Target;
    public Tag Action;
    public InteractionEndType End;
}
