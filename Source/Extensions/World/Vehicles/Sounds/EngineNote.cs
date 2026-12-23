using System;
using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Extensions.Vehicles.Sounds;

/// <summary>
/// The revolutions an engine is heard at, which are not those that pull: with the one gear there is it would whine like a tram, so
/// the note rises and falls back a few times on the way to the top speed, as if it changed gear.
/// </summary>
internal static class EngineNote
{
    // The share of the redline the note rises to, where it starts in each gear after the first, how much of its way a pull adds,
    // and the seconds it takes most of the way to a new note.
    private const float Highest = 0.85f;
    private const float AfterShift = 0.35f;
    private const float OfThrottle = 0.12f;
    private const float Settle = 0.12f;

    /// <summary>The note a vehicle this fast with this pull has.</summary>
    public static float Find(float speed, float throttle, VehicleDrive drive, int gears)
    {
        float share = MathF.Min(MathF.Abs(speed) / drive.TopSpeed, 1);
        float through = share * gears;
        float gear = MathF.Min(MathF.Floor(through), gears - 1);
        float rise = through - gear;
        if (gear > 0)
        {
            rise = AfterShift + ((1 - AfterShift) * rise);
        }

        rise = MathF.Min(rise + (OfThrottle * MathF.Abs(throttle)), 1);
        return drive.Idle + (((drive.Redline * Highest) - drive.Idle) * rise);
    }

    public static float Follow(float rpm, float wanted, float seconds)
    {
        return rpm + ((wanted - rpm) * (1 - MathF.Exp(-seconds / Settle)));
    }

    /// <summary>How much of the loop under way is heard, 0 to 1; the one turning over has the rest, both of equal power.</summary>
    public static float Blend(float rpm, VehicleSounds sounds)
    {
        return Math.Clamp((rpm - sounds.IdleRpm) / (sounds.RunningRpm - sounds.IdleRpm), 0, 1);
    }
}
