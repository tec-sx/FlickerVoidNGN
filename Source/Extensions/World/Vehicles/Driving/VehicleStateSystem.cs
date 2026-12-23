using System;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Wheels;

namespace Straylight.Extensions.Vehicles.Driving;

/// <summary>
/// After the bodies have moved: turns the wheels of the vehicles that rolled, and makes those of files changed on disk again, while
/// editing too.
/// </summary>
internal sealed class VehicleStateSystem : GameSystem
{
    private readonly Game _game;
    private readonly VehicleTable _vehicles;

    public VehicleStateSystem(Game game, VehicleTable vehicles)
        : base("Vehicle state")
    {
        _game = game;
        _vehicles = vehicles;
        RunsWhileEditing = true;
        RunsWhilePaused = true;
    }

    public override void Update(in FrameTime time)
    {
        _vehicles.FollowFiles();
        if (time.Seconds == 0)
        {
            return;
        }

        ReadOnlySpan<Entity> awake = _game.Physics.Wheels.Awake;
        for (int i = 0; i < awake.Length; i++)
        {
            Vehicle? vehicle = _vehicles.Find(awake[i]);
            if (vehicle is not null)
            {
                TurnWheels(vehicle);
            }
        }
    }

    private void TurnWheels(Vehicle vehicle)
    {
        Span<WheelState> states = stackalloc WheelState[WheeledTable.MostWheels];
        _game.Physics.Wheels.GetWheels(vehicle.Entity, states);
        for (int i = 0; i < vehicle.Wheels.Length; i++)
        {
            ref WheelState state = ref states[i];
            Transform place = VehicleTable.PlaceWheel(state.Position, state.Rotation);
            _game.Transforms.SetLocal(vehicle.Wheels[i], in place);
        }
    }
}
