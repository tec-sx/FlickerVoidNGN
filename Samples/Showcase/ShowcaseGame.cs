using System;
using Straylight.Extensions.Architect;
using Straylight.Extensions.Atmosphere;
using Straylight.Extensions.Camera;
using Straylight.Extensions.Camera.Transitions;
using Straylight.Extensions.Character;
using Straylight.Extensions.Debug;
using Straylight.Extensions.Foliage;
using Straylight.Extensions.Props;
using Straylight.Extensions.Terrain;
using Straylight.Extensions.Vehicles;
using Straylight.Extensions.Water;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Kits.Creatures;

namespace Straylight.Samples.Showcase;

/// <summary>
/// Eleven levels made of scene files alone, to be looked at, changed in the editor and measured: a valley, a river, a wood through the
/// seasons, a meadow, a lake, a sunset by the sea, a canal at night, a pool, a street, a house of three storeys beside the same one
/// cut open, and a tavern by the light of its candles. The people who live in them walk them (<see cref="ResidentSystem"/>), and where
/// the game reads input a hand goes from one to the next (<see cref="LevelSystem"/>), its keys listed on the debug page that F1 hides.
/// </summary>
public sealed class ShowcaseGame : GameSetup
{
    private static readonly string[] Names = new string[] { "Valley", "River", "Wood", "Meadow", "Lake", "Sea", "Canal", "Pool", "Street", "House", "Tavern" };

    private string? _camera;

    /// <summary>The levels, in the order they are gone through.</summary>
    public static ReadOnlySpan<string> Levels
    {
        get
        {
            return Names;
        }
    }

    public override string Help
    {
        get
        {
            return """
                The showcase's own:
                  --scene Wood          the level: Valley, River, Wood, Meadow, Lake, Sea, Canal, Pool, Street, House or Tavern
                  --camera Low          one of the level's cameras, by its name

                """;
        }
    }

    public static string GetPath(string level)
    {
        return "Scenes/" + level + ".slscene";
    }

    protected override GameModule[] CreateModules()
    {
        return new GameModule[]
        {
            new CameraExtension(), new CharacterExtension(), new CreaturesKit(), new AtmosphereExtension(), new TerrainExtension(),
            new WaterExtension(), new FoliageExtension(), new VehiclesExtension(), new PropsExtension(), new ArchitectExtension(),
            new DebugExtension(),
        };
    }

    public override void Configure(GameOptions options, string contentFolder)
    {
        base.Configure(options, contentFolder);
        options.Seed = 1;
        _camera = options.Arguments.Read("--camera");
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

    /// <summary>The keys show in a window and never in a picture, and the level is seen through the camera asked for.</summary>
    public override void Begin(Game game)
    {
        DebugInterface page = game.Modules.Get<DebugExtension>().Page!;
        page.Visible = game.Engine.Graphics is not null && game.Engine.Graphics.Window is not null;
        CameraDirector? director = game.Modules.Get<CameraExtension>().Director;
        if (_camera is null || director is null)
        {
            return;
        }

        Entity camera = Find(game, _camera);
        if (camera.IsNone)
        {
            throw new FormatException("The level has no camera called '" + _camera + "'.");
        }

        CameraTransition cut = CameraTransition.Cut();
        director.Switch(camera, in cut);
    }

    private static Entity Find(Game game, string camera)
    {
        ReadOnlySpan<Entity> cameras = game.Direction!.Cameras.Entities;
        for (int i = 0; i < cameras.Length; i++)
        {
            if (game.Names.GetName(cameras[i]) == camera)
            {
                return cameras[i];
            }
        }

        return Entity.None;
    }
}
