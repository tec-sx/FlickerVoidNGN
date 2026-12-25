using System.Numerics;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Engine.Sound;
using Straylight.Extensions.Architect;
using Straylight.Extensions.Senses.Awareness;
using Straylight.Extensions.Senses.Hearing;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Perception;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Physics.Shapes;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses.Tests;

/// <summary>
/// A game with the Senses extension, headless and as light as day unless a test asks for a picture's light, in which one standing
/// still shows as well as one walking unless it asks otherwise. It collects what the senses tell. Disposing it fails the test on any
/// error logged.
/// </summary>
public sealed class SensesExtensionTestsBuilder : IDisposable
{
    public const float FrameSeconds = 1 / 60f;

    private readonly MemoryFileSource _files = new MemoryFileSource("content");
    private readonly MemoryLogOutput _output = new MemoryLogOutput(256, 65536);
    private float? _light;
    private bool _sound;
    private int _workers;
    private string? _settings;
    private string? _scene;
    private Game? _game;
    private uint _nextId = 0x100;

    public SensesExtension Senses { get; private set; } = new SensesExtension();

    public ArchitectExtension? Architect { get; private set; }

    public List<AwarenessEvent> Told { get; } = new List<AwarenessEvent>();

    public List<WitnessEvent> Witnessed { get; } = new List<WitnessEvent>();

    public List<StepEvent> Steps { get; } = new List<StepEvent>();

    public Game Game
    {
        get
        {
            return _game!;
        }
    }

    public AwarenessTable Awareness
    {
        get
        {
            return Senses.Awareness;
        }
    }

    /// <summary>A game with a picture's light but no graphics: an even light, as a share between the darkest and the fullest that eyes tell.</summary>
    public SensesExtensionTestsBuilder WithLight(float share)
    {
        _light = share;
        return this;
    }

    /// <summary>A game that plays sound, on no device.</summary>
    public SensesExtensionTestsBuilder WithSound()
    {
        _sound = true;
        return this;
    }

    public SensesExtensionTestsBuilder WithFile(string path, string json)
    {
        _files.Add(path, json);
        return this;
    }

    /// <summary>With buildings in the scene.</summary>
    public SensesExtensionTestsBuilder WithArchitect()
    {
        Architect = new ArchitectExtension();
        return this;
    }

    public SensesExtensionTestsBuilder WithWorkers(int workers)
    {
        _workers = workers;
        return this;
    }

    public SensesExtensionTestsBuilder WithSettings(string json)
    {
        _settings = json;
        return this;
    }

    public SensesExtensionTestsBuilder WithScene(string json)
    {
        _scene = json;
        return this;
    }

    public SensesExtensionTestsBuilder Build()
    {
        _files.Add("Tags.sltags", """
            { "tags": [ "Perceivable.Player", "Perceivable.Oddity", "Mark.Armed", "Mark.Stealing", "Worn.Hood", "Worn.Dark", "Worn.Boots",
              "Surface.Gravel", "Surface.Carpet", "Circle.Inn", "Circle.Watch", "Scent.Meat", "Guard.Goal", "Guard.Rest", "Guard.Search", "Guard.Chase", "Guard.Give", "Hold.Dialogue", "Room.Hall" ] }
            """);
        if (_settings is not null)
        {
            _files.Add("Game.slsenses", _settings);
            Senses = new SensesExtension("Game.slsenses");
        }

        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = _workers;
        options.Engine.Log.Outputs = new ILogOutput[] { _output };
        options.Engine.Resources.Sources = new IFileSource[] { _files };
        options.Presentation = _light is not null || _sound;
        if (_sound)
        {
            options.Engine.Sound = new SoundOptions();
        }

        if (_light is not null)
        {
            SensesSettings settings = new SensesSettings();
            float ambient = float.Lerp(settings.DarkLight, settings.FullLight, _light.Value);
            _files.Add("Test.slmood", FormattableString.Invariant($"{{ \"ambient\": {ambient}, \"sunIntensity\": 0, \"moonIntensity\": 0 }}"));
            options.Mood = "Test.slmood";
        }

        options.TagsFile = "Tags.sltags";
        options.StartPlaying = true;
        options.Modules = new GameModule[] { Senses };
        if (Architect is not null)
        {
            options.Modules = new GameModule[] { Senses, Architect };
        }

        if (_scene is not null)
        {
            _files.Add("Start.slscene", _scene);
            options.StartScene = "Start.slscene";
        }

        _game = Game.Create(options);
        if (_settings is null)
        {
            Senses.Settings.StillSight = 1;
        }

        return this;
    }

    public Tag Tag(string name)
    {
        return Game.Tags.Get(name);
    }

    public Entity Place(Vector3 position)
    {
        Entity entity = Game.Entities.Create();
        Transform local = Transform.Identity;
        local.Position = position;
        Game.Transforms.Add(entity, in local, Entity.None);
        Game.Names.Set(entity, new EntityId(_nextId), "Entity" + _nextId);
        _nextId++;
        return entity;
    }

    /// <summary>One who looks along +Z from the place, ten metres far, and hears as far, all it sees in its focus.</summary>
    public Entity Keeper(Vector3 position)
    {
        SensesDescription senses = SensesDescription.Default();
        senses.FocusAngle = MathF.Tau;
        return Keeper(position, Eyes(), in senses);
    }

    public Entity Keeper(Vector3 position, in PerceiverDescription eyes, in SensesDescription senses)
    {
        Entity keeper = Place(position);
        Game.Navigation.Perception.AddPerceiver(keeper, eyes);
        Awareness.Add(keeper, in senses);
        return keeper;
    }

    public static PerceiverDescription Eyes()
    {
        PerceiverDescription eyes = PerceiverDescription.Default();
        eyes.SightRange = 10;
        eyes.HearingRange = 10;
        eyes.SightAngle = MathF.PI;
        eyes.Interval = FrameSeconds;
        eyes.EyeHeight = 1.6f;
        return eyes;
    }

    /// <summary>A perceivable player, its middle as high as the keepers' eyes.</summary>
    public Entity Player(Vector3 position)
    {
        Entity player = Place(position);
        Game.Navigation.Perception.AddPerceivable(player, 1.6f, Tag("Perceivable.Player"));
        return player;
    }

    public Entity Wall(Vector3 middle, Vector3 halfSize, PhysicsLayerType layer = PhysicsLayerType.Static)
    {
        Entity wall = Place(middle);
        ShapeHandle shape = Game.Physics.Shapes.AddBox(halfSize);
        BodyDescription body = BodyDescription.Of(BodyKindType.Static, shape);
        body.Layer = layer;
        Game.Physics.AddBody(wall, body);
        return wall;
    }

    /// <summary>A still floor whose top is at 0, for paths and feet.</summary>
    public Entity Floor(float halfSize)
    {
        return Wall(new Vector3(0, -0.5f, 0), new Vector3(halfSize, 0.5f, halfSize));
    }

    /// <summary>Gives the entity the state tree of a file added with <see cref="WithFile"/>.</summary>
    public void Think(Entity agent, string tree)
    {
        Game.Behaviour.Add(agent, Game.Behaviour.LoadTree(tree));
    }

    public Entity Room(Vector3 middle, Vector3 halfSize)
    {
        Entity room = Place(middle);
        ShapeHandle shape = Game.Physics.Shapes.AddBox(halfSize);
        Game.Physics.Triggers.Add(room, shape, Tag("Room.Hall"), Straylight.Framework.Rules.Tag.None);
        return room;
    }

    public void Put(Entity entity, Vector3 position)
    {
        Game.Transforms.SetWorld(entity, position, Quaternion.Identity);
    }

    public AwarenessRecord Mind(Entity perceiver, Entity subject)
    {
        AwarenessRecord record;
        Awareness.TryGet(perceiver, subject, out record);
        return record;
    }

    public void Frame()
    {
        Game.Engine.Time.Advance(TimeSpan.FromSeconds(FrameSeconds));
        Game.RunFrame();
        Told.AddRange(Game.Events.Get<AwarenessEvent>().AsSpan());
        Witnessed.AddRange(Game.Events.Get<WitnessEvent>().AsSpan());
        Steps.AddRange(Game.Events.Get<StepEvent>().AsSpan());
    }

    public void Run(float seconds)
    {
        int frames = (int)MathF.Round(seconds / FrameSeconds);
        for (int i = 0; i < frames; i++)
        {
            Frame();
        }
    }

    /// <summary>Walks the entity a step a frame.</summary>
    public void Walk(Entity walker, Vector3 velocity, float seconds)
    {
        int frames = (int)MathF.Round(seconds / FrameSeconds);
        for (int i = 0; i < frames; i++)
        {
            Vector3 place = Game.Transforms.GetWorldPosition(walker);
            Put(walker, place + (velocity * FrameSeconds));
            Frame();
        }
    }

    public int Count(AwarenessEventType type, AwarenessType stage)
    {
        int count = 0;
        for (int i = 0; i < Told.Count; i++)
        {
            if (Told[i].Type == type && Told[i].Stage == stage)
            {
                count++;
            }
        }

        return count;
    }

    public List<string> Warnings()
    {
        List<string> warnings = new List<string>();
        for (int i = 0; i < _output.Count; i++)
        {
            if (_output.GetLevel(i) >= LogLevel.Warning)
            {
                warnings.Add(new string(_output.GetText(i)));
            }
        }

        return warnings;
    }

    public void Dispose()
    {
        if (_game is null)
        {
            return;
        }

        _game.Dispose();
        for (int i = 0; i < _output.Count; i++)
        {
            bool isError = _output.GetLevel(i) >= LogLevel.Error;
            isError.Should().BeFalse(new string(_output.GetText(i)));
        }
    }
}
