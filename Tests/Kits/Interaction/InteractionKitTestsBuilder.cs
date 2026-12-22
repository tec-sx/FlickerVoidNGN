using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Managers.Sound;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Physics.Bodies;
using Straylight.Framework.Gameplay.Physics.Shapes;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Kits.Interaction.Tests;

/// <summary>
/// A playing game with no presentation and the Interaction kit, run in frames of a fiftieth of a second: by default Ada, an
/// interactor looking for the nearest thing, at the middle facing +Z, and a bell a metre in front whose one offer rings it. Data
/// and scenes are files in memory. Disposing it fails the test on any error logged.
/// </summary>
public sealed class InteractionKitTestsBuilder : IDisposable
{
    public const float FrameSeconds = 0.02f;
    public const string Ada = "00000000000000a1";
    public const string Bell = "00000000000000b1";

    public const string Tags = """
        { "tags": [ "Interactable.Bell", "Input.Use", "Input.Kick", "Bell.Rung", "Bell.Kicked", "Door.Open", "Lamp.Lit", "Quest.Started", "Role.Keeper", "Interactor.Person", "Interactor.Dog",
          "Interaction.Action.Ring", "Interaction.Action.Kick", "Interaction.Action.Open", "Interaction.Action.Unlock", "Interaction.Action.Switch" ] }
        """;

    public const string PersonData = """
        { "type": "interactor", "id": "Interactor.Person", "kind": "Interactor.Person", "grantedTags": [ "Role.Keeper" ], "reach": 1.5, "range": 4, "angle": 60 }
        """;

    public const string BellData = """
        { "type": "interactable", "id": "Interactable.Bell", "offers": [
          { "action": "Interaction.Action.Ring", "display": { "key": "Bell.Ring", "text": "Ring" }, "effects": [ { "type": "addFact", "fact": "Bell.Rung" } ] } ] }
        """;

    private string _ada = "\"interactor\": { \"definition\": \"Interactor.Person\" }";
    private string _bell = "\"interactable\": { \"definition\": \"Interactable.Bell\" }";
    private Vector3 _bellPlace = new Vector3(0, 0, 1);
    private string _more = string.Empty;
    private readonly List<InteractionEvent> _seen = new List<InteractionEvent>();
    private bool _sound;
    private Game? _game;

    public InteractionKitTestsBuilder()
    {
        Files.Add("Data/Person.sldata", PersonData);
        Files.Add("Data/Bell.sldata", BellData);
    }

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryFileSource SavesFolder { get; } = new MemoryFileSource("saves");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(64, 8192);

    public InteractionKit Kit { get; } = new InteractionKit();

    public Game Game
    {
        get
        {
            return _game!;
        }
    }

    public Interactions Interactions
    {
        get
        {
            return Kit.Interactions;
        }
    }

    /// <summary>A game that is heard, through no device.</summary>
    public InteractionKitTestsBuilder WithSound()
    {
        _sound = true;
        return this;
    }

    public InteractionKitTestsBuilder WithData(string path, string json)
    {
        Files.Add("Data/" + path, json);
        return this;
    }

    public InteractionKitTestsBuilder WithBellData(string json)
    {
        Files.Add("Data/Bell.sldata", json);
        return this;
    }

    /// <summary>Ada's interactor row, as the scene writes it.</summary>
    public InteractionKitTestsBuilder WithAda(string row)
    {
        _ada = row;
        return this;
    }

    /// <summary>The bell's rows past its place, as the scene writes them.</summary>
    public InteractionKitTestsBuilder WithBell(string rows)
    {
        _bell = rows;
        return this;
    }

    public InteractionKitTestsBuilder WithBellAt(Vector3 place)
    {
        _bellPlace = place;
        return this;
    }

    /// <summary>More entries of the scene, each ending with a comma.</summary>
    public InteractionKitTestsBuilder WithEntries(string entries)
    {
        _more = entries;
        return this;
    }

    public Game Build()
    {
        string bell = "[" + Number(_bellPlace.X) + ", " + Number(_bellPlace.Y) + ", " + Number(_bellPlace.Z) + "]";
        string scene = "{ \"entities\": [ " + _more
            + "{ \"id\": \"" + Ada + "\", \"name\": \"Ada\", \"transform\": { \"position\": [0, 0, 0] }, " + _ada + " }, "
            + "{ \"id\": \"" + Bell + "\", \"name\": \"Bell\", \"transform\": { \"position\": " + bell + " }, " + _bell + " } ] }";
        Files.Add("Start.slscene", scene);
        Files.Add("Tags.sltags", Tags);
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        options.Engine.Resources.Sources = new IFileSource[] { Files };
        options.Presentation = _sound;
        if (_sound)
        {
            options.Engine.Sound = new SoundOptions();
        }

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

    private static string Number(float value)
    {
        return value.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>Frames of a fiftieth of a second for the seconds given.</summary>
    public void Run(float seconds = FrameSeconds)
    {
        int frames = (int)MathF.Ceiling((seconds / FrameSeconds) - 0.001f);
        for (int i = 0; i < frames; i++)
        {
            _game!.Engine.Time.Advance(TimeSpan.FromSeconds(FrameSeconds));
            _game.RunFrame();
            ReadOnlySpan<InteractionEvent> events = Interactions.Events.AsSpan();
            for (int e = 0; e < events.Length; e++)
            {
                _seen.Add(events[e]);
            }
        }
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

    public int Fact(string name)
    {
        return _game!.Facts.GetInt(Tag(name));
    }

    public void Move(string id, Vector3 position)
    {
        Entity entity = Find(id);
        Transform place = _game!.Transforms.GetLocal(entity);
        place.Position = position;
        _game.Transforms.SetLocal(entity, in place);
    }

    /// <summary>Ada pressed the input for one frame and let it go at the next.</summary>
    public bool Tap(string input = "Input.Use")
    {
        bool taken = Interactions.Press(Find(Ada), Tag(input));
        Run();
        Interactions.Release(Find(Ada), Tag(input));
        return taken;
    }

    public void AddWall(Vector3 position, Vector3 halfSize)
    {
        Entity wall = _game!.Entities.Create();
        Transform place = Transform.Identity;
        place.Position = position;
        _game.Transforms.Add(wall, in place, Entity.None);
        ShapeHandle shape = _game.Physics.Shapes.AddBox(halfSize);
        BodyDescription description = BodyDescription.Of(BodyKindType.Static, shape);
        _game.Physics.AddBody(wall, description);
    }

    /// <summary>Every event of the kind told since the game was built.</summary>
    public int Count(InteractionEventType type)
    {
        Span<InteractionEvent> events = CollectionsMarshal.AsSpan(_seen);
        int count = 0;
        for (int i = 0; i < events.Length; i++)
        {
            if (events[i].Type == type)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>How the last interaction told since the game was built ended.</summary>
    public InteractionEndType LastEnd()
    {
        Span<InteractionEvent> events = CollectionsMarshal.AsSpan(_seen);
        for (int i = events.Length - 1; i >= 0; i--)
        {
            if (events[i].Type == InteractionEventType.Ended)
            {
                return events[i].End;
            }
        }

        return InteractionEndType.None;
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

    /// <summary>Whether the condition holds with the entity as its target.</summary>
    public bool Ask(string json, Entity target)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        Condition condition = _game!.Rules.ReadCondition(document.RootElement);
        RuleContext context = _game.Flow.CreateContext(Entity.None, target);
        return condition.Evaluate(in context);
    }

    public void Apply(string json, Entity target)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        Effect effect = _game!.Rules.ReadEffect(document.RootElement);
        RuleContext context = _game.Flow.CreateContext(Entity.None, target);
        effect.Apply(in context);
    }

    public string Write(Entity entity, string kind)
    {
        ComponentKind? found = _game!.Components.Find(kind);
        found.Should().NotBeNull();
        using MemoryStream stream = new MemoryStream();
        using (Utf8JsonWriter writer = new Utf8JsonWriter(stream))
        {
            found!.Write(entity, writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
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
