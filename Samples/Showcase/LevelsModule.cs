using System;
using Straylight.Extensions.Camera;
using Straylight.Framework;

namespace Straylight.Samples.Showcase;

/// <summary>The levels in their order, and, where the game reads input, the hand that goes from one to the next (<see cref="LevelSystem"/>).</summary>
public sealed class LevelsModule : GameModule
{
    private static readonly string[] Names = new string[] { "Valley", "River", "Wood", "Meadow", "Lake", "Sea", "Canal", "Pool", "Street", "House", "Tavern" };

    public override string Name
    {
        get
        {
            return "Levels";
        }
    }

    public static ReadOnlySpan<string> Levels
    {
        get
        {
            return Names;
        }
    }

    public static string GetPath(string level)
    {
        return "Scenes/" + level + ".slscene";
    }

    public override void Load(Game game)
    {
        CameraDirector? director = game.Modules.Get<CameraExtension>().Director;
        if (game.Input is not null && game.Direction is not null && director is not null)
        {
            LevelSystem system = new LevelSystem(game, game.Input, game.Direction.Cameras, director);
            game.Frame.Add(FramePhaseType.Logic, system);
        }
    }
}
