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
using Straylight.Engine.Sound;
using Straylight.Extensions.Vehicles.Tests.Files;
using Straylight.Extensions.Water;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Animation.Animators;
using Straylight.Framework.Graphics.Views;
using Straylight.Framework.Navigation.Movers;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Physics.Shapes;
using Straylight.Framework.Saves;

namespace Straylight.Extensions.Vehicles.Tests;

/// <summary>
/// A game with the Vehicles extension and no GPU, run in frames of a sixtieth of a second on a wide flat road of friction 0.5 (or a
/// slope of it), its vehicles the presets built beside the tests or <c>Test.slvehicle</c>, a box on four wheels. Disposing it fails
/// the test on any error logged.
/// </summary>
public sealed class VehicleTableTestsBuilder : IDisposable
{
    public const float FrameSeconds = 1f / 60;

    public const string VehicleId = "00000000000000c1";
    public const string TestFile = "Test.slvehicle";

    private readonly List<string> _entities = new List<string>();
    private readonly List<VehicleEvent> _told = new List<VehicleEvent>();
    private Entity _driver;
    private Game? _game;
    private bool _playing = true;
    private bool _drawn;
    private bool _heard;
    private bool _wet;

    public VehicleTableTestsBuilder()
    {
        Files.Add(TestFile, VehicleFileTestsBuilder.Box);
    }

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(64, 8192);

    public VehiclesExtension Extension { get; } = new VehiclesExtension();

    public Game Game
    {
        get
        {
            return _game!;
        }
    }

    public PhysicsManager Physics
    {
        get
        {
            return _game!.Physics;
        }
    }

    public VehicleTable Vehicles
    {
        get
        {
            return Extension.Vehicles;
        }
    }

    public Entity Vehicle
    {
        get
        {
            return Find(VehicleId);
        }
    }

    public Vector3 Place
    {
        get
        {
            return _game!.Transforms.GetWorldPosition(Vehicle);
        }
    }

    /// <summary>Along its nose, in metres a second.</summary>
    public float Speed
    {
        get
        {
            return Extension.Vehicles.GetSpeed(Vehicle);
        }
    }

    /// <summary>Degrees its roof is off upright.</summary>
    public float Lean
    {
        get
        {
            Vector3 up = Vector3.Transform(Vector3.UnitY, _game!.Transforms.GetWorldRotation(Vehicle));
            return float.RadiansToDegrees(MathF.Acos(Math.Clamp(up.Y, -1, 1)));
        }
    }

    /// <summary>On a GPU, or the test is skipped without one.</summary>
    public VehicleTableTestsBuilder Drawn()
    {
        _drawn = true;
        return this;
    }

    /// <summary>With the Water extension and a still lake of 200 m, its surface at 0 and 3 m deep.</summary>
    public VehicleTableTestsBuilder WithLake()
    {
        return WithWater("{ \"shape\": \"lake\", \"look\": \"Extensions/Water/Looks/CalmLake.slwater\", \"outline\": [[-100, -100], [100, -100], [100, 100], [-100, 100]], \"depth\": 3, \"carve\": false, \"sound\": false }");
    }

    /// <summary>With the Water extension and a body of water as the scene writes it.</summary>
    public VehicleTableTestsBuilder WithWater(string row)
    {
        _wet = true;
        return WithEntity("{ \"id\": \"00000000000000d1\", \"name\": \"Water\", \"transform\": {}, \"water\": " + row + " }");
    }

    /// <summary>With sound, mixed and played nowhere.</summary>
    public VehicleTableTestsBuilder Heard()
    {
        _heard = true;
        return this;
    }

    public VehicleTableTestsBuilder Editing()
    {
        _playing = false;
        return this;
    }

    /// <summary>The road, tipped by a slope of the share (0.2 climbs 20 cm a metre toward +Z).</summary>
    public VehicleTableTestsBuilder WithRoad(float slope = 0)
    {
        float angle = MathF.Atan(slope);
        Quaternion tip = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -angle);
        Vector3 middle = Vector3.Transform(new Vector3(0, -1, 0), tip);
        return WithEntity("{ \"id\": \"0000000000000001\", \"name\": \"Road\", \"transform\": { \"position\": " + Text(middle) + ", \"rotation\": " + Text(tip) + " }, \"rigidBody\": { \"shape\": { \"box\": [400, 1, 1500] } } }");
    }

    public VehicleTableTestsBuilder WithVehicle(string file, Vector3 position = default, float slope = 0, float yaw = 0, string id = VehicleId, string more = "")
    {
        Quaternion rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.Atan(slope)) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, float.DegreesToRadians(yaw));
        return WithEntity("{ \"id\": \"" + id + "\", \"name\": \"Vehicle\", \"transform\": { \"position\": " + Text(position) + ", \"rotation\": " + Text(rotation) + " }, \"vehicle\": { \"file\": \"" + file + "\"" + more + " } }");
    }

    public VehicleTableTestsBuilder WithPreset(string name, float slope = 0, float yaw = 0)
    {
        return WithVehicle(VehiclesExtension.Folder + name + ".slvehicle", default, slope, yaw);
    }

    /// <summary>A rail through the points, which are places in the world.</summary>
    public VehicleTableTestsBuilder WithRail(string id, bool closed, params Vector3[] points)
    {
        string list = string.Join(", ", points.Select(point => Text(point)));
        return WithEntity("{ \"id\": \"" + id + "\", \"name\": \"Rail\", \"transform\": {}, \"rail\": { \"points\": [" + list + "], \"closed\": " + (closed ? "true" : "false") + " } }");
    }

    public VehicleTableTestsBuilder WithEntity(string entry)
    {
        _entities.Add(entry);
        return this;
    }

    public Game Build()
    {
        Files.Add("Start.slscene", "{ \"entities\": [ " + string.Join(", ", _entities) + " ] }");
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        string content = Path.Combine(AppContext.BaseDirectory, "Content");
        options.Engine.Resources.Sources = new IFileSource[] { Files, new FolderSource(content) };
        options.Presentation = _drawn || _heard;
        if (_heard)
        {
            options.Engine.Sound = new SoundOptions();
        }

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
        options.Saves = new MemoryFileSource("saves");
        options.Navigation.CellSize = 2;
        options.Navigation.WalkerRadius = 2;
        options.Modules = _wet ? new GameModule[] { new WaterExtension(), Extension } : new GameModule[] { Extension };
        options.StartScene = "Start.slscene";
        options.StartPlaying = _playing;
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

        return _game;
    }

    public void Run(float seconds = FrameSeconds)
    {
        int frames = (int)MathF.Ceiling((seconds / FrameSeconds) - 0.001f);
        for (int i = 0; i < frames; i++)
        {
            _game!.Engine.Time.Advance(TimeSpan.FromSeconds(FrameSeconds));
            _game.RunFrame();
            foreach (VehicleEvent told in _game.Events.Get<VehicleEvent>().AsSpan())
            {
                _told.Add(told);
            }
        }
    }

    public void Drive(float throttle, float steer = 0, float brake = 0, float handBrake = 0)
    {
        VehicleControls controls = new VehicleControls { Throttle = throttle, Steer = steer, Brake = brake, HandBrake = handBrake };
        Extension.Vehicles.SetControls(Vehicle, in controls);
    }

    /// <summary>Drives straight on until it is this fast.</summary>
    public void SpeedUp(float speed)
    {
        Drive(1);
        for (int i = 0; i < 60 * 60 && Speed < speed; i++)
        {
            Run();
        }

        Speed.Should().BeGreaterThanOrEqualTo(speed);
    }

    /// <summary>Goes on for so long at about this speed with the wheel held over so far.</summary>
    public void Hold(float speed, float steer, float seconds)
    {
        for (float at = 0; at < seconds; at += FrameSeconds)
        {
            float throttle = Speed < speed ? 0.6f : 0;
            Drive(throttle, steer);
            Run();
        }
    }

    public void RunUntilSlower(float speed)
    {
        for (int i = 0; i < 60 * 60 && Speed > speed; i++)
        {
            Run();
        }

        Speed.Should().BeLessThanOrEqualTo(speed);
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

    /// <summary>Puts someone in the driving seat.</summary>
    public Entity SitDown()
    {
        _driver = AddPerson(new Vector3(50, 0, 50));
        Extension.Vehicles.Seats.Seat(Vehicle, 0, _driver).Should().BeTrue();
        return _driver;
    }

    public void StandUp()
    {
        Extension.Vehicles.Seats.Unseat(_driver, new Vector3(50, 0, 50), Quaternion.Identity).Should().BeTrue();
    }

    /// <summary>A person of 1.8 m who walks, with their origin at their middle, 0.9 m over their feet.</summary>
    public Entity AddPerson(Vector3 feet)
    {
        Entity person = _game!.Entities.Create();
        Transform place = Transform.Identity;
        place.Position = feet + new Vector3(0, 0.9f, 0);
        _game.Transforms.Add(person, in place, Entity.None);
        ShapeHandle capsule = Physics.Shapes.AddCapsule(0.3f, 1.8f);
        BodyDescription body = BodyDescription.Of(BodyKindType.Kinematic, capsule);
        body.Layer = PhysicsLayerType.Character;
        Physics.AddBody(person, in body);
        Physics.Shapes.Release(capsule);
        MoverDescription mover = MoverDescription.Of(1.4f);
        mover.GroundOffset = 0.9f;
        _game.Navigation.Movers.Add(person, in mover);
        AnimatorDescription animator = new AnimatorDescription();
        _game.Animation.Animators.Add(person, animator);
        return person;
    }

    /// <summary>A wall, or anything else still, as a box of the size standing at the place.</summary>
    public VehicleTableTestsBuilder WithWall(Vector3 foot, Vector3 size, string id)
    {
        Vector3 middle = foot + new Vector3(0, size.Y / 2, 0);
        Vector3 half = size / 2;
        return WithEntity("{ \"id\": \"" + id + "\", \"name\": \"Wall\", \"transform\": { \"position\": " + Text(middle) + " }, \"rigidBody\": { \"shape\": { \"box\": " + Text(half) + " } } }");
    }

    /// <summary>A block of the mass thrown at the car from the place at the speed.</summary>
    public Entity Throw(Vector3 from, Vector3 velocity, float mass)
    {
        Entity block = _game!.Entities.Create();
        Transform place = Transform.Identity;
        place.Position = from;
        _game.Transforms.Add(block, in place, Entity.None);
        ShapeHandle box = Physics.Shapes.AddBox(new Vector3(0.4f, 0.3f, 0.4f));
        BodyDescription body = BodyDescription.Of(BodyKindType.Dynamic, box);
        body.Mass = mass;
        Physics.AddBody(block, in body);
        Physics.Shapes.Release(box);
        Physics.SetVelocity(block, velocity);
        return block;
    }

    /// <summary>Turns the car over on its roof, where it falls and lies.</summary>
    public void TurnOver()
    {
        Quaternion over = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 3);
        Physics.SetPlace(Vehicle, Place + new Vector3(0, 2, 0), over);
        Physics.Wake(Vehicle);
        Run(4);
    }

    public List<VehicleEvent> Told
    {
        get
        {
            return _told;
        }
    }

    public Entity Find(string id)
    {
        Entity found = _game!.Names.Find(EntityId.Parse(id));
        found.IsNone.Should().BeFalse("the entity " + id + " is loaded");
        return found;
    }

    /// <summary>The vehicle's row as its scene file holds it.</summary>
    public string Write(Entity entity)
    {
        ComponentKind kind = _game!.Components.Find(VehicleKind.Key)!;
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
                text.Append(Output.GetText(i));
                text.Append('\n');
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

    public static string Text(Quaternion value)
    {
        return string.Create(CultureInfo.InvariantCulture, $"[{value.X}, {value.Y}, {value.Z}, {value.W}]");
    }
}
