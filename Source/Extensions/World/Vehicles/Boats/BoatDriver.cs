using System;
using System.Numerics;
using Straylight.Extensions.Vehicles.Files;
using Straylight.Extensions.Water;
using Straylight.Extensions.Water.Floats;
using Straylight.Framework;

namespace Straylight.Extensions.Vehicles.Boats;

/// <summary>
/// Boats: hulls the Water extension floats, carries with its flow and draws the wake of, pushed at the propeller while it is under water
/// (the boat of Jolt's samples, see THIRD-PARTY-NOTICES.md). In a game without Water a boat lies on the ground, which is told once.
/// </summary>
internal sealed class BoatDriver
{
    // In metres a second: how fast it must go for the rudder to have its whole hold, and how slow a braked one is let be.
    private const float RudderSpeed = 3;
    private const float Standing = 0.1f;

    // The rudder's hold on a boat that stands, from the water its propeller throws.
    private const float RudderAtRest = 0.3f;

    // In metres: the ring a blade makes, and how far it presses the water down.
    private const float BladeRing = 0.3f;
    private const float BladePush = 0.05f;

    private readonly Game _game;
    private readonly VehicleTable _vehicles;
    private readonly VehicleLibrary _library;
    private WaterExtension? _water;

    public BoatDriver(Game game, VehicleTable vehicles, VehicleLibrary library)
    {
        _game = game;
        _vehicles = vehicles;
        _library = library;
    }

    /// <summary>Lets the hull float.</summary>
    public void Launch(Vehicle vehicle)
    {
        if (_water is null && !_game.Modules.TryGet(out _water))
        {
            _library.Warn("Boats lie on the ground, as the game does not list the Water extension.");
            return;
        }

        VehicleBoat boat = vehicle.File.Boat!;
        FloatDescription description = FloatDescription.Default();
        description.Buoyancy = boat.Buoyancy;
        description.LinearDrag = boat.LinearDrag;
        description.AngularDrag = boat.AngularDrag;
        description.Wake = boat.Wake;
        _water!.Floats.AddOwned(vehicle.Entity, in description);
    }

    public void Forget(Vehicle vehicle)
    {
        if (_water is not null && _water.Floats.Has(vehicle.Entity))
        {
            _water.Floats.Remove(vehicle.Entity);
        }
    }

    /// <summary>
    /// Once a frame while someone drives it: one push at the propeller for the frame's seconds, so it gains the same a second at every
    /// frame rate.
    /// </summary>
    public void Drive(Vehicle vehicle, float speed, float seconds)
    {
        VehicleBoat boat = vehicle.File.Boat!;
        VehicleControls asked = vehicle.Controls;
        vehicle.Steer = DriveSteer(vehicle.Steer, asked.Steer, vehicle.File.Drive.SteerSeconds, seconds);
        float pull = asked.Throttle * boat.Thrust;
        if (asked.Throttle < 0)
        {
            pull = asked.Throttle * boat.ReverseThrust;
        }

        float brake = MathF.Max(asked.Brake, asked.HandBrake);
        if (brake > 0)
        {
            pull = 0;
            if (MathF.Abs(speed) > Standing)
            {
                pull = -MathF.Sign(speed) * brake * boat.ReverseThrust;
            }
        }

        vehicle.Pull = asked.Throttle;
        float before = vehicle.Stroke;
        bool rows = pull != 0 || MathF.Abs(asked.Steer) > 0;
        vehicle.Stroke = NextStroke(before, rows, boat.StrokeSeconds, seconds);
        vehicle.Rowing = OarStroke.Settle(vehicle.Rowing, pull, seconds);
        if (vehicle.IsOverturned || _water is null || seconds <= 0)
        {
            return;
        }

        Vector3 propeller = _vehicles.ToWorld(vehicle.Entity, boat.Propeller);
        WaterSample water;
        if (!_water.Waters.TrySample(propeller, out water) || water.Height <= propeller.Y)
        {
            return;
        }

        if (boat.StrokeSeconds > 0)
        {
            if (vehicle.Stroke > 0 && (before == 0 || vehicle.Stroke < before))
            {
                Splash(vehicle, in water);
            }

            float wave = MathF.Sin(MathF.Tau * vehicle.Stroke);
            pull *= MathF.PI / 2 * MathF.Max(wave, 0) * 2;
        }

        // Backwards the rudder turns it the other way, as the water comes from behind.
        float way = MathF.Sign(speed);
        float hold = MathF.Min(MathF.Abs(speed) / RudderSpeed, 1);
        if (pull != 0)
        {
            way = MathF.Sign(pull);
            hold = MathF.Min(RudderAtRest + hold, 1);
        }

        Quaternion rotation = _game.Transforms.GetWorldRotation(vehicle.Entity);
        Vector3 nose = Vector3.Transform(Vector3.UnitZ, rotation);
        Vector3 left = Vector3.Transform(Vector3.UnitX, rotation);
        Vector3 push = (nose * pull) + (left * (way * hold * vehicle.Steer * boat.Rudder));
        if (push != Vector3.Zero)
        {
            _game.Physics.AddImpulse(vehicle.Entity, push * (vehicle.File.Mass * seconds), propeller);
        }
    }

    /// <summary>Nobody rows it: its oars lie as they are drawn.</summary>
    public void Rest(Vehicle vehicle)
    {
        vehicle.Stroke = 0;
        vehicle.Rowing = 0;
        VehiclePart[] parts = vehicle.File.Parts;
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].Move.Type == VehicleMoveType.Oar)
            {
                _vehicles.TurnPart(vehicle, i, Quaternion.Identity);
            }
        }
    }

    // The blades go in: a ring round each and one sound.
    private void Splash(Vehicle vehicle, in WaterSample water)
    {
        VehiclePart[] parts = vehicle.File.Parts;
        for (int i = 0; i < parts.Length; i++)
        {
            VehicleMove move = parts[i].Move;
            if (move.Type != VehicleMoveType.Oar)
            {
                continue;
            }

            float reach = 0;
            VehiclePiece[] pieces = parts[i].Pieces;
            for (int piece = 0; piece < pieces.Length; piece++)
            {
                float along = Vector3.Dot(pieces[piece].Position - move.Pivot, move.Axis);
                reach = MathF.Max(reach, along);
            }

            Quaternion turned = OarStroke.Turn(in move, vehicle);
            Vector3 blade = move.Pivot + Vector3.Transform(move.Axis * reach, turned);
            Vector3 place = _vehicles.ToWorld(vehicle.Entity, blade);
            place.Y = water.Height;
            _water!.Ripples.Add(place, BladeRing, -BladePush);
        }

        _vehicles.Voices.Play(vehicle, vehicle.File.Sounds.Stroke);
    }

    private static float DriveSteer(float steer, float asked, float lockSeconds, float seconds)
    {
        float most = 2 / lockSeconds * seconds;
        float change = Math.Clamp(asked - steer, -most, most);
        return steer + change;
    }

    // Oars pull in the first half of a stroke and come back over the water in the last, and rest where a stroke begins.
    private static float NextStroke(float stroke, bool rows, float strokeSeconds, float seconds)
    {
        if (strokeSeconds <= 0 || (!rows && stroke == 0))
        {
            return 0;
        }

        stroke += seconds / strokeSeconds;
        if (stroke < 1)
        {
            return stroke;
        }

        if (!rows)
        {
            return 0;
        }

        return stroke - 1;
    }
}
