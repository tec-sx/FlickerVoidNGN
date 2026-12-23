using System;
using System.Globalization;
using System.Numerics;
using Straylight.Engine.Input;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Kits.Handling;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// What a hand would do with the yard's apple crate (<c>--carry</c>), for a run with nobody at the keys: click on it, wait until the
/// player has it, click the ground beside them to put it there, click on it again and click far off to throw it.
/// </summary>
public sealed class CarryingHand
{
    private const float Pause = 1.2f;

    // In seconds: a click that did not do it, as with the crate out of sight, is made again.
    private const float Again = 4;
    private const int Done = 4;

    // From the crate's foot, where it is clicked.
    private static readonly Vector3 Middle = new Vector3(0, 0.2f, 0);
    private static readonly Vector3 Beside = new Vector3(0.9f, 0, 0.6f);
    private static readonly Vector3 Far = new Vector3(3.5f, 0, 1.5f);

    private readonly Game _game;
    private readonly Hands _hands;
    private readonly Entity _crate;
    private Vector3 _putAt;
    private float _waited;
    private bool _isDown;

    // 0 to take, 1 to put, 2 to take again, 3 to throw.
    private int _step;

    public CarryingHand(Game game, EntityId crate)
    {
        _game = game;
        _crate = game.Names.Find(crate);
        HandlingKit handling = game.Modules.Get<HandlingKit>();
        _hands = handling.Hands;
    }

    /// <summary>Whether the crate was taken, put down, taken again and thrown.</summary>
    public bool IsDone
    {
        get
        {
            return _step == Done && _hands.GetHeld(_game.Player).IsNone;
        }
    }

    /// <summary>Where the crate stood once put down.</summary>
    public Vector3 PutAt
    {
        get { return _putAt; }
    }

    public void Update(float seconds)
    {
        if (_isDown)
        {
            _game.Engine.Input!.Events.Add(InputEvent.ButtonUp(MouseButton.Left));
            _isDown = false;
            _waited = Pause - Again;
            return;
        }

        if (_step == Done)
        {
            return;
        }

        // The next step once the last click has done what it was for, and some time to see it.
        bool isHeld = _hands.GetHeld(_game.Player) == _crate;
        bool isToTake = _step == 0 || _step == 2;
        if (isHeld == isToTake)
        {
            _step++;
            _waited = 0;
            return;
        }

        _waited += seconds;
        if (_waited < Pause)
        {
            return;
        }

        Vector3 crate = _game.Transforms.GetWorldPosition(_crate) + Middle;
        Vector3 player = _game.Navigation.Movers.GetGround(_game.Player);
        if (_step == 0)
        {
            Program.Click(_game, crate);
        }
        else if (_step == 1)
        {
            Program.Click(_game, player + Beside);
        }
        else if (_step == 2)
        {
            _putAt = crate - Middle;
            Program.Click(_game, crate);
        }
        else
        {
            Program.Click(_game, player + Far);
        }

        _isDown = true;
    }

    public void PrintEnd()
    {
        string end = "The player did not get the crate carried.";
        if (IsDone)
        {
            Vector3 place = _game.Transforms.GetWorldPosition(_crate);
            string there = Write(place);
            string put = Write(_putAt);
            end = "The player put the crate down at " + put + " and threw it to " + there + ".";
        }

        Console.WriteLine(end);
    }
    private static string Write(Vector3 place)
    {
        string x = place.X.ToString("0.0", CultureInfo.InvariantCulture);
        string z = place.Z.ToString("0.0", CultureInfo.InvariantCulture);
        return x + ", " + z;
    }
}
