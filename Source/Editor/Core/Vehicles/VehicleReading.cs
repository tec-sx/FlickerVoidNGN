namespace Straylight.Editor.Core.Vehicles;

/// <summary>What a test drive measures: how fast it goes now, and the last time it was driven to 50 km/h and braked from it.</summary>
public struct VehicleReading
{
    /// <summary>In kilometres an hour.</summary>
    public float Speed;

    /// <summary>Seconds from standing still to 50 km/h; 0 until it was reached.</summary>
    public float Seconds;

    /// <summary>Metres from 50 km/h to a stand; 0 until it was braked.</summary>
    public float Metres;
}
