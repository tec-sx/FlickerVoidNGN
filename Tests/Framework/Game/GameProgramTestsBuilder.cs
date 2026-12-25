using Straylight.Engine.Services.Configuration;

namespace Straylight.Framework.Tests;

/// <summary>A game whose content is a folder of its own, run by the program with no window, its module listening.</summary>
public sealed class GameProgramTestsBuilder : IDisposable
{
    private readonly string _content;

    public GameProgramTestsBuilder()
    {
        _content = Directory.CreateTempSubdirectory("game").FullName;
        Setup = new TestSetup(this);
    }

    public TestSetup Setup { get; }

    /// <summary>The options as the program filled them in, once it ran.</summary>
    public GameOptions? Options { get; private set; }

    public List<string> Told { get; } = new List<string>();

    public string Content
    {
        get
        {
            return _content;
        }
    }

    public string ReadFile(string path)
    {
        return File.ReadAllText(Path.Combine(_content, path));
    }

    public GameProgramTestsBuilder WithFile(string path, string text)
    {
        string full = Path.Combine(_content, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
        return this;
    }

    /// <summary>Hollow, version 0.3, with its settings, tags and one scene.</summary>
    public GameProgramTestsBuilder WithProject()
    {
        WithFile("Config/Hollow.slproject", """{ "version": "0.3", "startScene": "Scenes/Start.slscene" }""");
        WithFile("Config/Hollow.slsettings", """{ "test.Speed": 2 }""");
        WithFile("Config/Hollow.sltags", """{ "tags": [ "Hollow.Tag" ] }""");
        WithFile("Scenes/Start.slscene", GameTestsBuilder.StartScene);
        WithFile("Scenes/Other.slscene", """{ "entities": [ { "id": "0000000000000001", "name": "Well", "marker": {} } ] }""");
        return this;
    }

    public GameOptions Configure()
    {
        GameOptions options = new GameOptions();
        Setup.Configure(options, _content);
        return options;
    }

    public int Run(params string[] arguments)
    {
        return GameProgram.Run(arguments, Setup);
    }

    public void Dispose()
    {
        Setup.Dispose();
        Directory.Delete(_content, true);
    }

    /// <summary>The game's own class, over the test's content folder, with one module of the game's before it.</summary>
    public sealed class TestSetup : GameSetup
    {
        private readonly GameProgramTestsBuilder _builder;
        private readonly ConfigVariable _speed = ConfigVariable.CreateNumber("test.Speed", "How fast.", 1f);

        public TestSetup(GameProgramTestsBuilder builder)
        {
            _builder = builder;
        }

        public bool HasBegun { get; private set; }

        /// <summary>What the game finds wrong at its end.</summary>
        public int Code { get; set; }

        /// <summary>The names in the world and the speed at the run's end.</summary>
        public string End { get; private set; } = string.Empty;

        public float Speed
        {
            get
            {
                return _speed.Number;
            }
        }

        protected override GameModule[] CreateModules()
        {
            GameTestsBuilder.TestModule module = new GameTestsBuilder.TestModule("Wells", _builder.Told);
            module.OnLoad = game => game.Components.Register(new GameTestsBuilder.MarkerKind(new List<string>()));
            return new GameModule[] { module };
        }

        public override void Configure(GameOptions options, string contentFolder)
        {
            base.Configure(options, _builder._content);
            _builder.Options = options;
        }

        public override void Load(Game game)
        {
            _builder.Told.Add(Name + ".Load");
            game.Engine.Configuration.Add(_speed);
            GameTestsJson json = new GameTestsJson(game.Rules.CreateJsonOptions());
            game.Definitions.RegisterKind("drink", json.Drink);
        }

        public override void Begin(Game game)
        {
            HasBegun = true;
        }

        public override int Finish(Game game)
        {
            End = game.Entities.Count + " after " + game.Engine.Time.Total.TotalSeconds.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s";
            return Code;
        }
    }
}
