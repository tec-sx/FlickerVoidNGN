using System;
using System.Collections.Generic;
using Straylight.Extensions.Vehicles.Routes;
using Straylight.Extensions.Vehicles.Wear;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Wheels;

namespace Straylight.Extensions.Vehicles.Driving;

/// <summary>
/// Before the bodies move: tells the wheels of every driven vehicle what its driver asks, shaped to it, and its trailer's to brake
/// with it, and lets the others that still roll brake. Vehicles at rest that nobody drives are not looked at.
/// </summary>
internal sealed class VehicleDriveSystem : GameSystem
{
    // The share of the grip left on a road as wet as rain makes it, and by how much it must change to be told.
    private const float WetGrip = 0.7f;
    private const float GripStep = 0.05f;

    private readonly Game _game;
    private readonly VehicleTable _vehicles;
    private readonly RouteFollower _follower;

    public VehicleDriveSystem(Game game, VehicleTable vehicles)
        : base("Vehicle driving")
    {
        _game = game;
        _vehicles = vehicles;
        _follower = new RouteFollower(game, vehicles);
    }

    public override void Update(in FrameTime time)
    {
        float grip = 1 - (1 - WetGrip) * _vehicles.GetRain();
        List<Vehicle> running = _vehicles.Running;
        for (int i = running.Count - 1; i >= 0; i--)
        {
            Vehicle vehicle = running[i];
            if (!vehicle.IsDriven)
            {
                _follower.Ask(vehicle);
            }

            if (vehicle.File.Boat is not null)
            {
                float speed = _vehicles.GetSpeed(vehicle.Entity);
                _vehicles.Boats.Drive(vehicle, speed, time.Seconds);
                continue;
            }

            Drive(vehicle, grip, time.Seconds);
        }

        ReadOnlySpan<Entity> awake = _game.Physics.Wheels.Awake;
        for (int i = 0; i < awake.Length; i++)
        {
            Vehicle? vehicle = _vehicles.Find(awake[i]);
            if (vehicle is not null && !vehicle.Runs && !IsPulled(vehicle))
            {
                RollOut(vehicle, grip);
            }
        }
    }

    private void Drive(Vehicle vehicle, float grip, float seconds)
    {
        WheeledTable wheels = _game.Physics.Wheels;
        if (wheels.IsDirected(vehicle.Entity))
        {
            return;
        }

        float speed = wheels.GetSpeed(vehicle.Entity);
        bool backs;
        float steer = _vehicles.Towing.SteerBack(vehicle, speed, out backs);
        float shapedBy = speed;
        if (backs)
        {
            shapedBy = 0;
        }

        vehicle.Steer = DriveShaping.Steer(vehicle.Steer, steer, shapedBy, vehicle.File.Drive, seconds);
        VehicleControls asked = vehicle.Controls;
        if (vehicle.IsOverturned || VehicleWear.IsStalled(vehicle))
        {
            asked.Throttle = 0;
        }

        // It stays where the water stopped it, and does not roll on into the deep.
        if (vehicle.IsFlooded)
        {
            asked.Brake = 1;
        }

        VehicleControls shaped = DriveShaping.Shape(in asked, speed, vehicle.File.Drive);
        bool brakes = DriveShaping.IsBraking(in asked, speed);
        vehicle.Pull = shaped.Throttle;
        _vehicles.Lamps.SetBraking(vehicle, brakes);
        SetGrip(vehicle, grip);
        wheels.SetInput(vehicle.Entity, shaped.Throttle, vehicle.Steer, shaped.Brake, shaped.HandBrake);
        if (!vehicle.Trailer.IsNone)
        {
            Vehicle trailer = _vehicles.Get(vehicle.Trailer);
            SetGrip(trailer, grip);
            wheels.SetInput(trailer.Entity, 0, 0, shaped.Brake, shaped.HandBrake);
        }
    }

    // Whether what it hangs on is driven, and brakes it.
    private bool IsPulled(Vehicle vehicle)
    {
        return !vehicle.Tractor.IsNone && _vehicles.Get(vehicle.Tractor).Runs;
    }

    private void RollOut(Vehicle vehicle, float grip)
    {
        WheeledTable wheels = _game.Physics.Wheels;
        if (wheels.IsDirected(vehicle.Entity))
        {
            return;
        }

        float speed = wheels.GetSpeed(vehicle.Entity);
        VehicleControls shaped = DriveShaping.RollOut(speed);
        SetGrip(vehicle, grip);
        wheels.SetInput(vehicle.Entity, 0, vehicle.Steer, shaped.Brake, shaped.HandBrake);
    }

    private void SetGrip(Vehicle vehicle, float grip)
    {
        if (MathF.Abs(grip - vehicle.Grip) < GripStep)
        {
            return;
        }

        vehicle.Grip = grip;
        _game.Physics.Wheels.SetGrip(vehicle.Entity, grip);
    }
}
