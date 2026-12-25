using Straylight.Framework.Texts;

namespace Straylight.Kits.Abilities;

/// <summary>Every word the kit says of its own, for why an ability can't be used.</summary>
public static class AbilityTexts
{
    public static readonly LocalizedText NeedsTarget = new LocalizedText("Ability.NeedsTarget", "Needs a target", "Why an ability can't be used: it is used on something, and nothing is chosen.");
    public static readonly LocalizedText TooFar = new LocalizedText("Ability.TooFar", "Too far", "Why an ability can't be used: what it is used on is out of its range.");
    public static readonly LocalizedText NoUses = new LocalizedText("Ability.NoUses", "No uses left", "Why an ability can't be used: every use of it is spent for now.");
    public static readonly LocalizedText NotYet = new LocalizedText("Ability.NotYet", "Not yet", "Why an ability can't be used: some hours must pass first.");
    public static readonly LocalizedText Busy = new LocalizedText("Ability.Busy", "Busy", "Why an ability can't be used: its user is doing something else.");
}
