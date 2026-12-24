using System;
using System.Numerics;

namespace Straylight.Extensions.Vehicles.Files;

/// <summary>How a vehicle pulls, holds the road and answers its driver.</summary>
public sealed class VehicleDrive
{
    /// <summary>The engine's most, in newton metres.</summary>
    public float Torque;

    /// <summary>Revolutions a minute standing still, and the most it makes.</summary>
    public float Idle;
    public float Redline;

    /// <summary>Points of the share of the torque over the share of the redline; none for a flat pull that falls past its middle.</summary>
    public Vector2[] Curve = Array.Empty<Vector2>();

    /// <summary>In metres a second.</summary>
    public float TopSpeed;
    public float ReverseSpeed;

    /// <summary>How hard the tyres hold a dry road, in the pull of the earth, and the share of it left once they slide.</summary>
    public float Grip;
    public float SlideGrip;

    /// <summary>The bar across each axle, in newtons for each metre one of its wheels stands higher than the other.</summary>
    public float AntiRoll;

    /// <summary>Degrees a motorcycle leans into its turns; 0 for what stands on its wheels.</summary>
    public float Lean;

    /// <summary>The speed up to which the wheels turn nearly as far as at rest; past it so much less that a corner pulls no harder.</summary>
    public float SteerSpeed;

    /// <summary>From lock to lock.</summary>
    public float SteerSeconds;

    /// <summary>The share of the brakes laid on while the driver presses nothing.</summary>
    public float EngineBrake;
}
