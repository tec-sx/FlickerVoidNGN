using System.Globalization;
using System.Numerics;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Input;
using Straylight.Framework.Rules;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// The player's hand in the yard, first in the frame: pointing (the left button or the pad's lowest button) tells what is under the
/// pointer and sends the player there, to take a thing or a vehicle or to stand on the ground, and quitting (F10) ends the game; paused or not.
/// </summary>
public sealed class ControlSystem : GameSystem
{
    private readonly Game _game;
    private readonly ActionManager _input;
    private readonly RideSystem? _rides;
    private readonly HandSystem? _hands;
    private readonly Tag _point;
    private readonly Tag _quit;

    public ControlSystem(Game game, ActionManager input, RideSystem? rides, HandSystem? hands)
        : base("control")
    {
        _game = game;
        _input = input;
        _rides = rides;
        _hands = hands;
        _point = game.Tags.Declare("Input.Point");
        _quit = game.Tags.Declare("Input.Quit");
        RunsWhilePaused = true;
    }

    public override void Update(in FrameTime time)
    {
        if (_input.WasPressed(_point))
        {
            Entity hovered = _input.Pointer.Hovered;
            string text = "pointed at nothing";
            if (!hovered.IsNone)
            {
                Vector3 point = _input.Pointer.HoverHit.Point;
                string at = point.X.ToString("0.00", CultureInfo.InvariantCulture) + ", " + point.Z.ToString("0.00", CultureInfo.InvariantCulture);
                text = "pointed at " + _game.Names.GetName(hovered) + " (" + at + ")";
            }

            ReportSystem.Print(in time, text);
            bool isTaken = _hands is not null && !hovered.IsNone && _hands.Take(hovered, _input.Pointer.HoverHit.Point);
            isTaken = isTaken || (_rides is not null && _rides.Take(hovered));
            if (!isTaken && !hovered.IsNone && _game.Navigation.Movers.Has(_game.Player))
            {
                _game.Navigation.Movers.MoveTo(_game.Player, _input.Pointer.HoverHit.Point, false);
            }
        }

        if (_input.WasPressed(_quit))
        {
            _game.RequestExit();
        }
    }
}
