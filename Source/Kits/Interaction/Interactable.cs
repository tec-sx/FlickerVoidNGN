namespace Straylight.Kits.Interaction;

/// <summary>A thing to interact with, a row of the <c>interactable</c> kind: its definition, whether it is on, whether one is using it, its cooldown and the uses left of its offers.</summary>
public struct Interactable
{
    public InteractableDefinition Definition;
    public bool Enabled;
    public bool Busy;
    public float CooldownLeft;
    public OfferUses Uses;
}
