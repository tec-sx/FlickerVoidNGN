using System;
using System.Collections.Generic;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Wheels;

namespace Straylight.Extensions.Vehicles.Driving;

/// <summary>
/// After the bodies have moved: turns the wheels, the steering, the wipers and the doors as they go now, tells what befell the
/// vehicles since the last time, and makes those of files changed on disk again, while editing too.
/// </summary>
internal sealed class VehicleStateSystem : GameSystem
{
    // The wipers go to and fro in this many seconds, from this much rain on.
    private const float WipeSeconds = 1.2f;
    private const float WipesFrom = 0.1f;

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
        if (time.Seconds > 0)
        {
            MoveOn(time.Seconds);
        }

        _vehicles.PublishEvents();
    }

    private void MoveOn(float seconds)
    {
        ReadOnlySpan<Entity> awake = _game.Physics.Wheels.Awake;
        for (int i = 0; i < awake.Length; i++)
        {
            Vehicle? vehicle = _vehicles.Find(awake[i]);
            if (vehicle is not null)
            {
                TurnWheels(vehicle);
            }
        }

        bool wipes = _vehicles.GetRain() > WipesFrom;
        List<Vehicle> driven = _vehicles.Driven;
        for (int i = 0; i < driven.Count; i++)
        {
            Vehicle vehicle = driven[i];
            Wipe(vehicle, wipes, seconds);
            TurnParts(vehicle);
            _vehicles.Seats.MoveHands(vehicle);
        }

        _vehicles.SwingDoors(seconds);
    }

    // Wipers finish the way they are on before they rest.
    private static void Wipe(Vehicle vehicle, bool wipes, float seconds)
    {
        if (!wipes && vehicle.Wiping == 0)
        {
            return;
        }

        vehicle.Wiping += seconds / WipeSeconds;
        if (vehicle.Wiping < 1)
        {
            return;
        }

        vehicle.Wiping -= 1;
        if (!wipes)
        {
            vehicle.Wiping = 0;
        }
    }

    private void TurnParts(Vehicle vehicle)
    {
        VehiclePart[] parts = vehicle.File.Parts;
        for (int i = 0; i < parts.Length; i++)
        {
            VehicleMoveType type = parts[i].Move.Type;
            if (type == VehicleMoveType.Steer)
            {
                _vehicles.TurnPart(vehicle, i, vehicle.Steer);
            }
            else if (type == VehicleMoveType.Wiper)
            {
                float across = 0.5f - 0.5f * MathF.Cos(MathF.Tau * vehicle.Wiping);
                _vehicles.TurnPart(vehicle, i, across);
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
