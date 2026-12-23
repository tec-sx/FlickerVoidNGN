using System.Globalization;
using System.Numerics;
using System.Text;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Input;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Camera;
using Straylight.Extensions.Character;
using Straylight.Extensions.Vehicles;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Kits.Creatures;

namespace Straylight.Kits.Driving.Tests;

/// <summary>
/// A playing game of the Vehicles and Camera extensions and the Driving kit, heard and seen by no device, in frames of a sixtieth of a
/// second: a wide ground, a small car at the middle, nose +Z, its driver's door at +X, the player four metres off that side and a
/// camera high up that sees flatly. Disposing it fails the test on any error logged.
/// </summary>
public sealed class DrivingKitTestsBuilder : IDisposable
{
    public const float FrameSeconds = 1f / 60;
    public const string CarId = "00000000000000c1";
    public const string TrailerId = "00000000000000c2";
    public const string PlayerId = "00000000000000a1";
    public const string FriendId = "00000000000000a2";
    public const string CameraId = "00000000000000e1";

    private const string Map = """
        {
          "actions": [
            { "id": "Input.Point", "bindings": [ { "button": "Left" } ] },
            { "id": "Input.Drive.Move", "bindings": [ { "key": "W", "value": [0, 1] }, { "key": "S", "value": [0, -1] }, { "key": "A", "value": [-1, 0] }, { "key": "D", "value": [1, 0] } ] },
            { "id": "Input.Drive.Accelerate", "bindings": [ { "key": "Up" } ] },
            { "id": "Input.Drive.Brake", "bindings": [ { "key": "Down" } ] },
            { "id": "Input.Drive.HandBrake", "bindings": [ { "key": "Space" } ] },
            { "id": "Input.Drive.Lamps", "bindings": [ { "key": "L" } ] },
            { "id": "Input.Drive.Horn", "bindings": [ { "key": "H" } ] },
            { "id": "Input.Drive.Trailer", "bindings": [ { "key": "T" } ] },
            { "id": "Input.Drive.Leave", "bindings": [ { "key": "E" } ] }
          ],
          "contexts": [
            { "id": "Input.Context.World", "actions": [ "Input.Point" ] },
            { "id": "Input.Context.Driving", "actions": [ "Input.Drive.Move", "Input.Drive.Accelerate", "Input.Drive.Brake", "Input.Drive.HandBrake", "Input.Drive.Lamps", "Input.Drive.Horn", "Input.Drive.Trailer", "Input.Drive.Leave" ] }
          ],
          "world": "Input.Context.World"
        }
        """;

    private const int FirstPerson = 0xd1;

    // Everybody stands at rest but for the limbs somebody gives a place.
    private const string LimbsSetup = """
        {
          "skeleton": "Kits/Creatures/Biped/Humanoid.slskeleton",
          "scopes": ["FullBody"],
          "nodes": [
            { "type": "scope", "id": "body", "scope": "FullBody" },
            { "type": "limbIk", "id": "leg_left", "limb": "Leg.Left" },
            { "type": "limbIk", "id": "leg_right", "limb": "Leg.Right" },
            { "type": "limbIk", "id": "arm_left", "limb": "Arm.Left" },
            { "type": "limbIk", "id": "arm_right", "limb": "Arm.Right" },
            { "type": "output", "id": "output" }
          ],
          "links": [
            { "from": "body", "to": "leg_left", "input": "Pose" },
            { "from": "leg_left", "to": "leg_right", "input": "Pose" },
            { "from": "leg_right", "to": "arm_left", "input": "Pose" },
            { "from": "arm_left", "to": "arm_right", "input": "Pose" },
            { "from": "arm_right", "to": "output", "input": "Pose" }
          ]
        }
        """;

    private readonly List<string> _entities = new List<string>();
    private readonly List<VehicleEvent> _told = new List<VehicleEvent>();
    private readonly VehiclesExtension _vehicles = new VehiclesExtension();
    private readonly CameraExtension _camera = new CameraExtension();
    private string _file = VehiclesExtension.SmallCar;
    private Vector3 _player = new Vector3(5, 0.9f, 0);
    private Game? _game;

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(64, 8192);

    public DrivingKit Kit { get; } = new DrivingKit();

    public Game Game => _game!;

    public BoardingTable Boardings => Kit.Boardings;

    public VehicleTable Vehicles => _vehicles.Vehicles;

    public CameraDirector Director => _camera.Director!;

    public Entity Car => Find(CarId);

    public Entity Trailer => Find(TrailerId);

    public Entity Player => Find(PlayerId);

    public List<VehicleEvent> Told => _told;

    /// <summary>Whether the keys are the vehicle's.</summary>
    public bool HasDrivingKeys => _game!.Input!.IsHeldContext(Tag("Input.Context.Driving"));

    public Vector3 PlaceOf(Entity entity)
    {
        return _game!.Transforms.GetWorldPosition(entity);
    }

    public DrivingKitTestsBuilder WithPlayerAt(float x, float z)
    {
        _player = new Vector3(x, 0.9f, z);
        return this;
    }

    /// <summary>A trailer straight behind the car, its middle so far from the car's.</summary>
    public DrivingKitTestsBuilder WithTrailerBehind(float metres)
    {
        _entities.Add("{ \"id\": \"" + TrailerId + "\", \"name\": \"Trailer\", \"transform\": { \"position\": " + Text(new Vector3(0, 0, -metres)) + " }, \"vehicle\": { \"file\": \"" + VehiclesExtension.Trailer + "\" } }");
        return this;
    }

    /// <summary>Another vehicle of the extension's instead of the small car.</summary>
    public DrivingKitTestsBuilder WithVehicle(string name)
    {
        _file = "Extensions/Vehicles/" + name + ".slvehicle";
        return this;
    }

    /// <summary>So many of the Creatures kit's people, of the size, in a row off the driver's side; their limbs go where they are told.</summary>
    public DrivingKitTestsBuilder WithPeople(int count, float size)
    {
        Files.Add("Characters/Guest.slcharacter", "{ \"extends\": \"Kits/Creatures/Biped/Person.slcharacter\", \"setup\": \"Animations/Guest.slanim\" }");
        Files.Add("Animations/Guest.slanim", LimbsSetup);
        for (int i = 0; i < count; i++)
        {
            string id = (FirstPerson + i).ToString("x16", CultureInfo.InvariantCulture);
            _entities.Add("{ \"id\": \"" + id + "\", \"name\": \"Guest\", \"transform\": { \"position\": " + Text(new Vector3(6, 0, 2 + i)) + ", \"scale\": " + Text(new Vector3(size)) + " }, \"mover\": { \"speed\": 1.6 }, \"animator\": { \"actor\": \"Characters/Guest.slcharacter\" } }");
        }

        return this;
    }

    public Entity PersonAt(int index)
    {
        return Find((FirstPerson + index).ToString("x16", CultureInfo.InvariantCulture));
    }

    public DrivingKitTestsBuilder WithFriendAt(float x, float z)
    {
        _entities.Add(Person(FriendId, "Friend", new Vector3(x, 0.9f, z), string.Empty));
        return this;
    }

    public DrivingKitTestsBuilder WithWall(float x, float z, float halfX, float halfZ)
    {
        _entities.Add("{ \"id\": \"" + (0xb0 + _entities.Count).ToString("x16", CultureInfo.InvariantCulture) + "\", \"name\": \"Wall\", \"transform\": { \"position\": " + Text(new Vector3(x, 1, z)) + " }, \"rigidBody\": { \"shape\": { \"box\": " + Text(new Vector3(halfX, 1, halfZ)) + " } } }");
        return this;
    }

    public Game Build()
    {
        _entities.Add("{ \"id\": \"0000000000000001\", \"name\": \"Ground\", \"transform\": { \"position\": [0, -1, 0] }, \"rigidBody\": { \"shape\": { \"box\": [30, 1, 200] } } }");
        _entities.Add("{ \"id\": \"" + CarId + "\", \"name\": \"Car\", \"transform\": {}, \"vehicle\": { \"file\": \"" + _file + "\" } }");
        _entities.Add(Person(PlayerId, "Player", _player, ", \"player\": {}"));
        _entities.Add("{ \"id\": \"" + CameraId + "\", \"name\": \"Camera\", \"transform\": { \"position\": [0, 20, 20], \"rotation\": [-0.38268343, 0, 0, 0.9238795] }, \"camera\": { \"projection\": \"orthographic\", \"height\": 12 }, \"startCamera\": {} }");
        Files.Add("Start.slscene", "{ \"entities\": [ " + string.Join(", ", _entities) + " ] }");
        Files.Add("Input/Controls.slinput", Map);
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Input = true;
        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        options.Engine.Resources.Sources = new IFileSource[] { Files, new FolderSource(Path.Combine(AppContext.BaseDirectory, "Content")) };
        options.Presentation = true;
        options.InputMap = "Input/Controls.slinput";
        options.Seed = 3;
        options.Saves = new MemoryFileSource("saves");
        options.Modules = new GameModule[] { _vehicles, _camera, new CharacterExtension(), new CreaturesKit(), Kit };
        options.StartScene = "Start.slscene";
        _game = Game.Create(options);
        Run(0.5f);
        return _game;
    }

    /// <summary>The player walks to the car, gets in and sits.</summary>
    public void GetIn()
    {
        Boardings.Enter(Player, Car, -1, false).Should().BeTrue();
        RunUntil(() => Boardings.GetState(Player) == BoardingStateType.Seated, 15);
        Run();
    }

    /// <summary>The player gets in, and out again when the state is one of getting out, as far as the state.</summary>
    public void GoTo(BoardingStateType state)
    {
        if (!Vehicles.Seats.IsSeated(Player))
        {
            Boardings.Enter(Player, Car, -1, false);
        }

        if (state == BoardingStateType.Stopping || state == BoardingStateType.Leaving)
        {
            RunUntil(() => Boardings.GetState(Player) == BoardingStateType.Seated, 15);
            Run();
            Boardings.Leave(Player).Should().BeTrue();
        }

        RunUntil(() => Boardings.GetState(Player) == state, 15);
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

    public void RunUntil(Func<bool> done, float seconds)
    {
        for (float at = 0; at < seconds && !done(); at += FrameSeconds)
        {
            Run();
        }

        done().Should().BeTrue("it was to come within " + seconds + " s");
    }

    public void Hold(Key key)
    {
        _game!.Engine.Input!.Events.Add(InputEvent.KeyDown(key));
    }

    public void LetGo(Key key)
    {
        _game!.Engine.Input!.Events.Add(InputEvent.KeyUp(key));
    }

    public void Press(Key key)
    {
        Hold(key);
        Run();
        LetGo(key);
        Run();
    }

    public void SaveAndLoad()
    {
        string problem;
        _game!.Saves.Write("Quick", SaveKindType.Quick);
        Run();
        _game.Saves.Load("Quick", out problem).Should().BeTrue(problem);
        Run();
    }

    public Entity Find(string id)
    {
        Entity found = _game!.Names.Find(EntityId.Parse(id));
        found.IsNone.Should().BeFalse("the entity " + id + " is loaded");
        return found;
    }

    public Tag Tag(string name)
    {
        return _game!.Tags.Get(name);
    }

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
        _game?.Dispose();
        for (int i = 0; i < Output.Count; i++)
        {
            if (Output.GetLevel(i) >= LogLevel.Error)
            {
                Assert.Fail("An error was logged: " + new string(Output.GetText(i)));
            }
        }
    }

    private static string Person(string id, string name, Vector3 place, string more)
    {
        return "{ \"id\": \"" + id + "\", \"name\": \"" + name + "\", \"transform\": { \"position\": " + Text(place) + " }, \"rigidBody\": { \"kind\": \"kinematic\", \"layer\": \"character\", \"shape\": { \"capsule\": [0.3, 1.8] } }, \"mover\": { \"speed\": 1.6, \"groundOffset\": 0.9 }" + more + " }";
    }

    private static string Text(Vector3 value)
    {
        return string.Create(CultureInfo.InvariantCulture, $"[{value.X}, {value.Y}, {value.Z}]");
    }
}
