using System;
using System.Numerics;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Kits.Map.Tests;

/// <summary>
/// A playing game with no presentation and the Map kit: Ada, the navigator, in the middle of a town of a hundred metres; the inn
/// twenty metres north, known from the start; a well ten metres east, found by coming within five; a cellar map over the middle,
/// used once the fact <c>Map.Cellar</c> is set. Data and scenes are files in memory. Disposing it fails the test on any error logged.
/// </summary>
public sealed class MapKitTestsBuilder : IDisposable
{
    public const float FrameSeconds = 0.02f;
    public const string Ada = "00000000000000a1";
    public const string Inn = "00000000000000b1";
    public const string Well = "00000000000000b2";

    public const string Tags = """
        { "tags": [ "Map.Town", "Map.Cellar", "Marker.Inn", "Marker.Well", "Found.Well", "Quest.Started" ] }
        """;

    private string _more = string.Empty;
    private Game? _game;

    public MapKitTestsBuilder()
    {
        Files.Add("Data/Town.sldata", "{ \"type\": \"map\", \"id\": \"Map.Town\", \"layers\": [ { \"name\": \"Streets\", \"image\": \"Maps/Town.png\", \"bounds\": [-50, -50, 50, 50] } ] }");
        Files.Add("Data/Cellar.sldata", "{ \"type\": \"map\", \"id\": \"Map.Cellar\", \"priority\": 1, \"availableWhen\": [ { \"type\": \"fact\", \"fact\": \"Map.Cellar\" } ], \"layers\": [ { \"name\": \"Cellar\", \"bounds\": [-5, -5, 5, 5], \"limitHeight\": true, \"minHeight\": -1, \"maxHeight\": 1 } ] }");
        Files.Add("Data/Inn.sldata", "{ \"type\": \"marker\", \"id\": \"Marker.Inn\", \"name\": { \"key\": \"Marker.Inn.Name\", \"text\": \"Inn\" }, \"icon\": \"Icons/Inn.png\" }");
        Files.Add("Data/Well.sldata", "{ \"type\": \"marker\", \"id\": \"Marker.Well\", \"discover\": true, \"discoverRadius\": 5, \"compassRange\": 30 }");
    }

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryFileSource SavesFolder { get; } = new MemoryFileSource("saves");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(64, 8192);

    public MapKit Kit { get; } = new MapKit();

    public Game Game
    {
        get
        {
            return _game!;
        }
    }

    public Maps Maps
    {
        get
        {
            return Kit.Maps;
        }
    }

    public MapKitTestsBuilder WithData(string path, string json)
    {
        Files.Add("Data/" + path, json);
        return this;
    }

    public MapKitTestsBuilder WithEntries(string entries)
    {
        _more = entries;
        return this;
    }

    public Game Build()
    {
        string scene = "{ \"entities\": [ " + _more
            + "{ \"id\": \"" + Ada + "\", \"name\": \"Ada\", \"transform\": { \"position\": [0, 0, 0] }, \"mapNavigator\": { } }, "
            + "{ \"id\": \"" + Inn + "\", \"name\": \"Inn\", \"transform\": { \"position\": [0, 0, -20] }, \"mapMarker\": { \"definition\": \"Marker.Inn\", \"label\": { \"key\": \"Inn.Lantern\", \"text\": \"The Lantern\" } } }, "
            + "{ \"id\": \"" + Well + "\", \"name\": \"Well\", \"transform\": { \"position\": [10, 0, 0] }, \"mapMarker\": { \"definition\": \"Marker.Well\", \"discoveredFact\": \"Found.Well\" } } ] }";
        Files.Add("Start.slscene", scene);
        Files.Add("Tags.sltags", Tags);
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        options.Engine.Resources.Sources = new IFileSource[] { Files };
        options.Presentation = false;
        options.Interface = false;
        options.TagsFile = "Tags.sltags";
        options.DataFolder = "Data";
        options.Saves = SavesFolder;
        options.Seed = 3;
        options.Modules = new GameModule[] { Kit };
        options.StartScene = "Start.slscene";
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

    public Entity Find(string id)
    {
        Entity found = _game!.Names.Find(EntityId.Parse(id));
        found.IsNone.Should().BeFalse("the entity " + id + " is loaded");
        return found;
    }

    public void Move(string id, Vector3 position)
    {
        Entity entity = Find(id);
        Transform place = _game!.Transforms.GetLocal(entity);
        place.Position = position;
        _game.Transforms.SetLocal(entity, in place);
    }

    public void SetFact(string name)
    {
        _game!.Facts.Set(_game.Tags.Get(name), FactValue.From(true));
    }

    public bool Check(string condition)
    {
        using JsonDocument document = JsonDocument.Parse(condition);
        Condition read = _game!.Rules.ReadCondition(document.RootElement);
        RuleContext context = _game.Flow.CreateContext(Entity.None, Entity.None);
        return read.Evaluate(in context);
    }

    public void Apply(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        Effect effect = _game!.Rules.ReadEffect(document.RootElement.Clone());
        RuleContext context = new RuleContext(Find(Ada), Entity.None, _game.Facts, _game.EntityTags, _game.Entities);
        effect.Apply(in context);
    }

    public void Save()
    {
        _game!.Saves.Write("Quick", SaveKindType.Quick);
        Run();
    }

    public void Load()
    {
        string problem;
        _game!.Saves.Load("Quick", out problem).Should().BeTrue(problem);
        Run();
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
                string text = new string(Output.GetText(i));
                Assert.Fail("An error was logged: " + text);
            }
        }
    }
}
