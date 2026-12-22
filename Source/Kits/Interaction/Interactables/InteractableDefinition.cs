using System;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Interaction.Interactables;

/// <summary>
/// A kind of thing to interact with (<c>"type": "interactable"</c>): its kind under <c>Interactable</c>, up to four offers, a cooldown
/// after each use, the kinds of interactors it takes (none: any), whether a wall between hides it, the reach it asks (0: the
/// interactor's) and the height of the point it is looked at by.
/// </summary>
public sealed class InteractableDefinition : Definition
{
    public const int MaxOffers = 4;

    public Tag Kind;
    public InteractionOffer[] Offers = Array.Empty<InteractionOffer>();
    public float Cooldown;
    public Tag[] Accepts = Array.Empty<Tag>();
    public bool Occluded;
    public float Reach;
    public float Height = 0.5f;
}
