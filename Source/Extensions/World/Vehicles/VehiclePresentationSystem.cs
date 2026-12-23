using Straylight.Framework;

namespace Straylight.Extensions.Vehicles;

/// <summary>Before sound and drawing: the lamps blink and light what is near the picture's middle, and the engines, the tyres and the knocks are heard.</summary>
internal sealed class VehiclePresentationSystem : GameSystem
{
    private readonly VehicleTable _vehicles;

    public VehiclePresentationSystem(VehicleTable vehicles)
        : base("Vehicle lamps and sounds")
    {
        _vehicles = vehicles;
        RunsWhileEditing = true;
        RunsWhilePaused = true;
    }

    public override void Update(in FrameTime time)
    {
        _vehicles.Lamps.Update(time.Seconds);
        if (time.Seconds > 0)
        {
            _vehicles.Voices.Update(time.Seconds);
        }
    }
}
