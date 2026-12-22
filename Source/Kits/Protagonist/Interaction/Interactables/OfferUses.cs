using System.Runtime.CompilerServices;

namespace Straylight.Kits.Interaction.Interactables;

/// <summary>The uses left of each of an interactable's offers, in its row.</summary>
[InlineArray(InteractableDefinition.MaxOffers)]
public struct OfferUses
{
    private int _first;
}
