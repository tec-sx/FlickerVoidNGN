using System;
using System.Numerics;
using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Extensions.Vehicles.Boats;

/// <summary>
/// How an oar moves with the strokes: in the first half of one its blade stands upright in the water and goes from the bow to the
/// stern, in the last it comes back flat over the water. At rest it lies as it is drawn.
/// </summary>
internal static class OarStroke
{
    // In radians: how far the blade is let down for a pull and lifted for the way back.
    private const float Dip = 0.2f;
    private const float Lift = 0.1f;

    // How soon in a stroke the blade is down, and how much of a stroke the lock takes from one oar and gives the other.
    private const float Haste = 2.5f;
    private const float Uneven = 0.5f;

    // Seconds from rest to whole strokes.
    private const float SettleSeconds = 0.5f;

    /// <summary>How hard it is rowed a moment later: toward 1 ahead, -1 back and 0 at rest.</summary>
    public static float Settle(float rowing, float pull, float seconds)
    {
        float most = seconds / SettleSeconds;
        float change = Math.Clamp(MathF.Sign(pull) - rowing, -most, most);
        return rowing + change;
    }

    public static Quaternion Turn(in VehicleMove move, Vehicle vehicle)
    {
        float side = MathF.Sign(move.Axis.X);
        float share = Math.Clamp(vehicle.Rowing + (Uneven * vehicle.Steer * side), -1, 1);
        float down = Math.Clamp(Haste * MathF.Sin(MathF.Tau * vehicle.Stroke), -1, 1);
        float fallen = -Lift * down;
        float upright = 0;
        if (down > 0)
        {
            fallen = -Dip * down;
            upright = MathF.PI / 2 * down;
        }

        float weight = MathF.Min(MathF.Abs(share) * 2, 1);
        float swept = float.DegreesToRadians(move.Angle) * share * MathF.Cos(MathF.Tau * vehicle.Stroke);
        Quaternion sweep = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -side * swept);
        Quaternion lift = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, side * fallen * weight);
        Quaternion feather = Quaternion.CreateFromAxisAngle(move.Axis, upright * weight);
        return sweep * lift * feather;
    }
}
