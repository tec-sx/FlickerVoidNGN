using Straylight.Framework.Entities;

namespace Straylight.Kits.Interaction.Interactables;

/// <summary>A thing to interact with, a row of the <c>interactable</c> kind: its definition, whether it is on, who is using which of its offers, its cooldown and the uses left of its offers.</summary>
public struct Interactable
{
    public InteractableDefinition Definition;
    public bool Enabled;
    public Entity User;
    public int UsedOffer;
    public float CooldownLeft;
    public OfferUses Uses;
}
