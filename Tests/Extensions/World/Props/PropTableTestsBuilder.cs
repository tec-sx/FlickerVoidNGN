using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Devices;
using Straylight.Engine.Graphics.Scene;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Water;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Views;
using Straylight.Framework.Physics;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Props.Tests;

/// <summary>
/// A game with the Props extension and no GPU, run in frames of a sixtieth of a second on a wide flat floor at 0, its props the presets
/// built beside the tests or files a test adds. Disposing it fails the test on any error logged.
/// </summary>
public sealed class PropTableTestsBuilder : IDisposable
{
    public const float FrameSeconds = 1f / 60;
    public const string PropId = "00000000000000c1";

    private readonly List<string> _entities = new List<string>();
    private Game? _game;
    private bool _drawn;
    private bool _wet;
    private bool _peopled;

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(256, 32768);

    public PropsExtension Extension { get; } = new PropsExtension();

    public List<PropEvent> Told { get; } = new List<PropEvent>();

    public Game Game => _game!;

    public PropTable Props => Extension.Props;

    public PhysicsManager Physics => _game!.Physics;

    public Entity Prop => Find(PropId);

    public Vector3 Place => _game!.Transforms.GetWorldPosition(Prop);

    /// <summary>On a GPU, or the test is skipped without one.</summary>
    public PropTableTestsBuilder Drawn()
    {
        _drawn = true;
        return this;
    }

    public PropTableTestsBuilder WithFloor()
    {
        return WithEntity("{ \"id\": \"0000000000000001\", \"name\": \"Floor\", \"transform\": { \"position\": [0, -1, 0] }, \"rigidBody\": { \"shape\": { \"box\": [70, 1, 70] } } }");
    }

    /// <summary>A floor of 16 by 16 m measured finely enough for people to walk between chairs.</summary>
    public PropTableTestsBuilder WithRoom()
    {
        _peopled = true;
        return WithEntity("{ \"id\": \"0000000000000001\", \"name\": \"Floor\", \"transform\": { \"position\": [0, -1, 0] }, \"rigidBody\": { \"shape\": { \"box\": [8, 1, 8] } } }");
    }

    /// <summary>Somebody 1.8 m tall with a body, their middle 0.9 m over their feet, who walks at 1.5 m a second.</summary>
    public PropTableTestsBuilder WithPerson(string id, Vector3 feet, string more = "")
    {
        Vector3 middle = feet + new Vector3(0, 0.9f, 0);
        return WithEntity("{ \"id\": \"" + id + "\", \"name\": \"Person\", \"transform\": { \"position\": " + Text(middle) + " }, \"rigidBody\": { \"kind\": \"kinematic\", \"layer\": \"character\", \"shape\": { \"capsule\": [0.25, 1.8] } }, \"mover\": { \"speed\": 1.5, \"groundOffset\": 0.9 }" + more + " }");
    }

    /// <summary>With the Water extension and a still lake, its surface at 0 and 3 m deep.</summary>
    public PropTableTestsBuilder WithLake()
    {
        _wet = true;
        return WithEntity("{ \"id\": \"00000000000000d1\", \"name\": \"Water\", \"transform\": {}, \"water\": { \"shape\": \"lake\", \"look\": \"Extensions/Water/Looks/CalmLake.slwater\", \"outline\": [[-50, -50], [50, -50], [50, 50], [-50, 50]], \"depth\": 3, \"carve\": false, \"sound\": false } }");
    }

    public PropTableTestsBuilder WithWall(float x)
    {
        return WithEntity("{ \"id\": \"0000000000000002\", \"name\": \"Wall\", \"transform\": { \"position\": " + Text(new Vector3(x + 0.5f, 2, 0)) + " }, \"rigidBody\": { \"shape\": { \"box\": [0.5, 2, 20] } } }");
    }

    public PropTableTestsBuilder WithProp(string file, Vector3 position = default, string id = PropId, string more = "")
    {
        return WithEntity("{ \"id\": \"" + id + "\", \"name\": \"Prop\", \"transform\": { \"position\": " + Text(position) + " }, \"prop\": { \"file\": \"" + file + "\"" + more + " } }");
    }

    public PropTableTestsBuilder WithPreset(string name, Vector3 position = default, string id = PropId, string more = "")
    {
        return WithProp(PropsExtension.Folder + name + ".slprop", position, id, more);
    }

    public PropTableTestsBuilder WithEntity(string entry)
    {
        _entities.Add(entry);
        return this;
    }

    public PropTableTestsBuilder Build()
    {
        Files.Add("Start.slscene", "{ \"entities\": [ " + string.Join(", ", _entities) + " ] }");
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        string content = Path.Combine(AppContext.BaseDirectory, "Content");
        options.Engine.Resources.Sources = new IFileSource[] { Files, new FolderSource(content) };
        options.Presentation = _drawn;
        if (_drawn)
        {
            GraphicsOptions graphics = new GraphicsOptions();
            graphics.Device.PipelineCacheFolder = null;
            graphics.Device.Validation = true;
            graphics.VSync = false;
            options.Engine.Graphics = graphics;
            options.MainView = new RenderViewDescription(64, 64, RenderLayers.World);
        }

        options.Seed = 3;
        options.Navigation.CellSize = 1;
        options.Navigation.WalkerRadius = 1;
        if (_peopled)
        {
            options.Navigation.CellSize = 0.15f;
            options.Navigation.WalkerRadius = 0.25f;
        }

        options.Saves = new MemoryFileSource("saves");
        options.Modules = _wet ? new GameModule[] { new WaterExtension(), Extension } : new GameModule[] { Extension };
        options.StartScene = "Start.slscene";
        options.StartPlaying = true;
        try
        {
            _game = Game.Create(options);
        }
        catch (GraphicsUnavailableException exception)
        {
            Assert.Skip(exception.Message);
            throw;
        }

        if (_game.Graphics is not null)
        {
            _game.Graphics.MainView.Renderer.RayTracing = false;
        }

        return this;
    }

    public void Run(float seconds = FrameSeconds)
    {
        int frames = (int)MathF.Ceiling((seconds / FrameSeconds) - 0.001f);
        for (int i = 0; i < frames; i++)
        {
            _game!.Engine.Time.Advance(TimeSpan.FromSeconds(FrameSeconds));
            _game.RunFrame();
            foreach (PropEvent told in _game.Events.Get<PropEvent>().AsSpan())
            {
                Told.Add(told);
            }
        }
    }

    public bool WasTold(PropEventType type)
    {
        return Told.Exists(told => told.Type == type);
    }

    public Entity AddHolder(Vector3 position)
    {
        Entity holder = _game!.Entities.Create();
        Transform place = Transform.Identity;
        place.Position = position;
        _game.Transforms.Add(holder, in place, Entity.None);
        return holder;
    }

    /// <summary>Does effects as a rule about the target does.</summary>
    public void Do(string effects, Entity target, Entity by = default)
    {
        List<string> problems = new List<string>();
        using JsonDocument document = JsonDocument.Parse("{ \"effects\": " + effects + " }");
        Framework.Reading.FieldReader fields = Framework.Reading.FieldReader.ForFile(document.RootElement, "Test", problems);
        EffectList list = fields.Effects("effects"u8, _game!.Rules, out _);
        problems.Should().BeEmpty();
        list.Apply(new RuleContext(by, target, _game.Facts, _game.EntityTags, _game.Entities));
    }

    public void Save()
    {
        _game!.Saves.Write("Quick", SaveKindType.Quick);
        Run();
    }

    public void LoadSaved()
    {
        string problem;
        _game!.Saves.Load("Quick", out problem).Should().BeTrue(problem);
        Run();
    }

    public Entity Find(string id)
    {
        Entity found = _game!.Names.Find(EntityId.Parse(id));
        found.IsNone.Should().BeFalse("the entity " + id + " is loaded");
        return found;
    }

    public string Write(Entity entity)
    {
        ComponentKind kind = _game!.Components.Find(PropKind.Key)!;
        using MemoryStream stream = new MemoryStream();
        using (Utf8JsonWriter writer = new Utf8JsonWriter(stream))
        {
            kind.Write(entity, writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>Everything told so far, a line each.</summary>
    public string LogText()
    {
        StringBuilder text = new StringBuilder();
        for (int i = 0; i < Output.Count; i++)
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
        _game?.Dispose();
        for (int i = 0; i < Output.Count; i++)
        {
            if (Output.GetLevel(i) >= LogLevel.Error)
            {
                Assert.Fail("An error was logged: " + new string(Output.GetText(i)));
            }
        }
    }

    public static string Text(Vector3 value)
    {
        return string.Create(CultureInfo.InvariantCulture, $"[{value.X}, {value.Y}, {value.Z}]");
    }
}
