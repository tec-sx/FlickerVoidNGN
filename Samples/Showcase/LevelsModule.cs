using System;
using Straylight.Extensions.Architect;
using Straylight.Extensions.Camera;
using Straylight.Extensions.Debug;
using Straylight.Extensions.Props;
using Straylight.Extensions.Vehicles;
using Straylight.Framework;

namespace Straylight.Samples.Showcase;

/// <summary>
/// The levels in their order, the people who live in them, and, where the game reads input, the hand that goes from one level to the next
/// (<see cref="LevelSystem"/>) with its keys on the debug page.
/// </summary>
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
        ArchitectExtension architect = game.Modules.Get<ArchitectExtension>();
        ResidentKind kind = new ResidentKind(game.Names);
        game.Components.Register(kind);
        PropsExtension props = game.Modules.Get<PropsExtension>();
        VehiclesExtension vehicles = game.Modules.Get<VehiclesExtension>();
        ResidentSystem residents = new ResidentSystem(game, kind, props.Props, vehicles.Vehicles, architect, director);
        game.Frame.Add(FramePhaseType.Logic, residents);
        if (game.Input is not null && game.Direction is not null && director is not null)
        {
            LevelSystem system = new LevelSystem(game, game.Input, game.Direction.Cameras, director);
            game.Frame.Add(FramePhaseType.Logic, system);

            // The keys alone over the level at first; the page's menus open the rest.
            DebugInterface page = game.Modules.Get<DebugExtension>().Page!;
            for (int i = 0; i < page.Windows.Count; i++)
            {
                page.Windows[i].IsOpen = false;
            }

            page.Add(new KeysWindow(game.Input, game.Tags));
        }
    }
}
