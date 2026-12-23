using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Vehicles.Boats;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Wheels;

namespace Straylight.Extensions.Vehicles.Driving;

/// <summary>
/// After the bodies have moved: turns the wheels, the steering, the oars, the wipers and the doors as they go now, has knocks harm what
/// they met, tells what befell the vehicles since the last time, and makes those of files changed on disk again, while editing too.
/// </summary>
internal sealed class VehicleStateSystem : GameSystem
{
    // The wipers go to and fro in this many seconds, from this much rain on.
    private const float WipeSeconds = 1.2f;
    private const float WipesFrom = 0.1f;

    // How upright its roof is: under the first it lies there once it is this slow, over the last it stands again.
    private const float LiesUnder = 0.2f;
    private const float LiesBelow = 1;
    private const float StandsOver = 0.5f;

    // In metres: a vehicle that stands farther than this from where it was made was moved.
    private const float Moved = 0.05f;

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
        float rain = _vehicles.GetRain();
        ReadOnlySpan<Entity> awake = _game.Physics.Wheels.Awake;
        for (int i = 0; i < awake.Length; i++)
        {
            Vehicle? vehicle = _vehicles.Find(awake[i]);
            if (vehicle is not null)
            {
                TurnWheels(vehicle, rain);
                Look(vehicle);
                _vehicles.Wading.Follow(vehicle);
            }
        }

        List<Vehicle> afloat = _vehicles.Afloat;
        for (int i = 0; i < afloat.Count; i++)
        {
            if (_game.Physics.IsAwake(afloat[i].Entity))
            {
                Look(afloat[i]);
            }
        }

        _vehicles.Wear.TakeKnocks();

        bool wipes = rain > WipesFrom;
        List<Vehicle> running = _vehicles.Running;
        for (int i = 0; i < running.Count; i++)
        {
            Vehicle vehicle = running[i];
            Wipe(vehicle, wipes, seconds);
            TurnParts(vehicle);
            _vehicles.Seats.MoveHands(vehicle);
        }

        _vehicles.SwingDoors(seconds);
    }

    // Whether it still stands on its wheels, where it is parked, and whether it fell out of the world.
    private void Look(Vehicle vehicle)
    {
        Vector3 position = _game.Transforms.GetWorldPosition(vehicle.Entity);
        Quaternion rotation = _game.Transforms.GetWorldRotation(vehicle.Entity);
        if (position.Y < vehicle.ParkedPosition.Y - VehicleTable.FallDepth)
        {
            _vehicles.TellFallen(vehicle);
            _vehicles.ParkAgain(vehicle.Entity);
            return;
        }

        Vector3 up = Vector3.Transform(Vector3.UnitY, rotation);
        Vector3 velocity = _game.Physics.GetVelocity(vehicle.Entity);
        float speed = velocity.Length();
        if (!vehicle.IsOverturned && up.Y < LiesUnder && speed < LiesBelow)
        {
            vehicle.IsOverturned = true;
            VehicleEvent over = new VehicleEvent(vehicle.Entity, VehicleEventType.TurnedOver, Entity.None, 0, 0);
            _vehicles.Tell(in over);
        }
        else if (vehicle.IsOverturned && up.Y > StandsOver)
        {
            vehicle.IsOverturned = false;
            VehicleEvent righted = new VehicleEvent(vehicle.Entity, VehicleEventType.Righted, Entity.None, 0, 0);
            _vehicles.Tell(in righted);
        }

        vehicle.IsUsed |= Vector3.DistanceSquared(position, vehicle.MadePosition) > Moved * Moved;
        if (!vehicle.IsOverturned && !vehicle.Runs && speed < VehicleTable.ParkedSpeed)
        {
            vehicle.ParkedPosition = position;
            vehicle.ParkedRotation = rotation;
        }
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
            else if (type == VehicleMoveType.Oar)
            {
                Quaternion turned = OarStroke.Turn(in parts[i].Move, vehicle);
                _vehicles.TurnPart(vehicle, i, turned);
            }
        }
    }

    private void TurnWheels(Vehicle vehicle, float rain)
    {
        Span<WheelState> states = stackalloc WheelState[WheeledTable.MostWheels];
        _game.Physics.Wheels.GetWheels(vehicle.Entity, states);
        _vehicles.Marks.Follow(vehicle, states, vehicle.File.Wheels.Width, rain);
        vehicle.Slip = 0;
        for (int i = 0; i < vehicle.Wheels.Length; i++)
        {
            if (vehicle.Wheels[i].IsNone)
            {
                continue;
            }

            ref WheelState state = ref states[i];
            if (state.HasContact)
            {
                float slip = MathF.Max(MathF.Abs(state.SlipAlong), MathF.Abs(state.SlipAcross));
                vehicle.Slip = MathF.Max(vehicle.Slip, slip);
            }

            Transform place = VehicleTable.PlaceWheel(state.Position, state.Rotation);
            _game.Transforms.SetLocal(vehicle.Wheels[i], in place);
        }
    }
}
