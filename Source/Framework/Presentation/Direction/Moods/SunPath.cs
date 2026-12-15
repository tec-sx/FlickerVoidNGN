using System;
using System.Numerics;

namespace Straylight.Framework.Presentation.Direction.Moods;

/// <summary>
/// The way the sun crosses a place's sky over the day: the place's latitude, which way north lies in the world (degrees turned
/// clockwise seen from above, from -Z) and the sun's declination (0 at an equinox, about 23.44 at midsummer in the north). The moon
/// runs the sun's path behind it by its age.
/// </summary>
public struct SunPath
{
    /// <summary>The days from one new moon to the next.</summary>
    public const float MoonMonthDays = 29.5f;

    private const float DegreesPerHour = 15;
    private const float DayHours = 24;

    public float Latitude;
    public float North;
    public float Declination;

    public SunPath(float latitude, float north, float declination)
    {
        Latitude = latitude;
        North = north;
        Declination = declination;
    }

    /// <summary>The celestial pole the sky turns about: north, as high over the horizon as the latitude (below it south of the equator).</summary>
    public readonly Vector3 Pole
    {
        get
        {
            float latitude = ToRadians(Latitude);
            Vector3 northAxis = NorthAxis();
            return (northAxis * MathF.Cos(latitude)) + (Vector3.UnitY * MathF.Sin(latitude));
        }
    }

    /// <summary>The direction from the ground toward the sun at an hour, noon at 12; below the horizon at night.</summary>
    public readonly Vector3 TowardSun(float hour)
    {
        float hourAngle = ToRadians((hour - 12) * DegreesPerHour);
        float latitude = ToRadians(Latitude);
        float declination = ToRadians(Declination);
        float east = -MathF.Cos(declination) * MathF.Sin(hourAngle);
        float north = (MathF.Cos(latitude) * MathF.Sin(declination)) - (MathF.Sin(latitude) * MathF.Cos(declination) * MathF.Cos(hourAngle));
        float up = (MathF.Sin(latitude) * MathF.Sin(declination)) + (MathF.Cos(latitude) * MathF.Cos(declination) * MathF.Cos(hourAngle));
        float turn = ToRadians(North);
        Vector3 eastAxis = new Vector3(MathF.Cos(turn), 0, MathF.Sin(turn));
        Vector3 northAxis = NorthAxis();
        return (eastAxis * east) + (Vector3.UnitY * up) + (northAxis * north);
    }

    /// <summary>
    /// The direction toward the moon on a day at an hour: the sun's path, behind the sun by the moon's age (the day over
    /// <see cref="MoonMonthDays"/>), beside it when new, opposite it when full, rising later each day.
    /// </summary>
    public readonly Vector3 TowardMoon(int day, float hour)
    {
        double age = day / (double)MoonMonthDays;
        age -= Math.Floor(age);
        float behind = (float)(age * DayHours);
        return TowardSun(hour - behind);
    }

    /// <summary>Sets the way the sun's and the moon's light travel, and the stars' pole, on the sample.</summary>
    public readonly void Apply(int day, float hour, MoodSample sample)
    {
        Vector3 sun = TowardSun(hour);
        Vector3 moon = TowardMoon(day, hour);
        sample.SetVector(MoodValues.SunDirection, -sun);
        sample.SetVector(MoodValues.MoonDirection, -moon);
        sample.SetVector(MoodValues.StarPole, Pole);
    }

    private readonly Vector3 NorthAxis()
    {
        float turn = ToRadians(North);
        return new Vector3(MathF.Sin(turn), 0, -MathF.Cos(turn));
    }

    private static float ToRadians(float degrees)
    {
        return degrees * MathF.PI / 180;
    }
}
