using System.Text;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Sound;
using Straylight.Extensions.Architect;
using Straylight.Extensions.Atmosphere;
using Straylight.Extensions.Boids;
using Straylight.Extensions.Camera;
using Straylight.Extensions.Character;
using Straylight.Extensions.Debug;
using Straylight.Extensions.Foliage;
using Straylight.Extensions.Foliage.Placing;
using Straylight.Extensions.Music;
using Straylight.Extensions.Senses;
using Straylight.Extensions.Props;
using Straylight.Extensions.Vehicles;
using Straylight.Extensions.Terrain;
using Straylight.Extensions.Water;
using Straylight.Framework;
using Straylight.Framework.Graphics.Views;
using Straylight.Framework.Scenes;
using Straylight.Kits.Abilities;
using Straylight.Kits.Attributes;
using Straylight.Kits.Creatures;
using Straylight.Kits.Dialogue;
using Straylight.Kits.Interaction;
using Straylight.Kits.Interface;
using Straylight.Kits.Inventory;
using Straylight.Kits.Map;
using Straylight.Kits.Story;

namespace Straylight.Levels.Tests;

/// <summary>
/// A game with every extension and every kit, as an editor holds it: drawing off screen, with sound and no device, an interface and
/// nothing simulated, so its scenes are written back as they were read. It has the definitions the rows of <see cref="KindExamples"/>
/// name. A build skips the test where there is no Vulkan 1.3 GPU.
/// </summary>
public sealed class ComponentKindTestsBuilder : IDisposable
{
    public const string ScenePath = "Scenes/Examples.slscene";

    private const string Tags = """
        { "tags": [ "Role.Keeper", "Circle.Inn", "Status.Tired", "Area.Yard", "Perceivable.Person", "Mix.Cellar", "Found.Key", "Found.Inn", "Lamp.Lit", "Item.Ale", "Item.Coat",
          "Item.Drink", "Slot.Coat", "Interactable.Bell", "Interactor.Person", "Interaction.Action.Ring", "Thing.Bell", "Marker.Inn", "Speaker.Keeper", "Person.Keeper", "Skill.Eyes", "Perk.Keen" ] }
        """;

    private Game? _game;

    public ComponentKindTestsBuilder()
    {
        Files.Add("Tags.sltags", Tags);
        Files.Add("Data/Ale.sldata", "{ \"type\": \"item\", \"id\": \"Item.Ale\", \"name\": { \"key\": \"Ale\", \"text\": \"Ale\" }, \"category\": \"Item.Drink\", \"weight\": 0.5, \"maxStack\": 5 }");
        Files.Add("Data/Eyes.sldata", "{ \"type\": \"attribute\", \"id\": \"Skill.Eyes\", \"most\": 10 }");
        Files.Add("Data/Keen.sldata", "{ \"type\": \"modifier\", \"id\": \"Perk.Keen\", \"lines\": [ { \"attribute\": \"Skill.Eyes\", \"value\": 1 } ] }");
        Files.Add("Data/KeeperSheet.sldata", "{ \"type\": \"sheet\", \"id\": \"Person.Keeper\" }");
        Files.Add("Data/Coat.sldata", "{ \"type\": \"item\", \"id\": \"Item.Coat\", \"name\": { \"key\": \"Coat\", \"text\": \"Coat\" }, \"weight\": 2, \"slot\": \"Slot.Coat\" }");
        Files.Add("Data/Person.sldata", "{ \"type\": \"interactor\", \"id\": \"Interactor.Person\", \"reach\": 1.5, \"range\": 4, \"angle\": 60 }");
        Files.Add("Data/Bell.sldata", "{ \"type\": \"interactable\", \"id\": \"Interactable.Bell\", \"name\": { \"key\": \"Bell\", \"text\": \"Bell\" }, \"kind\": \"Thing.Bell\", \"offers\": [ ] }");
        Files.Add("Data/Inn.sldata", "{ \"type\": \"marker\", \"id\": \"Marker.Inn\", \"name\": { \"key\": \"Inn\", \"text\": \"Inn\" } }");
        Files.Add("Data/Keeper.slspeaker", "{ \"id\": \"Speaker.Keeper\", \"name\": { \"key\": \"Keeper\", \"text\": \"The keeper\" } }");
        Files.Add("Flows/Keeper.slflow", "{ \"nodes\": [ { \"id\": \"start\", \"type\": \"start\" }, { \"id\": \"end\", \"type\": \"end\" } ], \"links\": [ { \"from\": \"start\", \"to\": \"end\" } ] }");
        Files.Add("Solids/Wedge.slsolid", "{ \"points\": [[0, 0, 0], [1, 0, 0], [0, 0, 1], [0, 1, 0]], \"faces\": [[0, 1, 2], [0, 3, 1], [0, 2, 3], [1, 3, 2]] }");
        Files.Add("Cameras/Main.sllens", "{ \"values\": { } }");
        Files.Add("Environments/Yard.slenv", "{ \"values\": { } }");
        Files.Add("Foliage/Oak.slfoliage", "{ \"habit\": \"Oak\" }");
        Files.Add("Foliage/Grass.slfoliage", "{ \"habit\": \"Grass\" }");
        Files.Add("Foliage/Reed.slfoliage", "{ \"habit\": \"Reed\" }");
        Files.Add("Signs/Open.slview", "<Text>Open</Text>");
        Files.Add("Scenes/Hill.Foliage.slfield", new FoliageField().Write());
        using MemoryStream coat = new MemoryStream();
        new Coat().Save(coat);
        Files.Add("Scenes/Yard/House.slcoat", coat.ToArray());
        Files.Add("Scenes/Hill.slterrain", "{ \"layers\": [ { \"name\": \"Grass\" }, { \"name\": \"Road\" } ] }");
    }

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(32768, 8 * 1024 * 1024);

    public Game Game
    {
        get
        {
            return _game!;
        }
    }

    /// <summary>The game, with the scene's entries loaded.</summary>
    public Game Build(string entries)
    {
        Files.Add(ScenePath, "{ \"entities\": [ " + entries + " ] }");
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Input = true;
        options.Engine.Sound = new SoundOptions();
        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        options.Engine.Resources.Sources = new IFileSource[] { new FolderSource(Path.Combine(AppContext.BaseDirectory, "Content")), Files };
        GraphicsOptions graphics = new GraphicsOptions();
        graphics.Device.PipelineCacheFolder = null;
        graphics.VSync = false;
        options.Engine.Graphics = graphics;
        options.MainView = new RenderViewDescription(64, 64, RenderLayers.World);
        options.Interface = true;
        options.TagsFile = "Tags.sltags";
        options.DataFolder = "Data";
        options.Seed = 5;
        options.StartPlaying = false;
        options.Modules = new GameModule[]
        {
            new MusicExtension(), new CameraExtension(), new AtmosphereExtension(), new CharacterExtension(), new BoidsExtension(), new SensesExtension(), new TerrainExtension(), new WaterExtension(), new FoliageExtension(), new ArchitectExtension(), new PropsExtension(), new VehiclesExtension(),
            new CreaturesKit(), new DebugExtension(), new InteractionKit(), new InventoryKit(), new AttributesKit(), new AbilitiesKit(), new MapKit(), new DialogueKit(),
            new StoryKit(), new InterfaceKit(),
        };
        try
        {
            _game = Game.Create(options);
        }
        catch (GraphicsUnavailableException exception)
        {
            Assert.Skip(exception.Message);
            throw;
        }

        _game.Engine.Resources.Save("Light/Hall.slprobes", new IrradianceProbes(2, 1, 1));
        _game.Scenes.Load(ScenePath);
        return _game;
    }

    /// <summary>The scene's file after a save.</summary>
    public string Save()
    {
        Scene scene = _game!.Scenes.Loaded[0];
        _game.Scenes.Save(scene, ScenePath);
        using Stream file = Files.OpenRead(ScenePath);
        using StreamReader reader = new StreamReader(file, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    /// <summary>Loads a scene of the entries beside what is loaded, draws a frame of it, and answers it written back and what was told, unloading it again.</summary>
    public string LoadAgain(string entries, out string told)
    {
        const string path = "Scenes/Sweep.slscene";
        Files.Change(path, "{ \"entities\": [ " + entries + " ] }");
        _game!.Engine.Resources.DeliverChanges();
        _game.Engine.Log.Flush();
        int before = Output.Count;
        Scene scene = _game.Scenes.Load(path);
        try
        {
            _game.Engine.Time.Advance(TimeSpan.FromSeconds(1.0 / 60));
            _game.RunFrame();
            _game.Scenes.Save(scene, "Scenes/Swept.slscene");
        }
        finally
        {
            told = WarningsFrom(before);
            _game.Scenes.Unload(scene);
            _game.RunFrame();
        }

        using Stream file = Files.OpenRead("Scenes/Swept.slscene");
        using StreamReader reader = new StreamReader(file, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    /// <summary>The warnings and errors logged so far, a line each.</summary>
    public string Warnings()
    {
        return WarningsFrom(0);
    }

    private string WarningsFrom(int first)
    {
        _game!.Engine.Log.Flush();
        StringBuilder text = new StringBuilder();
        for (int i = first; i < Output.Count; i++)
        {
            if (Output.GetLevel(i) >= LogLevel.Warning)
            {
                text.Append(Output.GetText(i)).Append('\n');
            }
        }

        return text.ToString();
    }

    public void Dispose()
    {
        if (_game is not null)
        {
            _game.Dispose();
        }
    }
}
