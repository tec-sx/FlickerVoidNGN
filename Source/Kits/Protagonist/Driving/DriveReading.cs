using Straylight.Extensions.Vehicles.Lamps;
using Straylight.Framework.Entities;

namespace Straylight.Kits.Driving;

/// <summary>What the player's dashboard shows this frame; the vehicle is none while the player does not drive.</summary>
public struct DriveReading
{
    public Entity Vehicle;

    /// <summary>In kilometres an hour, never under 0.</summary>
    public float Speed;
    public bool IsReversing;
    public bool IsLit;
    public IndicatorType Indicators;
    public bool IsHandBrakeOn;
    public bool IsStalled;

    /// <summary>The worst of its sides, from 1, sound, to 0, wrecked.</summary>
    public float Condition;
}
