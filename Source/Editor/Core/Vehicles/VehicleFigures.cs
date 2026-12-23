using System;
using System.Numerics;

using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Editor.Core.Vehicles;

/// <summary>
/// What a vehicle's numbers come to on the road, worked out as the creator's drawings show it: its pull over its speed, how soon it is
/// fast, what it climbs, how tight it turns, how far it brakes and how it leans. Close to what a test drive measures, never exact.
/// </summary>
public static class VehicleFigures
{
    public const float KilometresAnHour = 3.6f;

    private const float Gravity = 9.81f;

    // The engine turns at its redline a little over the top speed, as the extension gears it.
    private const float TopShare = 1.1f;

    // What of the engine's pull reaches the road, and how long the driver takes to press, by the four presets driven.
    private const float Carried = 0.72f;
    private const float Pressing = 0.4f;

    // Under the top speed by this much the pull fades, in metres a second.
    private const float Fade = 1.5f;

    // A car turns wider than its wheels point, and brakes a little less than its tyres could.
    private const float Wider = 1.22f;
    private const float Braked = 0.82f;

    private static readonly Vector2[] FlatPull = new Vector2[] { new Vector2(0, 1), new Vector2(0.45f, 1), new Vector2(1, 0.45f) };

    /// <summary>The points of the share of the torque over the share of the redline: the file's own, or the even pull it has without.</summary>
    public static Vector2[] GetCurve(VehicleDrive drive)
    {
        if (drive.Curve.Length == 0)
        {
            return FlatPull;
        }

        return drive.Curve;
    }

    /// <summary>The share of the torque at the share of the redline.</summary>
    public static float GetTorque(Vector2[] curve, float share)
    {
        if (share <= curve[0].X)
        {
            return curve[0].Y;
        }

        for (int i = 1; i < curve.Length; i++)
        {
            if (share <= curve[i].X)
            {
                float room = MathF.Max(curve[i].X - curve[i - 1].X, 1e-4f);
                return float.Lerp(curve[i - 1].Y, curve[i].Y, (share - curve[i - 1].X) / room);
            }
        }

        return curve[curve.Length - 1].Y;
    }

    /// <summary>How hard it pulls at the speed with the pedal down, in metres a second squared.</summary>
    public static float GetPull(VehicleFile file, float speed)
    {
        VehicleDrive drive = file.Drive;
        if (drive.TopSpeed <= 0)
        {
            return 0;
        }

        float redline = drive.Redline * MathF.Tau / 60;
        float share = speed / (drive.TopSpeed * TopShare);
        float torque = GetTorque(GetCurve(drive), share) * drive.Torque;
        float pull = torque * redline / (drive.TopSpeed * TopShare) / file.Mass * Carried;
        float fades = Math.Clamp((drive.TopSpeed - speed) / Fade, 0, 1);
        return MathF.Min(pull, GetHeld(file)) * fades;
    }

    /// <summary>The most its driven wheels hold on a dry road, in metres a second squared.</summary>
    public static float GetHeld(VehicleFile file)
    {
        VehicleAxle[] axles = file.Wheels.Axles;
        int driven = 0;
        for (int i = 0; i < axles.Length; i++)
        {
            if (axles[i].Driven)
            {
                driven++;
            }
        }

        if (axles.Length == 0)
        {
            return 0;
        }

        return Gravity * file.Drive.Grip * driven / axles.Length;
    }

    /// <summary>Seconds from standing still to the speed; endless when it never gets there.</summary>
    public static float GetSeconds(VehicleFile file, float speed)
    {
        const float Step = 1f / 60;
        const float Longest = 60;
        float reached = 0;
        for (float seconds = 0; seconds < Longest; seconds += Step)
        {
            if (reached >= speed)
            {
                return seconds + Pressing;
            }

            reached += GetPull(file, reached) * Step;
        }

        return float.PositiveInfinity;
    }

    /// <summary>The steepest slope it starts on, in percent.</summary>
    public static float GetClimb(VehicleFile file)
    {
        float share = Math.Clamp(GetPull(file, 0) / Gravity, 0, 0.99f);
        return share / MathF.Sqrt(1 - (share * share)) * 100;
    }

    /// <summary>The circle its outer wheel draws at full lock, across, in metres; 0 when nothing steers.</summary>
    public static float GetTurningCircle(VehicleFile file)
    {
        VehicleAxle[] axles = file.Wheels.Axles;
        float steer = GetSteer(file);
        if (steer <= 0 || axles.Length < 2)
        {
            return 0;
        }

        float wheelbase = VehicleReshape.GetWheelbase(file);
        float angle = steer * MathF.PI / 180;
        return ((2 * wheelbase / MathF.Tan(angle)) + axles[0].HalfTrack) * Wider;
    }

    /// <summary>How far the wheel that steers most turns, in degrees.</summary>
    public static float GetSteer(VehicleFile file)
    {
        float most = 0;
        for (int i = 0; i < file.Wheels.Axles.Length; i++)
        {
            most = MathF.Max(most, MathF.Abs(file.Wheels.Axles[i].Steer));
        }

        return most;
    }

    /// <summary>Metres from the speed to a stand on a dry road.</summary>
    public static float GetBraking(VehicleFile file, float speed)
    {
        float brakes = 0;
        for (int i = 0; i < file.Wheels.Axles.Length; i++)
        {
            brakes += file.Wheels.Axles[i].Brake * file.Wheels.Axles[i].WheelCount;
        }

        float slows = MathF.Min(brakes / (file.Wheels.Radius * file.Mass), Gravity * file.Drive.Grip * Braked);
        return speed * speed / (2 * MathF.Max(slows, 0.1f));
    }

    /// <summary>
    /// How far it leans out of a turn as hard as its tyres hold, in degrees: its weight's middle over the ground against its springs
    /// and the bar between them. A motorcycle leans into its turns as far as its file says.
    /// </summary>
    public static float GetLean(VehicleFile file)
    {
        if (file.Drive.Lean > 0)
        {
            return file.Drive.Lean;
        }

        VehicleAxle[] axles = file.Wheels.Axles;
        if (axles.Length == 0)
        {
            return 0;
        }

        float carried = file.Mass / MathF.Max(file.Wheels.Count, 1);
        float stiff = 0;
        for (int i = 0; i < axles.Length; i++)
        {
            float round = MathF.Tau * axles[i].Frequency;
            float spring = carried * round * round;
            float half = axles[i].HalfTrack;
            stiff += ((2 * spring) + (4 * file.Drive.AntiRoll)) * half * half;
        }

        if (stiff <= 0)
        {
            return 0;
        }

        float pushed = file.Mass * Gravity * file.Drive.Grip * file.CenterOfMass.Y;
        return MathF.Atan(pushed / stiff) * 180 / MathF.PI;
    }

    /// <summary>Whether it falls over before its tyres slide.</summary>
    public static bool RollsOver(VehicleFile file)
    {
        if (file.Drive.Lean > 0)
        {
            return false;
        }

        float narrowest = float.MaxValue;
        for (int i = 0; i < file.Wheels.Axles.Length; i++)
        {
            narrowest = MathF.Min(narrowest, file.Wheels.Axles[i].HalfTrack);
        }

        return file.CenterOfMass.Y * file.Drive.Grip > narrowest;
    }
}
