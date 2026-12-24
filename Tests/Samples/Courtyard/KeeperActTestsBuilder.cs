using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json.Nodes;
using Straylight.Engine.Graphics;
using Straylight.Framework.Graphics.Views;
using Straylight.Engine.Services.Common;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Acts;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Kits.Interaction;
using Straylight.Samples.Showcase;

namespace Straylight.Samples.Courtyard.Tests;

/// <summary>The yard with its keepers standing where a test puts them, minds of their own taken away, seen by a camera close to them when it is drawn.</summary>
public sealed class KeeperActTestsBuilder : IDisposable
{
    private readonly CourtyardSetup _setup = new CourtyardSetup();
    private readonly JsonNode _scene;
    private readonly GameOptions _options = new GameOptions();
    private readonly List<ulong> _keepers = new List<ulong> { 2, 3, 4 };
    private Game? _game;

    public KeeperActTestsBuilder()
    {
        string content = Path.Combine(AppContext.BaseDirectory, "Content");
        _setup.Configure(_options, content);
        string yard = File.ReadAllText(Path.Combine(content, "Scenes", "Courtyard.slscene"));
        _scene = JsonNode.Parse(yard)!;
    }

    public KeeperActTestsBuilder WithPlace(ulong id, float x, float y, float z)
    {
        Find(id)["transform"]!["position"] = new JsonArray(x, y, z);
        return this;
    }

    /// <summary>Puts one of the yard's props elsewhere.</summary>
    public KeeperActTestsBuilder WithProp(ulong id, float x, float y, float z)
    {
        return WithPlace(id, x, y, z);
    }

    /// <summary>Another keeper beside the yard's three, who does as Cleo does.</summary>
    public KeeperActTestsBuilder WithKeeper(ulong id, float x, float y, float z)
    {
        JsonNode keeper = Find(4).DeepClone();
        keeper["id"] = id.ToString("x16");
        keeper["name"] = "Daan";
        _scene["entities"]!.AsArray().Add(keeper);
        _keepers.Add(id);
        return WithPlace(id, x, y, z);
    }

    /// <summary>A wall along Z, a quarter of a metre thick, its middle there.</summary>
    public KeeperActTestsBuilder WithWall(float x, float z, float length)
    {
        JsonNode wall = Find(7).DeepClone();
        wall["id"] = 0x7b.ToString("x16");
        wall["name"] = "Wall";
        wall["rigidBody"]!["shape"]!["box"] = new JsonArray(0.125f, 1.2f, length / 2);
        wall["transform"]!["scale"] = new JsonArray(0.1f, 2, length);
        wall.AsObject().Remove("mapMarker");
        _scene["entities"]!.AsArray().Add(wall);
        return WithPlace(0x7b, x, 1.2f, z);
    }

    public KeeperActTestsBuilder WithView(Vector3 from, Vector3 to, int width)
    {
        JsonObject camera = Find(10);
        camera.Remove("boom");
        Matrix4x4 look = Matrix4x4.CreateWorld(from, Vector3.Normalize(to - from), Vector3.UnitY);
        Quaternion rotation = Quaternion.CreateFromRotationMatrix(look);
        camera["transform"]!["position"] = new JsonArray(from.X, from.Y, from.Z);
        camera["transform"]!["rotation"] = new JsonArray(rotation.X, rotation.Y, rotation.Z, rotation.W);
        if (width > 0)
        {
            _options.Engine.Graphics = new GraphicsOptions();
            _options.MainView = new RenderViewDescription(width, width * 9 / 16, RenderLayers.World);
            _options.MainView.Srgb = true;
        }

        return this;
    }

    public Game Build()
    {
        MemoryFileSource files = new MemoryFileSource("close", false);
        files.Add("Scenes/Close.slscene", Encoding.UTF8.GetBytes(_scene.ToJsonString()));
        _options.Engine.Resources.Sources = [.. _options.Engine.Resources.Sources, files];
        _options.StartScene = "Scenes/Close.slscene";
        _options.Engine.ManualTime = true;

        // The paths' ground is built within the frames it takes, however fast they run.
        _options.Engine.Workers = 0;
        _options.Engine.Input = true;
        _options.InputMap = "Input/Courtyard.slinput";
        _game = Game.Create(_options);
        if (_game.Graphics is not null)
        {
            _game.Graphics.MainView.Enabled = false;
        }

        Run(_game, 0.1f);
        foreach (ulong id in _keepers)
        {
            Entity keeper = _game.Names.Find(new EntityId(id));
            _game.Behaviour.Remove(keeper);
            _game.Navigation.Movers.Stop(keeper);
        }

        Run(_game, 0.4f);
        return _game;
    }

    public static ActTable ActsOf(Game game)
    {
        return game.Modules.Get<ActsExtension>().Acts;
    }

    /// <summary>Has the player ask whom or what it is for the offer of an input.</summary>
    public static bool Ask(Game game, Entity whom, string input)
    {
        return game.Modules.Get<InteractionKit>().Interactions.Request(game.Player, whom, game.Tags.Get(input));
    }

    public static Vector3 Joint(Game game, Entity who, string joint)
    {
        Vector3 place;
        game.Animation.Animators.TryGetJoint(who, joint, out place, out _).Should().BeTrue();
        return place;
    }

    /// <summary>The way a joint faces, its +Z.</summary>
    public static Vector3 Facing(Game game, Entity who, string joint)
    {
        Quaternion rotation;
        game.Animation.Animators.TryGetJoint(who, joint, out _, out rotation).Should().BeTrue();
        return Vector3.Transform(Vector3.UnitZ, rotation);
    }

    public static void Run(Game game, float seconds)
    {
        int frames = (int)MathF.Round(seconds * 60);
        for (int frame = 0; frame < frames; frame++)
        {
            game.Engine.Time.Advance(TimeSpan.FromSeconds(1.0 / 60));
            game.RunFrame();
        }
    }

    /// <summary>Runs until whoever it is has an act that is so far, for a quarter of a minute at most; the act, 0 for none.</summary>
    public static int RunUntil(Game game, ActTable acts, Entity who, ActStateType state)
    {
        for (int frame = 0; frame < 900; frame++)
        {
            Run(game, 1 / 60f);
            int run;
            if (acts.TryFindRun(who, out run, out _) && acts.GetState(run) == state)
            {
                return run;
            }
        }

        return 0;
    }

    /// <summary>Runs the seconds, drawing only the last frames of them, enough for the smoothing over frames to settle, and writes the last one.</summary>
    public static void RunToPicture(Game game, float seconds, string file)
    {
        const float drawn = 8 / 60f;
        Run(game, seconds - drawn);
        game.Graphics!.MainView.Enabled = true;
        Run(game, drawn);
        game.Graphics.MainView.Enabled = false;
        PictureFile.Write(game.Engine.Graphics!.Device, game.Graphics.MainView.Target!, file);
    }

    public void Dispose()
    {
        _game?.Dispose();
        _setup.Dispose();
    }

    private JsonObject Find(ulong id)
    {
        foreach (JsonNode? entity in _scene["entities"]!.AsArray())
        {
            if (Convert.ToUInt64(entity!["id"]!.GetValue<string>(), 16) == id)
            {
                return entity.AsObject();
            }
        }

        throw new ArgumentException("No entity " + id + ".");
    }
}
