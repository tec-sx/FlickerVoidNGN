using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Interaction.Interactables;

/// <summary>
/// One thing an interactable lets an interactor do: <c>{ "input": "Input.Use", "action": "Interaction.Action.Ring", "gesture": "hold",
/// "seconds": 1, "display": { "key": ..., "text": "Ring" }, "conditions": [ ... ], "check": "Check.Bell", "needs": { ... },
/// "hideWhenFailed": false, "effects": [ ... ], "failedEffects": [ ... ], "weight": 0, "uses": -1 }</c>. Conditions are asked with the
/// interactor as instigator and the interactable as target; the check is rolled once it is done, and says which effects follow.
/// </summary>
public sealed class InteractionOffer : Requirement
{
    /// <summary>The action of the input map that does it; none takes the kit's default.</summary>
    public Tag Input;

    /// <summary>What is done, under <c>Interaction.Action</c>; an interactor may block a branch of them.</summary>
    public Tag Action;

    public GestureType Gesture;

    /// <summary>A hold's or a hover's length, or the time a mash's presses must come inside.</summary>
    public float Seconds = 1;

    /// <summary>The presses a mash needs.</summary>
    public int Presses = 5;

    public LocalizedText Display;

    /// <summary>Not shown at all while it can't be tried, rather than shown with what it needs.</summary>
    public bool HideWhenFailed;

    public EffectList Effects = EffectList.Empty;

    /// <summary>What happens instead when its check is failed.</summary>
    public EffectList FailedEffects = EffectList.Empty;

    /// <summary>The heavier of two offers on one input is done.</summary>
    public int Weight;

    /// <summary>How many times it can be done; -1 for no end.</summary>
    public int Uses = -1;
}
