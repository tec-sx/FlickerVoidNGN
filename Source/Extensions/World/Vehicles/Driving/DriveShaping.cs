using System;
using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Extensions.Vehicles.Driving;

/// <summary>How what a driver asks becomes what the wheels are told, by how fast the vehicle goes and what its file says.</summary>
internal static class DriveShaping
{
    // In metres a second: how much slower than its top speed the pull starts to fade and how much faster the engine holds it with
    // all its brakes, how slow it must be to go the other way, and under what it is held where it stands.
    private const float Fade = 1.5f;
    private const float TurningBack = 0.5f;
    private const float Standing = 0.3f;

    private const float RollOutBrake = 0.5f;

    /// <summary>
    /// The share of the lock there is at the speed: nearly all of it up to the steering's speed, and past it so much less that a
    /// corner pulls no harder the faster it is driven.
    /// </summary>
    public static float GetLock(float speed, VehicleDrive drive)
    {
        float share = speed * speed / (drive.SteerSpeed * drive.SteerSpeed);
        return 1 / MathF.Sqrt(1 + (share * share));
    }

    /// <summary>The lock a moment later: toward what is asked, less far the faster it goes, no faster than hands turn a wheel.</summary>
    public static float Steer(float steer, float asked, float speed, VehicleDrive drive, float seconds)
    {
        float wanted = Math.Clamp(asked, -1, 1) * GetLock(speed, drive);
        float most = 2 / drive.SteerSeconds * seconds;
        float change = Math.Clamp(wanted - steer, -most, most);
        return steer + change;
    }

    /// <summary>
    /// The pull and the brakes: a pull against the way it rolls brakes until it all but stands, the pull fades at the top speed, past
    /// which the engine holds it back, as down a hill, and with nothing pressed the engine brakes and, once it stands, holds it, on a
    /// slope too. The steering is left as asked.
    /// </summary>
    public static VehicleControls Shape(in VehicleControls asked, float speed, VehicleDrive drive)
    {
        VehicleControls shaped = asked;
        float fast = MathF.Abs(speed);
        if (IsAgainst(in asked, speed))
        {
            shaped.Throttle = 0;
            shaped.Brake = MathF.Max(asked.Brake, MathF.Abs(asked.Throttle));
            return shaped;
        }

        float top = drive.TopSpeed;
        if (asked.Throttle < 0 || (asked.Throttle == 0 && speed < 0))
        {
            top = drive.ReverseSpeed;
        }

        float left = (top - fast) / Fade;
        float held = Math.Clamp(-left, 0, 1);
        shaped.Brake = MathF.Max(asked.Brake, held);
        if (asked.Throttle != 0)
        {
            shaped.Throttle = asked.Throttle * Math.Clamp(left, 0, 1);
        }
        else if (fast < Standing)
        {
            shaped.Brake = 1;
            shaped.HandBrake = 1;
        }
        else if (asked.Brake == 0)
        {
            shaped.Brake = MathF.Max(drive.EngineBrake, held);
        }

        return shaped;
    }

    /// <summary>Whether its driver brakes, by the pedal or with a pull against the way it rolls, or stands on the brakes; the engine's hold is none.</summary>
    public static bool IsBraking(in VehicleControls asked, float speed)
    {
        bool stands = asked.Throttle == 0 && MathF.Abs(speed) < Standing;
        return asked.Brake > 0 || stands || IsAgainst(in asked, speed);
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

    private static bool IsAgainst(in VehicleControls asked, float speed)
    {
        return asked.Throttle * speed < 0 && MathF.Abs(speed) > TurningBack;
    }
}
