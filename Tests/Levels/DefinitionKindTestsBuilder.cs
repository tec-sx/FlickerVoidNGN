using Microsoft.Extensions.Logging;
using Straylight.Engine.Input;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Tests.Sweeps;
using Straylight.Kits.Abilities;
using Straylight.Kits.Attributes;
using Straylight.Kits.Attributes.Rolls;
using Straylight.Kits.Dialogue;
using Straylight.Kits.Interaction;
using Straylight.Kits.Inventory;
using Straylight.Kits.Inventory.Items;
using Straylight.Kits.Map;
using Straylight.Kits.Story;

namespace Straylight.Levels.Tests;

/// <summary>
/// A headless playing game of the gameplay kits whose data has one file of every kind they declare, each with every field it has, and
/// a scene that uses them all: Ada, who interacts, carries things and finds her way, stands in front of a bell that talks and is marked.
/// </summary>
public sealed class DefinitionKindTestsBuilder
{
    private const string Tags = """
        { "tags": [ "Item.Ale", "Item.Drink", "Slot.Hand", "Thing.Bell", "Interactable.Bell", "Interactor.Ada", "Interactor.Person", "Role.Keeper", "Action.Ring", "Action.Kick",
          "Input.Use", "Bell.Rung", "Map.Town", "Marker.Bell", "Quest.Ring", "Quest.Ring.Rung", "Speaker.Bell", "Person.Ada", "Skill.Ears", "Skill.Hands", "Skill.Kind",
          "Perk.Keen", "Drink", "Status.Keen", "Ability.Listen", "Check.Tune", "Bell.Loudness" ] }
        """;

    private const string Controls = """
        { "actions": [ { "id": "Input.Use", "bindings": [ { "key": "E" } ] } ],
          "contexts": [ { "id": "Input.Context.World", "actions": [ "Input.Use" ] }, { "id": "Input.Context.Dialogue", "actions": [ ] } ],
          "world": "Input.Context.World" }
        """;

    private const string Scene = """
        { "entities": [
          { "id": "00000000000000a1", "name": "Ada", "transform": { "position": [0, 0, 0] }, "interactor": { "definition": "Interactor.Ada", "focus": "nearest" }, "player": { }, "attributes": { "sheet": "Person.Ada" },
            "inventory": { "items": [ { "item": "Item.Ale", "count": 3 } ], "money": 5 } },
          { "id": "00000000000000b1", "name": "Bell", "transform": { "position": [0, 0, 1] }, "interactable": { "definition": "Interactable.Bell" }, "attributes": { "values": [ { "attribute": "Skill.Hands", "value": 3 } ] },
            "mapMarker": { "definition": "Marker.Bell" }, "dialogue": { "speaker": "Speaker.Bell", "conversation": "" } } ] }
        """;

    private static readonly string[] Paths = new string[]
    {
        "Data/Ale.sldata", "Data/Bell.sldata", "Data/Ada.sldata", "Data/Town.sldata", "Data/BellMarker.sldata", "Data/Ring.slquest", "Data/Bell.slspeaker",
        "Data/Ears.sldata", "Data/Hands.sldata", "Data/Keen.sldata", "Data/Tune.sldata", "Data/AdaSheet.sldata", "Data/Listen.sldata",
    };

    /// <summary>A file of every data kind the kits declare, with every field it has.</summary>
    public static readonly string[] Samples = new string[]
    {
        """
        { "type": "item", "id": "Item.Ale", "name": { "key": "Ale", "text": "Ale" }, "category": "Item.Drink", "weight": 0.5, "maxStack": 5, "value": 2, "questItem": false,
          "useEffects": [ { "type": "addFact", "fact": "Bell.Rung" } ], "consumed": true, "slot": "Slot.Hand" }
        """,
        """
        { "type": "interactable", "id": "Interactable.Bell", "name": { "key": "Bell", "text": "Bell" }, "kind": "Thing.Bell", "cooldown": 0.1, "accepts": [ "Interactor.Person" ],
          "occluded": false, "reach": 2, "height": 0.5, "offers": [ { "input": "Input.Use", "action": "Action.Ring", "gesture": "hold", "seconds": 0.1, "presses": 2,
          "display": { "key": "Ring", "text": "Ring" }, "conditions": [ { "type": "fact", "fact": "Bell.Rung", "compare": "less", "value": 100 } ], "hideWhenFailed": false,
          "effects": [ { "type": "addFact", "fact": "Bell.Rung" } ], "weight": 1, "uses": 4 } ] }
        """,
        """
        { "type": "interactor", "id": "Interactor.Ada", "kind": "Interactor.Person", "grantedTags": [ "Role.Keeper" ], "blockedActions": [ "Action.Kick" ], "reach": 1.5,
          "heightReach": 2, "range": 4, "angle": 60, "eyeHeight": 1.6 }
        """,
        """
        { "type": "map", "id": "Map.Town", "name": { "key": "Town", "text": "Town" }, "priority": 1, "availableWhen": [ { "type": "fact", "fact": "Bell.Rung", "compare": "less", "value": 100 } ],
          "layers": [ { "name": "Streets", "displayName": { "key": "Streets", "text": "Streets" }, "image": "", "bounds": [-50, -50, 50, 50], "limitHeight": true, "minHeight": -10,
          "maxHeight": 10 } ] }
        """,
        """
        { "type": "marker", "id": "Marker.Bell", "name": { "key": "BellMarker", "text": "The bell" }, "priority": 1, "visibleWhen": [ { "type": "fact", "fact": "Bell.Rung", "compare": "less", "value": 100 } ],
          "onMap": true, "onCompass": true, "compassRange": 50, "discover": true, "discoverRadius": 10, "discoverHeight": 3 }
        """,
        """
        { "id": "Quest.Ring", "name": { "key": "RingOut", "text": "Ring out" }, "startWhen": [ { "type": "fact", "fact": "Bell.Rung", "compare": "greaterOrEqual", "value": 1 } ],
          "objectives": [ { "id": "Quest.Ring.Rung", "text": { "key": "Rung", "text": "Ring it twice" }, "doneWhen": [ { "type": "fact", "fact": "Bell.Rung", "compare": "greaterOrEqual", "value": 2 } ],
          "shownWhen": [ { "type": "fact", "fact": "Bell.Rung", "compare": "greaterOrEqual", "value": 1 } ], "optional": false } ],
          "failWhen": [ { "type": "fact", "fact": "Bell.Rung", "compare": "greaterOrEqual", "value": 50 } ], "onStarted": [ { "type": "addFact", "fact": "Bell.Rung" } ],
          "onCompleted": [ { "type": "addFact", "fact": "Bell.Rung" } ], "onFailed": [ { "type": "addFact", "fact": "Bell.Rung" } ] }
        """,
        """
        { "id": "Speaker.Bell", "name": { "key": "TheBell", "text": "The bell" }, "portrait": "Bell.png" }
        """,
        """
        { "type": "attribute", "id": "Skill.Ears", "name": { "key": "Ears", "text": "Ears" }, "category": "Skill.Kind", "least": 1, "most": 20, "mostFrom": "Skill.Hands", "start": 5,
          "rounding": "down", "lessIsBetter": false }
        """,
        """
        { "type": "attribute", "id": "Skill.Hands", "name": { "key": "Hands", "text": "Hands" }, "most": 90, "offset": 2, "from": [ { "attribute": "Bell.Loudness", "times": 2 } ] }
        """,
        """
        { "type": "modifier", "id": "Perk.Keen", "name": { "key": "Keen", "text": "Keen" }, "category": "Skill.Kind", "lines": [ { "attribute": "Skill.Ears", "op": "times", "value": 2, "perLevel": 1,
          "while": [ { "type": "fact", "fact": "Bell.Rung", "compare": "less", "value": 100 } ] } ], "tags": [ "Status.Keen" ], "grants": [ "Ability.Listen" ],
          "while": [ { "type": "fact", "fact": "Bell.Rung", "compare": "less", "value": 100 } ], "group": "Drink", "levels": 3, "endsOn": "Bell.Rung", "uses": 5, "hours": 9, "standing": false,
          "source": "Item.Ale", "requires": { "conditions": [ { "type": "fact", "fact": "Bell.Rung", "compare": "less", "value": 100 } ], "needs": { "key": "Quiet", "text": "Quiet" } } }
        """,
        """
        { "type": "check", "id": "Check.Tune", "name": { "key": "Tune", "text": "Tune" }, "attribute": "Skill.Ears", "dice": 2, "sides": 8, "difficulty": 9, "against": "Skill.Hands", "extremes": true,
          "again": "always", "bonuses": [ { "name": { "key": "Near", "text": "Near" }, "value": 1, "advantage": 1, "conditions": [ { "type": "fact", "fact": "Bell.Rung", "compare": "less", "value": 100 } ] } ] }
        """,
        """
        { "type": "sheet", "id": "Person.Ada", "name": { "key": "Ada", "text": "Ada" }, "kept": true, "values": [ { "attribute": "Skill.Ears", "value": 7 } ], "modifiers": [ "Perk.Keen" ] }
        """,
        """
        { "type": "ability", "id": "Ability.Listen", "name": { "key": "Listen", "text": "Listen" }, "tags": [ "Skill.Kind" ], "input": "Input.Use", "hold": false, "trigger": "Bell.Rung",
          "requires": { "conditions": [ { "type": "fact", "fact": "Bell.Rung", "compare": "less", "value": 100 } ], "check": "Check.Tune", "needs": { "key": "Quiet", "text": "Quiet" } },
          "blocks": [ "Skill.Kind" ], "cancels": [ "Drink" ], "ownedTags": [ "Status.Keen" ], "costs": [ { "attribute": "Bell.Loudness", "value": -1, "perLevel": -1 } ], "uses": 9,
          "usesBack": "Bell.Rung", "hours": 1, "needsTarget": true, "range": 5, "timeline": "Ada.Listen", "effects": [ { "type": "addFact", "fact": "Bell.Rung" } ],
          "failedEffects": [ { "type": "addFact", "fact": "Bell.Rung" } ], "endEffects": [ { "type": "addFact", "fact": "Bell.Rung" } ], "cancelEffects": [ { "type": "addFact", "fact": "Bell.Rung" } ] }
        """,
    };

    /// <summary>Plays a new game whose sample at the index is the case's: Ada rings the bell and drinks. Answers what was told, a line each.</summary>
    public static string Play(int sample, SweepCase item)
    {
        MemoryFileSource files = new MemoryFileSource("content");
        for (int i = 0; i < Samples.Length; i++)
        {
            string json = Samples[i];
            if (i == sample)
            {
                json = item.Json;
            }

            files.Add(Paths[i], json);
        }

        files.Add("Data/Loudness.sldata", "{ \"type\": \"attribute\", \"id\": \"Bell.Loudness\", \"start\": 6 }");
        files.Add("Tags.sltags", Tags);
        files.Add("Controls.slinput", Controls);
        files.Add("Yard.slscene", Scene);
        MemoryLogOutput output = new MemoryLogOutput(256, 64 * 1024);
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Input = true;
        options.Engine.Log.Outputs = new ILogOutput[] { output };
        options.Engine.Resources.Sources = new IFileSource[] { files };
        options.TagsFile = "Tags.sltags";
        options.DataFolder = "Data";
        options.InputMap = "Controls.slinput";
        options.StartScene = "Yard.slscene";
        options.Seed = 5;
        InventoryKit inventory = new InventoryKit();
        AttributesKit attributes = new AttributesKit();
        AbilitiesKit abilities = new AbilitiesKit();
        options.Modules = new GameModule[] { new InteractionKit(), inventory, attributes, abilities, new MapKit(), new DialogueKit(), new StoryKit() };
        using Game game = Game.Create(options);
        Run(game, 3);
        game.Engine.Input!.Events.Add(InputEvent.KeyDown(Key.E));
        Run(game, 3);
        game.Engine.Input.Events.Add(InputEvent.KeyUp(Key.E));
        ItemDefinition? ale = inventory.Inventories.FindItem(game.Tags.Get("Item.Ale"));
        if (ale is not null)
        {
            Entity ada = game.Names.Find(EntityId.Parse("00000000000000a1"));
            inventory.Inventories.Equip(ada, ale);
            inventory.Inventories.Use(ada, ale);
        }

        CheckDefinition? tune;
        if (game.Definitions.TryGet<CheckDefinition>(game.Tags.Get("Check.Tune"), out tune))
        {
            Entity ada = game.Names.Find(EntityId.Parse("00000000000000a1"));
            Entity bell = game.Names.Find(EntityId.Parse("00000000000000b1"));
            RuleContext context = new RuleContext(ada, bell, game.Facts, game.EntityTags, game.Entities);
            attributes.Checks.GetOdds(tune!, in context);
            attributes.Checks.Roll(tune!, in context);
            AbilityDefinition? listen;
            if (game.Definitions.TryGet<AbilityDefinition>(game.Tags.Get("Ability.Listen"), out listen))
            {
                abilities.Abilities.Use(ada, listen!, bell);
            }
        }

        Run(game, 10);
        game.Engine.Log.Flush();
        string told = string.Empty;
        for (int i = 0; i < output.Count; i++)
        {
            if (output.GetLevel(i) >= LogLevel.Warning)
            {
                told += output.GetLevel(i) + " " + output.GetText(i) + "\n";
            }
        }

        return told;
    }

    private static void Run(Game game, int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            game.Engine.Time.Advance(TimeSpan.FromSeconds(0.05));
            game.RunFrame();
        }
    }
}
