using System;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Kits.Interaction;
using Straylight.Kits.Inventory.Items;

namespace Straylight.Kits.Inventory.Tests;

/// <summary>
/// A playing game with no presentation and the Inventory and Interaction kits: Ada, carrying what the test gives her, and a chest
/// beside her; items are ale (stacks of five), a key, a coat worn as a coat and a lamp oil used up to light the lamp. Data and
/// scenes are files in memory. Disposing it fails the test on any error logged.
/// </summary>
public sealed class InventoryKitTestsBuilder : IDisposable
{
    public const float FrameSeconds = 0.02f;
    public const string Ada = "00000000000000a1";
    public const string Chest = "00000000000000c1";

    public const string Tags = """
        { "tags": [ "Item.Ale", "Item.Key", "Item.Coat", "Item.Oil", "Item.Food.Bread", "Item.Food", "Slot.Coat", "Lamp.Lit", "Interactor.Person", "Interactable.Ale", "Input.Use" ] }
        """;

    private string _ada = "\"inventory\": { }";
    private string _chest = "\"inventory\": { \"money\": 3, \"items\": [ { \"item\": \"Item.Key\" }, { \"item\": \"Item.Ale\", \"count\": 2 } ] }";
    private string _more = string.Empty;
    private Game? _game;

    public InventoryKitTestsBuilder()
    {
        Files.Add("Data/Ale.sldata", "{ \"type\": \"item\", \"id\": \"Item.Ale\", \"name\": { \"key\": \"Item.Ale.Name\", \"text\": \"Ale\" }, \"weight\": 0.5, \"maxStack\": 5, \"value\": 2 }");
        Files.Add("Data/Key.sldata", "{ \"type\": \"item\", \"id\": \"Item.Key\", \"maxStack\": 1, \"questItem\": true }");
        Files.Add("Data/Coat.sldata", "{ \"type\": \"item\", \"id\": \"Item.Coat\", \"weight\": 2, \"slot\": \"Slot.Coat\" }");
        Files.Add("Data/Oil.sldata", "{ \"type\": \"item\", \"id\": \"Item.Oil\", \"consumed\": true, \"useEffects\": [ { \"type\": \"setFact\", \"fact\": \"Lamp.Lit\" } ] }");
        Files.Add("Data/Bread.sldata", "{ \"type\": \"item\", \"id\": \"Item.Food.Bread\", \"category\": \"Item.Food\" }");
        Files.Add("Data/Person.sldata", "{ \"type\": \"interactor\", \"id\": \"Interactor.Person\" }");
    }

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryFileSource SavesFolder { get; } = new MemoryFileSource("saves");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(64, 8192);

    public InventoryKit Kit { get; } = new InventoryKit();

    public InteractionKit Interaction { get; } = new InteractionKit();

    public Game Game
    {
        get
        {
            return _game!;
        }
    }

    public Inventories Inventories
    {
        get
        {
            return Kit.Inventories;
        }
    }

    public InventoryKitTestsBuilder WithAda(string rows)
    {
        _ada = rows;
        return this;
    }

    public InventoryKitTestsBuilder WithChest(string rows)
    {
        _chest = rows;
        return this;
    }

    public InventoryKitTestsBuilder WithData(string path, string json)
    {
        Files.Add("Data/" + path, json);
        return this;
    }

    /// <summary>More entries of the scene, each ending with a comma.</summary>
    public InventoryKitTestsBuilder WithEntries(string entries)
    {
        _more = entries;
        return this;
    }

    public Game Build()
    {
        string scene = "{ \"entities\": [ " + _more
            + "{ \"id\": \"" + Ada + "\", \"name\": \"Ada\", \"transform\": { \"position\": [0, 0, 0] }, " + _ada + " }, "
            + "{ \"id\": \"" + Chest + "\", \"name\": \"Chest\", \"transform\": { \"position\": [0, 0, 1] }, " + _chest + " } ] }";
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
        options.Modules = new GameModule[] { Kit, Interaction };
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

    public ItemDefinition Item(string id)
    {
        ItemDefinition? item = Inventories.FindItem(_game!.Tags.Get(id));
        item.Should().NotBeNull();
        return item!;
    }

    public int Count(string owner, string item)
    {
        return Inventories.Count(Find(owner), Item(item));
    }

    /// <summary>Applies an effect with Ada as instigator and the chest as target.</summary>
    public void Apply(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        Effect effect = _game!.Rules.ReadEffect(document.RootElement.Clone());
        RuleContext context = new RuleContext(Find(Ada), Find(Chest), _game.Facts, _game.EntityTags, _game.Entities);
        effect.Apply(in context);
    }

    /// <summary>Asks a condition with Ada as instigator and the chest as target.</summary>
    public bool Ask(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        Condition condition = _game!.Rules.ReadCondition(document.RootElement.Clone());
        RuleContext context = new RuleContext(Find(Ada), Find(Chest), _game.Facts, _game.EntityTags, _game.Entities);
        return condition.Evaluate(in context);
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
