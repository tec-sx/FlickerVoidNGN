using System.Numerics;

using FlickerVoid.EngineLegacy.Gameplay.Definitions;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.EngineLegacy.Interaction.Interactables;

/// <summary>
/// What can be done with a kind of interactable (a door, a lever, a chest), by whom, how long it rests between uses, how interactors'
/// traces find it and where its focus indicator shows.
/// </summary>
public sealed class InteractableDefinition : Definition, ICheckedContent
{
    /// <summary>The root of the action tags offers do.</summary>
    public static readonly Tag ActionRoot = new("Interaction.Action");

    /// <summary>
    /// What kind of interactable it is, under <c>Interactable</c>, such as <c>Interactable.Door</c>: the focus indicator and the timeline
    /// a character uses it with are chosen by it.
    /// </summary>
    public Tag Kind { get; set; } = new("Interactable");

    /// <summary>At most three; offers sharing an input are tried heaviest first, so one click unlocks a locked door and opens an unlocked one.</summary>
    public List<InteractionOffer> Offers { get; set; } = [];

    /// <summary>Whether the interface lists the offers while it is focused; simple interactables show only the focus indicator.</summary>
    public bool ShowOffers { get; set; } = true;

    public FocusIndicatorAnchor FocusIndicatorAnchor { get; set; } = FocusIndicatorAnchor.Center;

    /// <summary>Metres from the anchor, in the interactable's space.</summary>
    public Vector3 FocusIndicatorOffset { get; set; }

    /// <summary>Seconds it rests after a use before it can be used again.</summary>
    public float Cooldown { get; set; }

    /// <summary>The kinds of interactor that may use it (<see cref="Interactors.Interactor.Kind"/>, or a parent tag of it); empty lets any use it.</summary>
    public List<Tag> CompatibleInteractors { get; set; } = [];

    /// <summary>The detection channel only traces of the same channel find it on; none is the default channel.</summary>
    public Tag Channel { get; set; }

    /// <summary>Scales its score when a trace finds several: a heavier interactable wins unless it is clearly off to the side.</summary>
    public int DetectionWeight { get; set; } = 1;

    /// <summary>Which of its points a trace must see before focusing it.</summary>
    public OcclusionMode Occlusion { get; set; } = OcclusionMode.Default;

    /// <summary>The name of the nested entity an <see cref="OcclusionMode.Socket"/> test looks at.</summary>
    public string OcclusionSocket { get; set; } = string.Empty;

    /// <summary>Whether an interactor of <paramref name="kind"/> may use it.</summary>
    public bool Accepts(Tag kind)
    {
        if (CompatibleInteractors.Count == 0)
        {
            return true;
        }

        foreach (Tag compatible in CompatibleInteractors)
        {
            if (kind.MatchesTag(compatible))
            {
                return true;
            }
        }

        return false;
    }

    public void Check(ICollection<string> problems)
    {
        if (Offers.Count == 0)
        {
            problems.Add("It offers nothing, so it can never be used.");
        }

        HashSet<(Tag Input, Tag Action)> seen = [];
        foreach (InteractionOffer offer in Offers)
        {
            string input = offer.Input.Name;
            if (!offer.Input.IsValid)
            {
                problems.Add("An offer has no input.");
            }
            else if (!seen.Add((offer.Input, offer.Action)))
            {
                problems.Add($"More than one offer for {input} does {offer.Action.Name}.");
            }

            if (!offer.Action.IsValid)
            {
                problems.Add($"The offer for {input} has no action.");
            }
            else if (!offer.Action.MatchesTag(ActionRoot))
            {
                problems.Add($"The offer for {input} does {offer.Action.Name}, which is not under {ActionRoot.Name}.");
            }

            if (offer.Uses == 0)
            {
                problems.Add($"The offer for {input} has no uses, so it can never be done.");
            }

            if (offer.Effects.Effects.Contains(null!))
            {
                problems.Add($"The offer for {input} has an empty effect.");
            }
        }

        if (Occlusion == OcclusionMode.Socket && OcclusionSocket.Length == 0)
        {
            problems.Add("Its occlusion test looks at a socket it doesn't name.");
        }
    }
}
