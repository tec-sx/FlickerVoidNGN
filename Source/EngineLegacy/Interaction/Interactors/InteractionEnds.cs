using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Interaction.Interactors;

/// <summary>The <c>Interaction.Cancel.*</c> tags interactions end with, as the Unreal system named them.</summary>
public static class InteractionEnds
{
    public static readonly Tag WalkedAway = new("Interaction.Cancel.WalkedAway");
    public static readonly Tag OfferExpired = new("Interaction.Cancel.OfferExpired");
    public static readonly Tag FocusLost = new("Interaction.Cancel.FocusLost");
    public static readonly Tag Suppressed = new("Interaction.Cancel.Suppressed");
    public static readonly Tag RequirementFailed = new("Interaction.Cancel.RequirementFailed");
    public static readonly Tag Player = new("Interaction.Cancel.Player");
    public static readonly Tag Released = new("Interaction.Cancel.Released");
    public static readonly Tag Timeout = new("Interaction.Cancel.Timeout");

    /// <summary>The tag of a way to fail; none for success.</summary>
    public static Tag ToReason(InteractionEnd end)
    {
        switch (end)
        {
            case InteractionEnd.FocusLost:
                return FocusLost;
            case InteractionEnd.OutOfReach:
                return WalkedAway;
            case InteractionEnd.RequirementFailed:
                return RequirementFailed;
            case InteractionEnd.Released:
                return Released;
            case InteractionEnd.TimedOut:
                return Timeout;
            case InteractionEnd.Cancelled:
                return Player;
            case InteractionEnd.Removed:
                return OfferExpired;
            case InteractionEnd.Suppressed:
                return Suppressed;
            default:
                return default;
        }
    }
}
