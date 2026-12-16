using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Interaction;

/// <summary>
/// One that interacts, a row of the <c>interactor</c> kind: its definition and how it finds its focus, whether the player's actions
/// drive it, what it looks at and the offers shown there, the interaction under way and the one asked for out of its reach.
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

    public Entity PendingTarget;
    public Tag PendingInput;

    public bool IsInteracting
    {
        get
        {
            return Offer >= 0;
        }
    }
}
