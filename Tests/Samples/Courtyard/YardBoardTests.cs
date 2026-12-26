using System.IO;
using System.Numerics;
using Straylight.Engine.Input;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.UI.Screens;

namespace Straylight.Samples.Courtyard.Tests;

/// <summary>The board in the yard: a view on a surface in the world, whose switch turns the lantern off and on by a click.</summary>
public sealed class YardBoardTests
{
    [Fact]
    public void AClickOnTheBoardsSwitchTurnsTheLanternOff()
    {
        string content = Path.Combine(AppContext.BaseDirectory, "Content");
        using CourtyardGame setup = new CourtyardGame();
        GameOptions options = new GameOptions();
        setup.Configure(options, content);
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Input = true;
        using Game game = Game.Create(options);
        Run(game, 200);
        WorldScreen board = game.UI!.Screens.Get(game.Names.Find(new EntityId(0x21)))!;
        Entity lantern = game.Names.Find(new EntityId(8));
        game.Lighting.Lights.IsOn(lantern).Should().BeTrue();

        // The switch lies right of the board's middle, a little under it.
        Vector3 place = Vector3.Transform(new Vector3(0.8f, -0.3f, 0), game.Transforms.GetWorld(board.Entity));
        game.Input!.Pointer.TryGetPixel(place, out Vector2 pixel).Should().BeTrue();
        InputEvents events = game.Engine.Input!.Events;
        events.Add(InputEvent.MouseMoved(pixel.X, pixel.Y));
        events.Add(InputEvent.ButtonDown(MouseButton.Left));
        Run(game, 1);
        events.Add(InputEvent.ButtonUp(MouseButton.Left));
        Run(game, 1);

        game.UI.Screens.Over.Should().Be(board);
        game.Lighting.Lights.IsOn(lantern).Should().BeFalse();
        setup.Interface!.Board.IsLit.Should().BeFalse();
        setup.Interface.Ring();
        setup.Interface.Board.Rings.Should().Be(1);
    }

    private static void Run(Game game, int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            game.Engine.Time.Advance(TimeSpan.FromSeconds(1.0 / 60));
            game.RunFrame();
        }
    }
}
