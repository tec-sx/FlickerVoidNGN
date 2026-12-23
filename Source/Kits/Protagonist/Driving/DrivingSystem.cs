using System;
using System.Numerics;
using Straylight.Extensions.Vehicles;
using Straylight.Extensions.Vehicles.Towing;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Input;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Driving;

/// <summary>
/// Once a frame in Logic, before the vehicles drive: everyone on the way into or out of a vehicle goes on, and while the player sits in
/// a driving seat the keys are read to it, the driving context is held and the picture follows. Which of it is so is read from who sits
/// where, so it is right after a save is loaded too.
/// </summary>
internal sealed class DrivingSystem : GameSystem
{
    private const float ToKilometres = 3.6f;

    private readonly Game _game;
    private readonly VehicleTable _vehicles;
    private readonly BoardingTable _boardings;
    private readonly DriveCamera? _camera;
    private readonly Tag _context;
    private readonly Tag _move;
    private readonly Tag _accelerate;
    private readonly Tag _brake;
    private readonly Tag _handBrake;
    private readonly Tag _lamps;
    private readonly Tag _horn;
    private readonly Tag _trailer;
    private readonly Tag _leave;
    private Entity _vehicle;
    private VehicleControls _asked;

    public DriveReading Reading;

    public DrivingSystem(Game game, VehicleTable vehicles, BoardingTable boardings, DrivingSetup setup, DriveCamera? camera)
        : base("driving keys")
    {
        _game = game;
        _vehicles = vehicles;
        _boardings = boardings;
        _camera = camera;
        _context = game.Tags.Declare(setup.Context);
        _move = game.Tags.Declare(setup.Move);
        _accelerate = game.Tags.Declare(setup.Accelerate);
        _brake = game.Tags.Declare(setup.Brake);
        _handBrake = game.Tags.Declare(setup.HandBrake);
        _lamps = game.Tags.Declare(setup.Lamps);
        _horn = game.Tags.Declare(setup.Horn);
        _trailer = game.Tags.Declare(setup.Trailer);
        _leave = game.Tags.Declare(setup.Leave);
    }

    public override void Update(in FrameTime time)
    {
        _boardings.Update(time.Seconds);
        Entity vehicle = FindDriven();
        if (vehicle != _vehicle)
        {
            End();
            Begin(vehicle);
        }

        if (_vehicle.IsNone)
        {
            return;
        }

        if (_boardings.GetState(_game.Player) == BoardingStateType.Seated)
        {
            ReadKeys();
        }

        Read();
        if (_camera is not null)
        {
            _camera.Update(_vehicle, time.Seconds);
        }
    }

    /// <summary>The keys and the picture go back to the world.</summary>
    public void End()
    {
        if (_vehicle.IsNone)
        {
            return;
        }

        _vehicle = Entity.None;
        Reading = new DriveReading();
        if (_game.Input is not null)
        {
            _game.Input.PopContext(_context);
        }

        if (_camera is not null)
        {
            _camera.End();
        }
    }

    private void Begin(Entity vehicle)
    {
        if (vehicle.IsNone)
        {
            return;
        }

        _vehicle = vehicle;
        _asked = new VehicleControls();
        if (_game.Input is not null)
        {
            _game.Input.PushContext(_context);
        }

        if (_camera is not null)
        {
            _camera.Begin(vehicle);
        }
    }

    // The vehicle whose driving seat the player sits in, until they step out of it.
    private Entity FindDriven()
    {
        Entity player = _game.Player;
        Entity vehicle;
        int seat;
        if (player.IsNone || !_vehicles.Seats.TryFindSeatOf(player, out vehicle, out seat) || _vehicles.Seats.FindDrivingSeat(vehicle) != seat)
        {
            return Entity.None;
        }

        if (_boardings.GetState(player) == BoardingStateType.Leaving)
        {
            return Entity.None;
        }

        return vehicle;
    }

    private void ReadKeys()
    {
        ActionManager? input = _game.Input;
        if (input is null)
        {
            return;
        }

        VehicleControls controls = new VehicleControls();
        if (input.Context == _context)
        {
            Vector2 move = input.GetVector(_move);
            float pull = move.Y + input.GetValue(_accelerate);
            controls.Throttle = Math.Clamp(pull, -1, 1);
            controls.Steer = Math.Clamp(move.X, -1, 1);
            controls.Brake = Math.Clamp(input.GetValue(_brake), 0, 1);
            if (input.IsDown(_handBrake))
            {
                controls.HandBrake = 1;
            }

            ReadPresses(input);
        }

        // Asked only when the keys change, so a script may drive while the player touches nothing.
        if (controls.Throttle != _asked.Throttle || controls.Steer != _asked.Steer || controls.Brake != _asked.Brake || controls.HandBrake != _asked.HandBrake)
        {
            _asked = controls;
            _vehicles.SetControls(_vehicle, in controls);
        }
    }

    private void ReadPresses(ActionManager input)
    {
        if (input.WasPressed(_lamps))
        {
            bool isOn = _vehicles.Lamps.IsOn(_vehicle);
            _vehicles.Lamps.SetOn(_vehicle, !isOn);
        }

        if (input.WasPressed(_horn))
        {
            _vehicles.Honk(_vehicle);
        }

        if (input.WasPressed(_trailer))
        {
            ToggleTrailer();
        }

        if (input.WasPressed(_leave))
        {
            _boardings.Leave(_game.Player);
        }
    }

    private void ToggleTrailer()
    {
        Entity trailer;
        HitchStateType state = _vehicles.Towing.GetHitchState(_vehicle, out trailer);
        if (state == HitchStateType.Ready)
        {
            _vehicles.Towing.Hitch(trailer, _vehicle);
        }
        else if (state == HitchStateType.Hitched)
        {
            _vehicles.Towing.Unhitch(trailer);
        }
    }

    private void Read()
    {
        float speed = _vehicles.GetSpeed(_vehicle);
        Reading.Vehicle = _vehicle;
        Reading.Speed = MathF.Abs(speed) * ToKilometres;
        Reading.IsReversing = speed < -0.1f;
        Reading.IsLit = _vehicles.Lamps.IsOn(_vehicle);
        Reading.Indicators = _vehicles.Lamps.GetIndicators(_vehicle);
        Reading.IsHandBrakeOn = _asked.HandBrake > 0;
        Reading.IsStalled = _vehicles.Wear.IsStalled(_vehicle);
        Entity trailer;
        Reading.Trailer = _vehicles.Towing.GetHitchState(_vehicle, out trailer);
        Reading.IsTowing = _vehicles.Towing.GetTrailer(_vehicle) == trailer && !trailer.IsNone;
        float condition = 1;
        for (int i = (int)VehicleSideType.Front; i <= (int)VehicleSideType.Right; i++)
        {
            float side = _vehicles.Wear.GetCondition(_vehicle, (VehicleSideType)i);
            condition = MathF.Min(condition, side);
        }

        Reading.Condition = condition;
    }
}
