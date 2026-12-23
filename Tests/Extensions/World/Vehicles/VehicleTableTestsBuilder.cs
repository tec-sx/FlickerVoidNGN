using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Vehicles.Tests.Files;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics;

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
    private Game? _game;
    private bool _playing = true;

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
        options.Presentation = false;
        options.Seed = 3;
        options.Navigation.CellSize = 2;
        options.Navigation.WalkerRadius = 2;
        options.Modules = new GameModule[] { Extension };
        options.StartScene = "Start.slscene";
        options.StartPlaying = _playing;
        _game = Game.Create(options);
        return _game;
    }

    public void Run(float seconds = FrameSeconds)
    {
        int frames = (int)MathF.Ceiling((seconds / FrameSeconds) - 0.001f);
        for (int i = 0; i < frames; i++)
        {
            _game!.Engine.Time.Advance(TimeSpan.FromSeconds(FrameSeconds));
            _game.RunFrame();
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

    public void RunUntilSlower(float speed)
    {
        for (int i = 0; i < 60 * 60 && Speed > speed; i++)
        {
            Run();
        }

        Speed.Should().BeLessThanOrEqualTo(speed);
    }

    /// <summary>Puts someone in the driving seat.</summary>
    public void SitDown()
    {
        Vehicle vehicle = Extension.Vehicles.Get(Vehicle);
        Extension.Vehicles.SetOccupant(vehicle, vehicle.Model.DrivingSeat, _game!.Entities.Create());
    }

    public void StandUp()
    {
        Vehicle vehicle = Extension.Vehicles.Get(Vehicle);
        Extension.Vehicles.SetOccupant(vehicle, vehicle.Model.DrivingSeat, Entity.None);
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
