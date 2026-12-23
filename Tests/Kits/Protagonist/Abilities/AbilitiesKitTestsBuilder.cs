using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Input;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework;
using Straylight.Framework.Animation.Skeletons;
using Straylight.Framework.Animation.Tests.Frames;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Framework.Texts;
using Straylight.Kits.Attributes;
using Straylight.Kits.Attributes.Modifiers;
using Straylight.Kits.Attributes.Numbers;

namespace Straylight.Kits.Abilities.Tests;

/// <summary>
/// A playing game with no window and the Attributes and Abilities kits: Fox, a kept person with 10 of Breath, whose perk
/// Perk.Trick (two levels) grants Ability.Trick, and a door two metres in front of him. Fox's animator has a setup with the timeline
/// Fox.Bow, half a second long, with a Use event at its middle. Disposing it fails the test on any error logged.
/// </summary>
public sealed class AbilitiesKitTestsBuilder : IDisposable
{
    public const string Fox = "00000000000000a1";
    public const string Door = "00000000000000d1";

    private const string Tags = """
        { "tags": [ "Body.Breath", "Person.Fox", "Person.Hit", "Person.Hit.Hard", "Perk.Trick", "Ability.Trick", "Ability.Other", "Ability.Kind.Hands", "Ability.Kind.Feet",
          "Status.Busy", "Trick.Done", "Trick.Failed", "Trick.Ended", "Trick.Cut", "Trick.Check", "Other.Done", "Input.Trick", "Input.Context.World", "Ready" ] }
        """;

    private const string Controls = """
        { "actions": [ { "id": "Input.Trick", "bindings": [ { "key": "E" } ] } ],
          "contexts": [ { "id": "Input.Context.World", "actions": [ "Input.Trick" ] } ], "world": "Input.Context.World" }
        """;

    private const string Counted = """
        "effects": [ { "type": "addFact", "fact": "Trick.Done" } ], "failedEffects": [ { "type": "addFact", "fact": "Trick.Failed" } ],
        "endEffects": [ { "type": "addFact", "fact": "Trick.Ended" } ], "cancelEffects": [ { "type": "addFact", "fact": "Trick.Cut" } ]
        """;

    private string _entries = string.Empty;
    private Game? _game;

    public AbilitiesKitTestsBuilder()
    {
        WithAbility("Ability.Trick", "\"timeline\": \"\"");
        WithAbility("Ability.Other", "\"tags\": [ \"Ability.Kind.Feet\" ]");
        Files.Add("Data/Breath.sldata", "{ \"type\": \"attribute\", \"id\": \"Body.Breath\", \"start\": 10, \"most\": 20, \"name\": { \"key\": \"Breath\", \"text\": \"Breath\" } }");
        Files.Add("Data/PerkTrick.sldata", "{ \"type\": \"modifier\", \"id\": \"Perk.Trick\", \"levels\": 2, \"grants\": [ \"Ability.Trick\", \"Ability.Other\" ] }");
        Files.Add("Data/Fox.sldata", "{ \"type\": \"sheet\", \"id\": \"Person.Fox\", \"kept\": true, \"modifiers\": [ \"Perk.Trick\" ] }");
        using MemoryStream rig = new MemoryStream();
        RigFile.Write(AnimationManagerTestsBuilder.BodyRig(), rig);
        Files.Add(Rig.GetPath(AnimationManagerTestsBuilder.Body), rig.ToArray());
        Files.Add(AnimationManagerTestsBuilder.BodySkeleton, AnimationManagerTestsBuilder.BodySkeletonJson());
        WithBow("{ \"name\": \"Use\", \"time\": 0.25 }, ");
    }

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryFileSource SavesFolder { get; } = new MemoryFileSource("saves");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(256, 32768);

    public AttributesKit Attributes { get; } = new AttributesKit();

    public AbilitiesKit Kit { get; } = new AbilitiesKit();

    public Game Game
    {
        get
        {
            return _game!;
        }
    }

    public AbilityManager Abilities
    {
        get
        {
            return Kit.Abilities;
        }
    }

    public Sheet Sheet
    {
        get
        {
            return Attributes.Sheets.Find(Tag("Person.Fox"))!;
        }
    }

    /// <summary>An ability whose effects count in the facts Trick.Done, Trick.Failed, Trick.Ended and Trick.Cut.</summary>
    public AbilitiesKitTestsBuilder WithAbility(string id, string fields)
    {
        string effects = Counted;
        if (id == "Ability.Other")
        {
            effects = "\"effects\": [ { \"type\": \"addFact\", \"fact\": \"Other.Done\" } ]";
        }

        Files.Add("Data/" + id + ".sldata", "{ \"type\": \"ability\", \"id\": \"" + id + "\", \"name\": { \"key\": \"" + id + "\", \"text\": \"" + id + "\" }, " + fields + ", " + effects + " }");
        return this;
    }

    /// <summary>Fox's timeline with the events, each followed by a comma, and one at its end.</summary>
    public AbilitiesKitTestsBuilder WithBow(string events)
    {
        Files.Add("Fox.slanim", "{ \"skeleton\": \"Body.slskeleton\", \"scopes\": [ \"FullBody\" ], \"nodes\": [ { \"type\": \"scope\", \"id\": \"body\", \"scope\": \"FullBody\" }, { \"type\": \"output\", \"id\": \"output\" } ], "
            + "\"links\": [ { \"from\": \"body\", \"to\": \"output\", \"input\": \"Pose\" } ], \"timelines\": { \"Fox.Bow\": { \"bindings\": [ { \"name\": \"Fox\", \"source\": \"player\" } ], "
            + "\"lanes\": [ { \"binding\": \"Fox\", \"kind\": \"events\", \"events\": [ " + events + "{ \"name\": \"Up\", \"time\": 0.5 } ] } ] } } }");
        return this;
    }

    public AbilitiesKitTestsBuilder WithFile(string path, string text)
    {
        Files.Add(path, text);
        return this;
    }

    public AbilitiesKitTestsBuilder WithEntries(string entries)
    {
        _entries = entries;
        return this;
    }

    public Game Build()
    {
        Files.Add("Start.slscene", "{ \"entities\": [ { \"id\": \"" + Fox + "\", \"name\": \"Fox\", \"transform\": { }, \"player\": { }, \"attributes\": { \"sheet\": \"Person.Fox\" }, \"animator\": { \"model\": \"Body.glb\", \"skeleton\": \"Body.slskeleton\", \"setup\": \"Fox.slanim\" } }, "
            + "{ \"id\": \"" + Door + "\", \"name\": \"Door\", \"transform\": { \"position\": [0, 0, 2] } }" + _entries + " ] }");
        Files.Add("Tags.sltags", Tags);
        Files.Add("Controls.slinput", Controls);
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Input = true;
        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        options.Engine.Resources.Sources = new IFileSource[] { Files };
        options.InputMap = "Controls.slinput";
        options.TagsFile = "Tags.sltags";
        options.DataFolder = "Data";
        options.Saves = SavesFolder;
        options.Seed = 3;
        options.Modules = new GameModule[] { Attributes, Kit };
        options.StartScene = "Start.slscene";
        _game = Game.Create(options);
        Run(3);
        return _game;
    }

    public void Run(int frames = 1)
    {
        for (int i = 0; i < frames; i++)
        {
            _game!.Engine.Time.Advance(TimeSpan.FromSeconds(0.02));
            _game.RunFrame();
        }
    }

    public Entity Find(string id)
    {
        return _game!.Names.Find(EntityId.Parse(id));
    }

    public Tag Tag(string name)
    {
        return _game!.Tags.Get(name);
    }

    public AbilityDefinition Ability(string id = "Ability.Trick")
    {
        return _game!.Definitions.Get<AbilityDefinition>(Tag(id));
    }

    /// <summary>Fox uses the ability on the door.</summary>
    public bool Use(string id = "Ability.Trick")
    {
        return Abilities.Use(Find(Fox), Ability(id), Find(Door));
    }

    /// <summary>What the ability needs before Fox can use it on the door; "yes" when he can.</summary>
    public string Needs(string id = "Ability.Trick")
    {
        LocalizedText needs;
        if (Abilities.CanUse(Find(Fox), Ability(id), Find(Door), out needs))
        {
            return "yes";
        }

        return needs.Text ?? string.Empty;
    }

    public bool IsRunning(string id = "Ability.Trick")
    {
        return Abilities.IsRunning(Find(Fox), Ability(id));
    }

    public float Breath()
    {
        return Sheet.Get(_game!.Definitions.Get<AttributeDefinition>(Tag("Body.Breath")));
    }

    /// <summary>The facts Trick.Done, Failed, Ended and Cut, as "1 0 1 0".</summary>
    public string Counts()
    {
        return Fact("Trick.Done") + " " + Fact("Trick.Failed") + " " + Fact("Trick.Ended") + " " + Fact("Trick.Cut");
    }

    public int Fact(string name)
    {
        return _game!.Facts.GetInt(Tag(name));
    }

    public void SetPerk(int level)
    {
        ModifierDefinition perk = _game!.Definitions.Get<ModifierDefinition>(Tag("Perk.Trick"));
        Attributes.Sheets.Remove(Sheet, perk, default);
        if (level > 0)
        {
            Attributes.Sheets.Apply(Sheet, perk, default, level);
        }
    }

    public void Tell(string personEvent)
    {
        Attributes.Sheets.Tell(Sheet, Tag(personEvent));
    }

    public void Hold(bool down)
    {
        if (down)
        {
            _game!.Engine.Input!.Events.Add(InputEvent.KeyDown(Key.E));
        }
        else
        {
            _game!.Engine.Input!.Events.Add(InputEvent.KeyUp(Key.E));
        }

        Run();
    }

    public void Do(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        Effect effect = _game!.Rules.ReadEffect(document.RootElement.Clone());
        RuleContext context = new RuleContext(Find(Fox), Find(Door), _game.Facts, _game.EntityTags, _game.Entities);
        effect.Apply(in context);
    }

    public bool Ask(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        Condition condition = _game!.Rules.ReadCondition(document.RootElement.Clone());
        RuleContext context = new RuleContext(Find(Fox), Find(Door), _game.Facts, _game.EntityTags, _game.Entities);
        return condition.Evaluate(in context);
    }

    public string Told()
    {
        _game!.Engine.Log.Flush();
        string told = string.Empty;
        for (int i = 0; i < Output.Count; i++)
        {
            if (Output.GetLevel(i) >= LogLevel.Warning)
            {
                told += new string(Output.GetText(i)) + "\n";
            }
        }

        return told;
    }

    public void Dispose()
    {
        if (_game is null)
        {
            return;
        }

        string told = Told();
        _game.Dispose();
        for (int i = 0; i < Output.Count; i++)
        {
            if (Output.GetLevel(i) >= LogLevel.Error)
            {
                Assert.Fail("An error was logged: " + told);
            }
        }
    }
}
