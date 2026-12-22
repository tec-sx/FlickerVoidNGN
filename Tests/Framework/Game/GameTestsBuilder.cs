using System.Text.Json;
using Straylight.Engine.Managers.Graphics;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Windowing;
using Straylight.Engine.Managers.Sound;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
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

    private readonly List<GameModule> _modules = new List<GameModule>();
    private string? _startScene;
    private bool _playing = true;
    private int _frameLimit;
    private bool _inWindow;
    private bool _sound;
    private bool _input;

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryFileSource SavesFolder { get; } = new MemoryFileSource("saves");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(32, 4096);

    /// <summary>What modules, kinds and systems were told, in order: "Gameplay.Load", "logic.Update".</summary>
    public List<string> Calls { get; } = new List<string>();

    public GameTestsBuilder WithModule(GameModule module)
    {
        _modules.Add(module);
        return this;
    }

    public GameTestsBuilder WithStartScene()
    {
        Files.Add("Scenes/Start.slscene", StartScene);
        _startScene = "Scenes/Start.slscene";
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

    /// <summary>In a hidden window of its own; the test is skipped where none can be opened.</summary>
    public GameTestsBuilder InWindow()
    {
        _inWindow = true;
        return this;
    }

    /// <summary>With the Engine's sound, without a device.</summary>
    public GameTestsBuilder WithSound()
    {
        _sound = true;
        return this;
    }

    public GameTestsBuilder WithInput()
    {
        _input = true;
        return this;
    }

    public GameOptions CreateOptions()
    {
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        options.Engine.Resources.Sources = new IFileSource[] { Files };
        options.Modules = _modules.ToArray();
        options.StartScene = _startScene;
        options.StartPlaying = _playing;
        options.Saves = SavesFolder;
        options.Seed = 7;
        options.FrameLimit = _frameLimit;
        options.Engine.Input = _input;
        if (_sound)
        {
            options.Engine.Sound = new SoundOptions();
        }

        if (_inWindow)
        {
            string content = Path.Combine(AppContext.BaseDirectory, "Content");
            options.Engine.Resources.Sources = new IFileSource[] { new FolderSource(content), Files };
            options.Engine.Graphics = new GraphicsOptions();
            options.Engine.Graphics.Device.PipelineCacheFolder = null;
            options.Engine.Graphics.Window = new WindowOptions();
            options.Engine.Graphics.Window.Size = new WindowSize(64, 64);
            options.Engine.Graphics.Window.Visible = false;
        }

        return options;
    }

    public Game Build()
    {
        GameOptions options = CreateOptions();
        try
        {
            return Game.Create(options);
        }
        catch (Exception exception) when (_inWindow && (exception is GraphicsUnavailableException || exception is InvalidOperationException))
        {
            Assert.Skip("No window can be opened here: " + exception.Message);
            throw;
        }
    }

    /// <summary>A frame as long as the seconds given.</summary>
    public static bool Step(Game game, float seconds)
    {
        game.Engine.Time.Advance(TimeSpan.FromSeconds(seconds));
        return game.RunFrame();
    }

    /// <summary>A module that says when it is loaded, started and unloaded, and declares what the test hands it.</summary>
    public sealed class TestModule : GameModule
    {
        private readonly string _name;
        private readonly List<string> _calls;

        public TestModule(string name, List<string> calls)
        {
            _name = name;
            _calls = calls;
        }

        /// <summary>Runs as the module loads, after its call is recorded.</summary>
        public Action<Game>? OnLoad;

        public override string Name
        {
            get
            {
                return _name;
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
        return game.Saves.List().Length;
    }
}
