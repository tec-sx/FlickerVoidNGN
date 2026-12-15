using System.Text.Json;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Tests;

public sealed class GameTestsBuilder
{
    public const string StartScene = """
        {
          "entities": [
            { "id": "0000000000000001", "name": "Door", "marker": {} },
            { "id": "0000000000000002", "name": "Lamp", "parent": "0000000000000001", "transform": { "position": [0, 2, 0] } }
          ]
        }
        """;

    private readonly List<Kit> _kits = new List<Kit>();
    private string? _startScene;
    private bool _playing = true;
    private int _frameLimit;

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryFileSource SavesFolder { get; } = new MemoryFileSource("saves");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(32, 4096);

    /// <summary>What kits, kinds and systems were told, in order: "Gameplay.Load", "logic.Update".</summary>
    public List<string> Calls { get; } = new List<string>();

    public GameTestsBuilder WithKit(Kit kit)
    {
        _kits.Add(kit);
        return this;
    }

    public GameTestsBuilder WithStartScene()
    {
        Files.Add("Scenes/Start.fvscene", StartScene);
        _startScene = "Scenes/Start.fvscene";
        return this;
    }

    public GameTestsBuilder WithFile(string path, string json)
    {
        Files.Add(path, json);
        return this;
    }

    public GameTestsBuilder NotPlaying()
    {
        _playing = false;
        return this;
    }

    public GameTestsBuilder WithFrameLimit(int frames)
    {
        _frameLimit = frames;
        return this;
    }

    public GameOptions CreateOptions()
    {
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        options.Engine.Resources.Sources = new IFileSource[] { Files };
        options.Kits = _kits.ToArray();
        options.StartScene = _startScene;
        options.StartPlaying = _playing;
        options.Saves = SavesFolder;
        options.Seed = 7;
        options.FrameLimit = _frameLimit;
        return options;
    }

    public Game Build()
    {
        return Game.Create(CreateOptions());
    }

    /// <summary>A frame as long as the seconds given.</summary>
    public static bool Step(Game game, float seconds)
    {
        game.Engine.Time.Advance(TimeSpan.FromSeconds(seconds));
        return game.RunFrame();
    }

    /// <summary>A kit that says when it is loaded, started and unloaded, and declares what the test hands it.</summary>
    public sealed class TestKit : Kit
    {
        private readonly string _name;
        private readonly string[] _requires;
        private readonly List<string> _calls;

        public TestKit(string name, List<string> calls, params string[] requires)
        {
            _name = name;
            _calls = calls;
            _requires = requires;
        }

        /// <summary>Runs as the kit loads, after its call is recorded.</summary>
        public Action<Game>? OnLoad;

        public override string Name
        {
            get
            {
                return _name;
            }
        }

        public override ReadOnlySpan<string> Requires
        {
            get
            {
                return _requires;
            }
        }

        public override void Load(Game game)
        {
            _calls.Add(_name + ".Load");
            if (OnLoad is not null)
            {
                OnLoad(game);
            }
        }

        public override void Start(Game game)
        {
            _calls.Add(_name + ".Start");
        }

        public override void Unload(Game game)
        {
            _calls.Add(_name + ".Unload");
        }
    }

    /// <summary>A system that says when it ran, and does what the test hands it.</summary>
    public sealed class TestSystem : GameSystem
    {
        private readonly List<string> _calls;

        public TestSystem(string name, List<string> calls)
            : base(name)
        {
            _calls = calls;
        }

        public Action<FrameTime>? OnUpdate;

        public override void Update(in FrameTime time)
        {
            _calls.Add(Name + ".Update");
            if (OnUpdate is not null)
            {
                OnUpdate(time);
            }
        }
    }

    /// <summary>A kind with no data: <c>"marker": {}</c>, saying when its rows were activated.</summary>
    public sealed class MarkerKind : ComponentKind
    {
        private readonly HashSet<Entity> _rows = new HashSet<Entity>();
        private readonly List<string> _calls;

        public MarkerKind(List<string> calls)
            : base("marker", 50)
        {
            _calls = calls;
        }

        public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
        {
            for (int i = 0; i < entities.Length; i++)
            {
                _rows.Add(entities[i]);
            }
        }

        public override void Write(Entity entity, Utf8JsonWriter writer)
        {
            writer.WriteStartObject();
            writer.WriteEndObject();
        }

        public override bool Has(Entity entity)
        {
            return _rows.Contains(entity);
        }

        public override void Remove(Entity entity)
        {
            _rows.Remove(entity);
        }

        public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
        {
            for (int i = 0; i < destroyed.Length; i++)
            {
                _rows.Remove(destroyed[i]);
            }
        }

        public override void Activate(ReadOnlySpan<Entity> entities)
        {
            _calls.Add("marker.Activate " + entities.Length);
        }

        public override void Deactivate(ReadOnlySpan<Entity> entities)
        {
            _calls.Add("marker.Deactivate " + entities.Length);
        }
    }

    /// <summary>The saves written, by slot.</summary>
    public int CountSaves(Game game)
    {
        Span<SaveInfo> saves = new SaveInfo[8];
        return game.Saves.List(saves);
    }
}
