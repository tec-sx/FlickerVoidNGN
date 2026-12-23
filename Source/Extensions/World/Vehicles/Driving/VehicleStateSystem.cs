using Straylight.Framework;

namespace Straylight.Extensions.Vehicles;

/// <summary>After the bodies have moved: makes the vehicles of files changed on disk again, in play and while editing.</summary>
internal sealed class VehicleStateSystem : GameSystem
{
    private readonly VehicleTable _vehicles;

    public VehicleStateSystem(VehicleTable vehicles)
        : base("Vehicle state")
    {
        _vehicles = vehicles;
        RunsWhileEditing = true;
        RunsWhilePaused = true;
    }

    public override void Update(in FrameTime time)
    {
        _vehicles.FollowFiles();
    }
}
