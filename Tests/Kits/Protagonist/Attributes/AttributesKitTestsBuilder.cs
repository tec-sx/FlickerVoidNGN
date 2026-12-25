using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Kits.Attributes.Modifiers;
using Straylight.Kits.Attributes.Numbers;
using Straylight.Kits.Attributes.Rolls;
using Straylight.Kits.Inventory;

namespace Straylight.Kits.Attributes.Tests;

/// <summary>
/// A playing game with no presentation and the Inventory and Attributes kits: Fox, a kept person, and a door with a lock. Fox has
/// Perception 4, Stealth 2, Charisma 5, Strength 3 and drinks: from 25 of Intoxication he is drunk. Raven is kept and in no scene.
/// Disposing it fails the test on any error logged.
/// </summary>
public sealed class AttributesKitTestsBuilder : IDisposable
{
    public const string Fox = "00000000000000a1";
    public const string Door = "00000000000000d1";

    private const string Tags = """
        { "tags": [ "Skill.Perception", "Skill.Stealth", "Skill.Charisma", "Skill.Strength", "Body.Health", "Body.MostHealth", "Body.Intoxication", "Body.Carry",
          "Perk.Points", "Lock.Difficulty", "Person.Fox", "Person.Raven", "Person.Guard", "Person.Hit", "Person.Hit.Hard", "Status.Drunk", "Status.Bold", "Place.Tavern", "Modifier.Drunk",
          "Modifier.Coat", "Modifier.Bold", "Modifier.Blessed", "Modifier.Test", "Modifier.Other", "Perk.Steady", "Ability.Lockpick", "Item.Coat", "Item.Ring", "Slot.Coat",
          "Drink", "Check.Lock", "Check.Other", "Lock.Picked", "Lock.Jammed", "Attribute.Skill" ] }
        """;

    private string _fox = "\"attributes\": { \"sheet\": \"Person.Fox\" }, \"inventory\": { \"items\": [ { \"item\": \"Item.Coat\" } ] }";
    private string _door = "\"attributes\": { \"values\": [ { \"attribute\": \"Lock.Difficulty\", \"value\": 5 } ] }";
    private string _more = string.Empty;
    private ulong _seed = 3;
    private Game? _game;

    public AttributesKitTestsBuilder()
    {
        WithAttribute("Skill.Perception", "Perception", "\"most\": 10, \"category\": \"Attribute.Skill\"");
        WithAttribute("Skill.Stealth", "Stealth", "\"most\": 10");
        WithAttribute("Skill.Charisma", "Charisma", "\"most\": 10");
        WithAttribute("Skill.Strength", "Strength", "\"most\": 10, \"start\": 1");
        WithAttribute("Body.MostHealth", "Most health", "\"most\": 200, \"start\": 100");
        WithAttribute("Body.Health", "Health", "\"start\": 80, \"mostFrom\": \"Body.MostHealth\"");
        WithAttribute("Body.Intoxication", "Intoxication", "\"lessIsBetter\": true");
        WithAttribute("Body.Carry", "Carry weight", "\"most\": 500, \"rounding\": \"down\", \"offset\": 25, \"from\": [ { \"attribute\": \"Skill.Strength\", \"times\": 25 } ]");
        WithAttribute("Perk.Points", "Points", "\"start\": 1");
        WithAttribute("Lock.Difficulty", "Lock", "\"most\": 50");
        WithModifier("Modifier.Drunk", "\"standing\": true, \"while\": [ { \"type\": \"attribute\", \"attribute\": \"Body.Intoxication\", \"value\": 25 } ], \"group\": \"Drink\", \"tags\": [ \"Status.Drunk\" ], "
            + "\"lines\": [ { \"attribute\": \"Skill.Perception\", \"value\": -2 }, { \"attribute\": \"Skill.Charisma\", \"value\": 1, \"while\": [ { \"type\": \"fact\", \"fact\": \"Place.Tavern\" } ] } ]");
        WithModifier("Modifier.Coat", "\"standing\": true, \"source\": \"Item.Coat\", \"while\": [ { \"type\": \"wearing\", \"item\": \"Item.Coat\" } ], \"lines\": [ { \"attribute\": \"Skill.Charisma\", \"value\": 1 } ]");
        WithModifier("Perk.Steady", "\"requires\": { \"conditions\": [ { \"type\": \"attribute\", \"attribute\": \"Skill.Perception\", \"base\": true, \"value\": 4 } ] }, \"grants\": [ \"Ability.Lockpick\" ], "
            + "\"lines\": [ { \"attribute\": \"Perk.Points\", \"value\": -1 } ]");
        Files.Add("Data/Coat.sldata", "{ \"type\": \"item\", \"id\": \"Item.Coat\", \"name\": { \"key\": \"Coat\", \"text\": \"Coat\" }, \"slot\": \"Slot.Coat\" }");
        Files.Add("Data/Fox.sldata", "{ \"type\": \"sheet\", \"id\": \"Person.Fox\", \"kept\": true, \"values\": [ { \"attribute\": \"Skill.Perception\", \"value\": 4 }, { \"attribute\": \"Skill.Stealth\", \"value\": 2 }, "
            + "{ \"attribute\": \"Skill.Charisma\", \"value\": 5 }, { \"attribute\": \"Skill.Strength\", \"value\": 3 } ] }");
        Files.Add("Data/Raven.sldata", "{ \"type\": \"sheet\", \"id\": \"Person.Raven\", \"kept\": true, \"values\": [ { \"attribute\": \"Skill.Perception\", \"value\": 8 } ] }");
    }

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryFileSource SavesFolder { get; private set; } = new MemoryFileSource("saves");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(256, 32768);

    public AttributesKit Kit { get; } = new AttributesKit();

    public InventoryKit Inventory { get; } = new InventoryKit();

    public Game Game
    {
        get
        {
            return _game!;
        }
    }

    public Sheets Sheets
    {
        get
        {
            return Kit.Sheets;
        }
    }

    public Checks Checks
    {
        get
        {
            return Kit.Checks;
        }
    }

    /// <summary>Fox's sheet.</summary>
    public Sheet Sheet
    {
        get
        {
            Sheet? sheet = Sheets.Find(_game!.Tags.Get("Person.Fox"));
            sheet.Should().NotBeNull();
            return sheet!;
        }
    }

    /// <summary>Fox at the door.</summary>
    public RuleContext Context
    {
        get
        {
            return new RuleContext(Find(Fox), Find(Door), _game!.Facts, _game.EntityTags, _game.Entities);
        }
    }

    public AttributesKitTestsBuilder WithAttribute(string id, string name, string fields)
    {
        Files.Add("Data/" + id + ".sldata", "{ \"type\": \"attribute\", \"id\": \"" + id + "\", \"name\": { \"key\": \"" + id + "\", \"text\": \"" + name + "\" }, " + fields + " }");
        return this;
    }

    public AttributesKitTestsBuilder WithModifier(string id, string fields)
    {
        Files.Add("Data/" + id + ".sldata", "{ \"type\": \"modifier\", \"id\": \"" + id + "\", \"name\": { \"key\": \"" + id + "\", \"text\": \"" + id + "\" }, " + fields + " }");
        return this;
    }

    public AttributesKitTestsBuilder WithCheck(string id, string fields)
    {
        Files.Add("Data/" + id + ".sldata", "{ \"type\": \"check\", \"id\": \"" + id + "\", \"name\": { \"key\": \"" + id + "\", \"text\": \"" + id + "\" }, " + fields + " }");
        return this;
    }

    public AttributesKitTestsBuilder WithData(string path, string json)
    {
        Files.Add("Data/" + path, json);
        return this;
    }

    public AttributesKitTestsBuilder WithFox(string rows)
    {
        _fox = rows;
        return this;
    }

    public AttributesKitTestsBuilder WithDoor(string rows)
    {
        _door = rows;
        return this;
    }

    /// <summary>More entries of the scene, each starting with a comma.</summary>
    public AttributesKitTestsBuilder WithEntries(string entries)
    {
        _more = entries;
        return this;
    }

    public AttributesKitTestsBuilder WithSeed(ulong seed)
    {
        _seed = seed;
        return this;
    }

    public AttributesKitTestsBuilder WithSaves(MemoryFileSource saves)
    {
        SavesFolder = saves;
        return this;
    }

    public Game Build()
    {
        Files.Add("Start.slscene", "{ \"entities\": [ { \"id\": \"" + Fox + "\", \"name\": \"Fox\", \"transform\": { }, \"player\": { }, " + _fox + " }, { \"id\": \"" + Door + "\", \"name\": \"Door\", \"transform\": { }, " + _door + " }" + _more + " ] }");
        Files.Add("Cellar.slscene", "{ \"entities\": [ { \"id\": \"00000000000000c9\", \"name\": \"Barrel\", \"transform\": { } } ] }");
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
        options.Seed = _seed;
        options.Modules = new GameModule[] { Inventory, Kit };
        options.StartScene = "Start.slscene";
        _game = Game.Create(options);
        Run();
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
        Entity found = _game!.Names.Find(EntityId.Parse(id));
        found.IsNone.Should().BeFalse("the entity " + id + " is loaded");
        return found;
    }

    public Tag Tag(string name)
    {
        return _game!.Tags.Get(name);
    }

    public AttributeDefinition Attribute(string id)
    {
        return _game!.Definitions.Get<AttributeDefinition>(Tag(id));
    }

    public ModifierDefinition Modifier(string id)
    {
        return _game!.Definitions.Get<ModifierDefinition>(Tag(id));
    }

    public CheckDefinition Check(string id)
    {
        return _game!.Definitions.Get<CheckDefinition>(Tag(id));
    }

    /// <summary>Fox's value of the attribute.</summary>
    public float Get(string attribute)
    {
        return Sheet.Get(Attribute(attribute));
    }

    public void Apply(string modifier, string source = "", int level = 0)
    {
        Tag from = default;
        if (source.Length > 0)
        {
            from = Tag(source);
        }

        Sheets.Apply(Sheet, Modifier(modifier), from, level).Should().BeTrue();
    }

    public List<BreakdownLine> Explain(string attribute)
    {
        List<BreakdownLine> lines = new List<BreakdownLine>();
        Sheet.Explain(Attribute(attribute), lines);
        return lines;
    }

    /// <summary>Applies an effect with Fox as instigator and the door as target.</summary>
    public void Do(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        Effect effect = _game!.Rules.ReadEffect(document.RootElement.Clone());
        RuleContext context = Context;
        effect.Apply(in context);
    }

    /// <summary>Asks a condition with Fox as instigator and the door as target.</summary>
    public bool Ask(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        Condition condition = _game!.Rules.ReadCondition(document.RootElement.Clone());
        RuleContext context = Context;
        return condition.Evaluate(in context);
    }

    public CheckResult Roll(string check)
    {
        RuleContext context = Context;
        return Checks.Roll(Check(check), in context);
    }

    public void Save(string slot = "Quick")
    {
        _game!.Saves.Write(slot, SaveKindType.Quick);
        Run();
    }

    public void Load(string slot = "Quick")
    {
        string problem;
        _game!.Saves.Load(slot, out problem).Should().BeTrue(problem);
        Run();
    }

    /// <summary>What was told since the game was made, warnings and errors, a line each.</summary>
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

        _game.Dispose();
        for (int i = 0; i < Output.Count; i++)
        {
            if (Output.GetLevel(i) >= LogLevel.Error)
            {
                Assert.Fail("An error was logged: " + new string(Output.GetText(i)));
            }
        }
    }
}
