namespace Straylight.Extensions.Vehicles.Files;

/// <summary>
/// What a vehicle is heard as, each a <c>.slsound</c> or a sound file, empty for none. The engine is two loops, turning over and
/// under way, each recorded at so many revolutions a minute; the tyres roll and skid, and the wind rushes past.
/// </summary>
public sealed class VehicleSounds
{
    public string Idle = string.Empty;
    public string Running = string.Empty;
    public float IdleRpm;
    public float RunningRpm;

    /// <summary>How often the note falls back on the way to the top speed, as if it changed gear.</summary>
    public int Gears;

    public string Tyres = string.Empty;
    public string Skid = string.Empty;
    public string Wind = string.Empty;

    /// <summary>A driver sits down, and leaves.</summary>
    public string Start = string.Empty;
    public string Stop = string.Empty;

    public string Horn = string.Empty;
    public string Door = string.Empty;

    /// <summary>The oars go into the water.</summary>
    public string Stroke = string.Empty;

    /// <summary>It is knocked, and hard enough to wreck.</summary>
    public string Knock = string.Empty;
    public string Crash = string.Empty;
}
