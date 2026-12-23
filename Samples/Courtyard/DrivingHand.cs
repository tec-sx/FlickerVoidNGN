using System;
using System.Globalization;
using System.Numerics;
using Straylight.Engine.Input;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Kits.Driving;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// What a hand would do to drive the yard's car (<c>--drive</c>), for a run with nobody at the keys: click on it, wait to be seated, hitch
/// the trailer behind it, pull away, steer, brake and get out.
/// </summary>
internal sealed class DrivingHand
{
    private const float ClickAt = 1;
    private const float Pulls = 2.2f;
    private const float Steers = 3;

    private readonly Game _game;
    private readonly DrivingKit _driving;
    private readonly Entity _car;
    private float _seated;
    private float _fastest;
    private int _step;
    private bool _towed;

    public DrivingHand(Game game, EntityId car)
    {
        _game = game;
        _car = game.Names.Find(car);
        DrivingKit? driving;
        game.Modules.TryGet(out driving);
        _driving = driving!;
    }

    /// <summary>Whether the player got in, drove and got out.</summary>
    public bool IsDone
    {
        get
        {
            return _step == 7 && _driving.Boardings.GetState(_game.Player) == BoardingStateType.None;
        }
    }

    public void Update(float seconds)
    {
        float now = (float)_game.Engine.Time.Total.TotalSeconds;
        if (_step == 0 && now >= ClickAt)
        {
            Program.ClickOn(_game, _car);
            _step = 1;
            return;
        }

        if (_step == 1)
        {
            Add(InputEvent.ButtonUp(MouseButton.Left));
            _step = 2;
            return;
        }

        if (_step == 6)
        {
            Add(InputEvent.KeyUp(Key.E));
            _step = 7;
            return;
        }

        DriveReading reading = _driving.Reading;
        if (reading.Vehicle.IsNone || _driving.Boardings.GetState(_game.Player) != BoardingStateType.Seated)
        {
            return;
        }

        _seated += seconds;
        _fastest = MathF.Max(_fastest, reading.Speed);
        _towed |= reading.IsTowing;
        if (_step == 2)
        {
            Add(InputEvent.KeyDown(Key.T));
            _step = 3;
        }
        else if (_step == 3)
        {
            Add(InputEvent.KeyUp(Key.T));
            Add(InputEvent.KeyDown(Key.W));
            _step = 4;
        }
        else if (_step == 4 && _seated > Pulls)
        {
            Add(InputEvent.KeyUp(Key.W));
            Add(InputEvent.KeyDown(Key.D));
            _step = 5;
        }
        else if (_step == 5 && _seated > Steers)
        {
            Add(InputEvent.KeyUp(Key.D));
            Add(InputEvent.KeyDown(Key.E));
            _step = 6;
        }
    }

    public void PrintEnd()
    {
        Vector3 place = _game.Transforms.GetWorldPosition(_car);
        string speed = _fastest.ToString("0", CultureInfo.InvariantCulture);
        string x = place.X.ToString("0.0", CultureInfo.InvariantCulture);
        string z = place.Z.ToString("0.0", CultureInfo.InvariantCulture);
        string end = "The player did not get the car driven.";
        if (IsDone)
        {
            string with = _towed ? " with the trailer" : string.Empty;
            end = "The player drove the car" + with + " at " + speed + " km/h and left it at " + x + ", " + z + ".";
        }

        Console.WriteLine(end);
    }

    private void Add(InputEvent happened)
    {
        _game.Engine.Input!.Events.Add(happened);
    }
}
