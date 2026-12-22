using Microsoft.Extensions.Logging;
using Straylight.Engine.Managers.Input;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Tests.Sweeps;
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
          "Input.Use", "Bell.Rung", "Map.Town", "Marker.Bell", "Quest.Ring", "Quest.Ring.Rung", "Speaker.Bell" ] }
        """;

    private const string Controls = """
        { "actions": [ { "id": "Input.Use", "bindings": [ { "key": "E" } ] } ],
          "contexts": [ { "id": "Input.Context.World", "actions": [ "Input.Use" ] }, { "id": "Input.Context.Dialogue", "actions": [ ] } ],
          "world": "Input.Context.World" }
        """;

    private const string Scene = """
        { "entities": [
          { "id": "00000000000000a1", "name": "Ada", "transform": { "position": [0, 0, 0] }, "interactor": { "definition": "Interactor.Ada", "focus": "nearest" }, "player": { },
            "inventory": { "items": [ { "item": "Item.Ale", "count": 3 } ], "money": 5 } },
          { "id": "00000000000000b1", "name": "Bell", "transform": { "position": [0, 0, 1] }, "interactable": { "definition": "Interactable.Bell" },
            "mapMarker": { "definition": "Marker.Bell" }, "dialogue": { "speaker": "Speaker.Bell", "conversation": "" } } ] }
        """;

    private static readonly string[] Paths = new string[]
    {
        "Data/Ale.sldata", "Data/Bell.sldata", "Data/Ada.sldata", "Data/Town.sldata", "Data/BellMarker.sldata", "Data/Ring.slquest", "Data/Bell.slspeaker",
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
        options.Interface = false;
        options.InputMap = "Controls.slinput";
        options.StartScene = "Yard.slscene";
        options.Seed = 5;
        InventoryKit inventory = new InventoryKit();
        options.Modules = new GameModule[] { new InteractionKit(), inventory, new MapKit(), new DialogueKit(), new StoryKit() };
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
