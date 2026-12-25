using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Props;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Kits.Handling.Tests;

/// <summary>A game with no GPU on a flat floor, one person at its middle looking along +Z, and presets of props about them.</summary>
public sealed class HandsTestsBuilder : IDisposable
{
    public const string PersonId = "00000000000000e1";
    public const string PropId = "00000000000000c1";

    private readonly List<string> _entities = new List<string>();
    private string _person = string.Empty;
    private Game? _game;

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(64, 8192);

    public PropsExtension Extension { get; } = new PropsExtension();

    public HandlingKit Kit { get; } = new HandlingKit();

    public Game Game => _game!;

    public PropTable Props => Extension.Props;

    public Hands Hands => Kit.Hands;

    public Entity Person => Find(PersonId);

    public Entity Prop => Find(PropId);

    public Vector3 Place => _game!.Transforms.GetWorldPosition(Prop);

    /// <summary>In degrees about the vertical.</summary>
    public float Yaw
    {
        get
        {
            Vector3 ahead = Vector3.Transform(Vector3.UnitZ, _game!.Transforms.GetWorldRotation(Prop));
            return MathF.Atan2(ahead.X, ahead.Z) * 180 / MathF.PI;
        }
    }

    /// <summary>The person walks on their own feet, at 1.5 metres a second.</summary>
    public HandsTestsBuilder WithWalker()
    {
        _person = ", \"mover\": { \"speed\": 1.5, \"turnSpeed\": 0 }";
        return this;
    }

    public HandsTestsBuilder WithPreset(string name, Vector3 position, string id = PropId)
    {
        _entities.Add(string.Create(CultureInfo.InvariantCulture, $"{{ \"id\": \"{id}\", \"name\": \"{name}\", \"transform\": {{ \"position\": [{position.X}, {position.Y}, {position.Z}] }}, \"prop\": {{ \"file\": \"Extensions/Props/{name}.slprop\" }} }}"));
        return this;
    }

    public HandsTestsBuilder Build()
    {
        _entities.Add("{ \"id\": \"0000000000000001\", \"name\": \"Floor\", \"transform\": { \"position\": [0, -1, 0] }, \"rigidBody\": { \"shape\": { \"box\": [30, 1, 30] } } }");
        _entities.Add("{ \"id\": \"" + PersonId + "\", \"name\": \"Person\", \"transform\": {}" + _person + " }");
        MemoryFileSource files = new MemoryFileSource("content");
        files.Add("Start.slscene", "{ \"entities\": [ " + string.Join(", ", _entities) + " ] }");
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        options.Engine.Resources.Sources = new IFileSource[] { files, new FolderSource(Path.Combine(AppContext.BaseDirectory, "Content")) };
        options.Presentation = false;
        options.Seed = 3;
        options.Saves = new MemoryFileSource("saves");
        options.Navigation.CellSize = 1;
        options.Navigation.WalkerRadius = 1;
        options.Modules = new GameModule[] { Extension, Kit };
        options.StartScene = "Start.slscene";
        options.StartPlaying = true;
        _game = Game.Create(options);
        return this;
    }

    public void Run(float seconds)
    {
        int frames = (int)MathF.Ceiling(seconds * 60);
        for (int i = 0; i < frames; i++)
        {
            _game!.Engine.Time.Advance(TimeSpan.FromSeconds(1.0 / 60));
            _game.RunFrame();
        }
    }

    /// <summary>Walks the person along at a stroll, keeping where they look.</summary>
    public void Walk(Vector3 way, float seconds)
    {
        int frames = (int)MathF.Ceiling(seconds * 60);
        for (int i = 0; i < frames; i++)
        {
            Vector3 at = _game!.Transforms.GetWorldPosition(Person) + (way / 60);
            _game.Transforms.SetWorld(Person, at, _game.Transforms.GetWorldRotation(Person));
            Run(1f / 60);
        }
    }

    /// <summary>The metres the person gets along in the seconds.</summary>
    public float WalkFor(float seconds)
    {
        Vector3 from = _game!.Transforms.GetWorldPosition(Person);
        _game.Navigation.Movers.Steer(Person, new Vector2(1, 0), false);
        Run(seconds);
        _game.Navigation.Movers.Stop(Person);
        return Vector3.Distance(from, _game.Transforms.GetWorldPosition(Person));
    }

    public void Return()
    {
        _game!.Transforms.SetWorld(Person, Vector3.Zero, Quaternion.Identity);
        Run(0.1f);
    }

    public bool Ask(string condition, Entity target)
    {
        List<string> problems = new List<string>();
        using JsonDocument document = JsonDocument.Parse("{ \"conditions\": [" + condition + "] }");
        FieldReader fields = FieldReader.ForFile(document.RootElement, "Test", problems);
        ConditionSet asked = fields.Conditions("conditions"u8, _game!.Rules, out _);
        problems.Should().BeEmpty();
        return asked.Evaluate(new RuleContext(Person, target, _game.Facts, _game.EntityTags, _game.Entities));
    }

    public void Do(string effects, Entity target)
    {
        List<string> problems = new List<string>();
        using JsonDocument document = JsonDocument.Parse("{ \"effects\": " + effects + " }");
        FieldReader fields = FieldReader.ForFile(document.RootElement, "Test", problems);
        EffectList list = fields.Effects("effects"u8, _game!.Rules, out _);
        problems.Should().BeEmpty();
        list.Apply(new RuleContext(Person, target, _game.Facts, _game.EntityTags, _game.Entities));
    }

    public void Save()
    {
        _game!.Saves.Write("Quick", SaveKindType.Quick);
        Run(0.02f);
    }

    public void LoadSaved()
    {
        string problem;
        _game!.Saves.Load("Quick", out problem).Should().BeTrue(problem);
        Run(0.02f);
    }

    public Entity Find(string id)
    {
        return _game!.Names.Find(EntityId.Parse(id));
    }

    public void Dispose()
    {
        _game?.Dispose();
        for (int i = 0; i < Output.Count; i++)
        {
            if (Output.GetLevel(i) >= LogLevel.Warning)
            {
                Assert.Fail("Something was told: " + new string(Output.GetText(i)));
            }
        }
    }
}
