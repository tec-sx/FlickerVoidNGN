using Straylight.Framework.Texts;

namespace Straylight.Extensions.Acts.Placing;

/// <summary>What the player is told of an act that can't start.</summary>
internal static class ActTexts
{
    public static readonly LocalizedText Busy = new LocalizedText("Acts.Refusal.Busy", "Busy already", "Somebody is in another act.");
    public static readonly LocalizedText InUse = new LocalizedText("Acts.Refusal.InUse", "In use", "The thing to lift is held, sat on or broken.");
    public static readonly LocalizedText TooHeavy = new LocalizedText("Acts.Refusal.TooHeavy", "Too heavy", "For as many as are there.");
    public static readonly LocalizedText TooFar = new LocalizedText("Acts.Refusal.TooFar", "Too far away", null);
    public static readonly LocalizedText WrongSide = new LocalizedText("Acts.Refusal.WrongSide", "Not from this side", null);
    public static readonly LocalizedText WrongHeight = new LocalizedText("Acts.Refusal.WrongHeight", "Too tall or too short", null);
    public static readonly LocalizedText WrongPlace = new LocalizedText("Acts.Refusal.WrongPlace", "Not in this place", "There is no wall to lean on, or no table beside.");
    public static readonly LocalizedText NoGround = new LocalizedText("Acts.Refusal.NoGround", "No footing here", "The ground is missing or uneven.");
    public static readonly LocalizedText NoRoom = new LocalizedText("Acts.Refusal.NoRoom", "No room here", null);
    public static readonly LocalizedText Nobody = new LocalizedText("Acts.Refusal.Nobody", "Nobody to help", "A role stays empty.");
    public static readonly LocalizedText NotNow = new LocalizedText("Acts.Refusal.NotNow", "Not now", "Somebody is not as the act needs them.");
}
