namespace Straylight.Kits.Driving;

/// <summary>How the player drives, set by the game before it loads: the actions of its input map and how the camera behaves.</summary>
public sealed class DrivingSetup
{
    /// <summary>The input context held while the player drives.</summary>
    public string Context = "Input.Context.Driving";

    /// <summary>A direction: up pulls, down goes back, left and right steer.</summary>
    public string Move = "Input.Drive.Move";

    /// <summary>From 0 to 1, added to the pull.</summary>
    public string Accelerate = "Input.Drive.Accelerate";

    /// <summary>From 0 to 1.</summary>
    public string Brake = "Input.Drive.Brake";
    public string HandBrake = "Input.Drive.HandBrake";
    public string Lamps = "Input.Drive.Lamps";
    public string Horn = "Input.Drive.Horn";

    /// <summary>Hangs the trailer near on, or lets go the one it tows.</summary>
    public string Trailer = "Input.Drive.Trailer";
    public string Leave = "Input.Drive.Leave";

    /// <summary>Whether the picture follows the vehicle; without it the scene's cameras stay in charge.</summary>
    public bool MovesCamera = true;

    /// <summary>Seconds of its way the picture looks ahead of the vehicle.</summary>
    public float LookAhead = 0.6f;

    /// <summary>How much wider the picture is at top speed: 0.35 shows 35% more.</summary>
    public float ZoomOut = 0.35f;

    /// <summary>Seconds the picture takes to go over to the vehicle and back.</summary>
    public float BlendSeconds = 0.6f;
}
