using System.Runtime.CompilerServices;

namespace Straylight.Kits.Interaction.Interactables;

/// <summary>The offers an interactor's focus shows, in its row.</summary>
[InlineArray(InteractableDefinition.MaxOffers)]
public struct OfferViews
{
    private OfferView _first;
}
