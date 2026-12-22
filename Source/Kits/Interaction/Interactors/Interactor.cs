using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Kits.Interaction.Interactables;

namespace Straylight.Kits.Interaction.Interactors;

/// <summary>
/// One that interacts, a row of the <c>interactor</c> kind: its definition and how it finds its focus, whether the player's actions
/// drive it, what it looks at and the offers shown there, the interaction under way, the one asked for out of its
/// reach, and what it last did that it does not do again by itself while it stays there.
/// </summary>
public struct Interactor
{
    public InteractorDefinition Definition;
    public FocusModeType Mode;
    public bool IsPlayer;
    public bool Granted;

    public Entity Focus;
    public int OfferCount;
    public OfferViews Offers;

    public Entity Target;
    public int Offer;
    public Tag Input;
    public Tag Action;
    public float Time;
    public int Presses;
    public bool Held;

    /// <summary>Whether what is under way was asked for rather than pressed, so its key being up does not let it go.</summary>
    public bool Asked;

    public Entity PendingTarget;
    public Tag PendingInput;

    public Entity Done;
    public int DoneOffers;

    public bool IsInteracting
    {
        get
        {
            return Offer >= 0;
        }
    }
}
