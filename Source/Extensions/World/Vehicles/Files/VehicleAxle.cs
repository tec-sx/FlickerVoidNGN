namespace Straylight.Extensions.Vehicles.Files;

/// <summary>An axle with a wheel on each side, or one in the middle when its half track is 0.</summary>
public struct VehicleAxle
{
    /// <summary>How far forward of the vehicle's middle it is.</summary>
    public float Z;

    public float HalfTrack;

    /// <summary>Degrees its wheels turn at full lock.</summary>
    public float Steer;

    public bool Driven;

    /// <summary>Newton metres a wheel.</summary>
    public float Brake;

    public float HandBrake;

    /// <summary>How far a wheel moves up from rest.</summary>
    public float Travel;

    /// <summary>How often a second its springs would bounce.</summary>
    public float Frequency;

    /// <summary>1 stops that bounce at once.</summary>
    public float Damping;

    /// <summary>Degrees a fork is leaned back.</summary>
    public float Caster;

    public readonly int WheelCount
    {
        get
        {
            if (HalfTrack > 0)
            {
                return 2;
            }

            return 1;
        }
    }
}
