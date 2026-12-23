using System;
using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Extensions.Vehicles.Driving;

/// <summary>How what a driver asks becomes what the wheels are told, by how fast the vehicle goes and what its file says.</summary>
internal static class DriveShaping
{
    // In metres a second: how much slower than its top speed the pull starts to fade, how slow it must be to go the other way, and
    // under what it is held where it stands.
    private const float Fade = 1.5f;
    private const float TurningBack = 0.5f;
    private const float Standing = 0.3f;

    private const float RollOutBrake = 0.5f;

    /// <summary>The lock a moment later: toward what is asked, less far the faster it goes, no faster than hands turn a wheel.</summary>
    public static float Steer(float steer, float asked, float speed, VehicleDrive drive, float seconds)
    {
        float share = speed / drive.SteerSpeed;
        float wanted = Math.Clamp(asked, -1, 1) / (1 + share * share);
        float most = 2 / drive.SteerSeconds * seconds;
        float change = Math.Clamp(wanted - steer, -most, most);
        return steer + change;
    }

    /// <summary>
    /// The pull and the brakes: a pull against the way it rolls brakes until it all but stands, the pull fades at the top speed, and
    /// with nothing pressed the engine brakes and, once it stands, holds it, on a slope too. The steering is left as asked.
    /// </summary>
    public static VehicleControls Shape(in VehicleControls asked, float speed, VehicleDrive drive)
    {
        VehicleControls shaped = asked;
        float fast = MathF.Abs(speed);
        bool against = asked.Throttle * speed < 0 && fast > TurningBack;
        if (against)
        {
            shaped.Throttle = 0;
            shaped.Brake = MathF.Max(asked.Brake, MathF.Abs(asked.Throttle));
            return shaped;
        }

        if (asked.Throttle != 0)
        {
            float top = drive.TopSpeed;
            if (asked.Throttle < 0)
            {
                top = drive.ReverseSpeed;
            }

            shaped.Throttle = asked.Throttle * Math.Clamp((top - fast) / Fade, 0, 1);
            return shaped;
        }

        if (fast < Standing)
        {
            shaped.Brake = 1;
            shaped.HandBrake = 1;
        }
        else if (asked.Brake == 0)
        {
            shaped.Brake = drive.EngineBrake;
        }

        return shaped;
    }

    /// <summary>What a vehicle nobody drives does: it brakes until it stands, and stands on every brake.</summary>
    public static VehicleControls RollOut(float speed)
    {
        VehicleControls controls = new VehicleControls();
        controls.Brake = RollOutBrake;
        if (MathF.Abs(speed) < VehicleTable.ParkedSpeed)
        {
            controls.Brake = 1;
            controls.HandBrake = 1;
        }

        return controls;
    }
}
