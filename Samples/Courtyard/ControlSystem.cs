using System.Globalization;
using System.Numerics;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Physics;
using Straylight.Framework.Interface.Input;
using Straylight.Framework.Rules;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// The player's hand in the yard, first in the frame: pointing (the left button or the pad's lowest button) tells what is under the
/// pointer, and quitting (Escape or the pad's Start) ends the game; paused or not.
/// </summary>
public sealed class ControlSystem : GameSystem
{
    private readonly Game _game;
    private readonly ActionManager _input;
    private readonly Tag _point;
    private readonly Tag _quit;

    public ControlSystem(Game game, ActionManager input)
        : base("control")
    {
        _game = game;
        _input = input;
        _point = game.Tags.Declare("Input.Point");
        _quit = game.Tags.Declare("Input.Quit");
        RunsWhilePaused = true;
        input.Pointer.HoverLayers = LayerMask.Of(PhysicsLayerType.Static).With(PhysicsLayerType.Moving).With(PhysicsLayerType.Character);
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
        }

        if (_input.WasPressed(_quit))
        {
            _game.RequestExit();
        }
    }
}
