using Straylight.Extensions.Vehicles.Towing;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Driving;

/// <summary>What a player reads beside the trailer's key while driving: what it does now, or why it does nothing.</summary>
public static class HitchTexts
{
    public static readonly LocalizedText Hitch = new LocalizedText("Driving.Trailer.Hitch", "Hitch trailer", "The trailer's key, near one.");
    public static readonly LocalizedText Unhitch = new LocalizedText("Driving.Trailer.Unhitch", "Unhitch trailer", "The trailer's key, towing one.");
    public static readonly LocalizedText TooFast = new LocalizedText("Driving.Trailer.TooFast", "Too fast", "Why no trailer is hung on or let go.");
    public static readonly LocalizedText TooFar = new LocalizedText("Driving.Trailer.TooFar", "Back up closer", "The drawbar does not reach the vehicle's ball.");
    public static readonly LocalizedText Taken = new LocalizedText("Driving.Trailer.Taken", "Towed by another", "The trailer hangs on another vehicle.");
    public static readonly LocalizedText Overturned = new LocalizedText("Driving.Trailer.Overturned", "On its side", "The trailer lies on its side.");
    public static readonly LocalizedText NoBall = new LocalizedText("Driving.Trailer.NoBall", "No tow ball", "The vehicle driven cannot tow.");

    /// <summary>What the key does, or would.</summary>
    public static LocalizedText GetName(in DriveReading reading)
    {
        return reading.IsTowing ? Unhitch : Hitch;
    }

    /// <summary>Why it does nothing now; empty while it does.</summary>
    public static LocalizedText GetReason(in DriveReading reading)
    {
        switch (reading.Trailer)
        {
            case HitchStateType.TooFast:
                return TooFast;
            case HitchStateType.TooFar:
                return TooFar;
            case HitchStateType.Taken:
                return Taken;
            case HitchStateType.Overturned:
                return Overturned;
            case HitchStateType.NoBall:
                return NoBall;
            default:
                return new LocalizedText();
        }
    }
}
