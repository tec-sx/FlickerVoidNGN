using System.Numerics;
using Straylight.Engine.Input;
using Straylight.Framework;
using Straylight.Framework.Entities;

namespace Straylight.Samples.Courtyard;

/// <summary>What a hand would do at the mouse and the keys, for a run with nobody at them: its clicks and presses reach the game in the next frame.</summary>
public abstract class Hand : GameSystem
{
    private const float ClickHeight = 0.3f;

    protected readonly Game Game;

    protected Hand(Game game)
        : base("hand")
    {
        Game = game;

        // A paused game's menus are clicked too.
        RunsWhilePaused = true;
    }

    /// <summary>Tells how it went.</summary>
    public virtual void PrintEnd()
    {
    }

    /// <summary>The pointer to where the place is seen, and the left button down.</summary>
    public static void Click(Game game, Vector3 place)
    {
        Vector2 pixel;
        if (game.Input is null || !game.Input.Pointer.TryGetPixel(place, out pixel))
        {
            return;
        }

        game.Engine.Input!.Events.Add(InputEvent.MouseMoved(pixel.X, pixel.Y));
        game.Engine.Input.Events.Add(InputEvent.ButtonDown(MouseButton.Left));
    }

    protected void ClickOn(Entity thing)
    {
        Vector3 place = Game.Transforms.GetWorldPosition(thing) + new Vector3(0, ClickHeight, 0);
        Click(Game, place);
    }

    protected void Add(InputEvent happened)
    {
        Game.Engine.Input!.Events.Add(happened);
    }
}
