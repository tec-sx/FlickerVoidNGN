using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Gameplay.Navigation.Tests;

/// <summary>A game in memory that loads a yard split by a wall with a gap, a keeper who walks and watches, a visitor, and the keeper's state tree.</summary>
public sealed class NavigationScenesTestsBuilder
{
    public const string YardScene = """
        {
          "entities": [
            { "id": "0000000000000001", "name": "Ground", "transform": { "position": [0, -0.5, 0] }, "rigidBody": { "shape": { "box": [12, 0.5, 12] } } },
            { "id": "0000000000000002", "name": "Wall", "transform": { "position": [0, 1, -2] }, "rigidBody": { "shape": { "box": [0.25, 1, 8] } } },
            { "id": "0000000000000003", "name": "Keeper", "transform": { "position": [-5, 0.9, 0] }, "tags": [ "Role.Keeper" ],
              "rigidBody": { "kind": "kinematic", "layer": "character", "shape": { "capsule": [0.3, 1.8] } },
              "mover": { "speed": 2, "runSpeed": 4, "turnSpeed": 180, "groundOffset": 0.9 },
              "perceiver": { "sightRange": 12, "sightAngle": 360, "hearingRange": 8, "eyeHeight": 0.7, "interval": 0.1 } },
            { "id": "0000000000000004", "name": "Visitor", "transform": { "position": [-3, 0, 4] },
              "perceivable": { "height": 1.5, "kind": "Perceivable.Person" }, "mover": { } }
          ]
        }
        """;

    public const string KeeperTree = """
        {
          "keys": [ "Keeper.Goal", "Keeper.Look" ],
          "states": [
            { "name": "Keeper.Begin", "tasks": [ { "type": "setValue", "key": "Keeper.Goal", "point": [5, 0, 0] } ],
              "transitions": [ { "on": "succeeded", "to": "Keeper.Walk" } ] },
            { "name": "Keeper.Walk", "tasks": [ { "type": "moveTo", "to": "Keeper.Goal" } ],
              "transitions": [ { "on": "succeeded", "to": "Keeper.Aim" }, { "on": "failed", "to": "Keeper.Lost" } ] },
            { "name": "Keeper.Aim", "tasks": [ { "type": "setValue", "key": "Keeper.Look", "point": [5, 0, 8] } ],
              "transitions": [ { "on": "succeeded", "to": "Keeper.Turn" } ] },
            { "name": "Keeper.Turn", "tasks": [ { "type": "face", "to": "Keeper.Look" } ],
              "transitions": [ { "on": "succeeded", "to": "Keeper.Rest" } ] },
            { "name": "Keeper.Rest", "tasks": [ { "type": "stop" }, { "type": "wait", "seconds": 100 } ] },
            { "name": "Keeper.Lost", "tasks": [ { "type": "wait", "seconds": 100 } ] }
          ]
        }
        """;

    public const string Tags = """
        { "tags": [ "Role.Keeper", "Perceivable.Person" ] }
        """;

    public const ulong Ground = 1;
    public const ulong Wall = 2;
    public const ulong Keeper = 3;
    public const ulong Visitor = 4;

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryFileSource SavesFolder { get; } = new MemoryFileSource("saves");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(32, 4096);

    public NavigationScenesTestsBuilder WithScene(string path, string json)
    {
        Files.Add(path, json);
        return this;
    }

    public NavigationScenesTestsBuilder WithTree(string json)
    {
        Files.Add("Trees/Keeper.slstates", json);
        return this;
    }

    public Game Build()
    {
        return Build("Scenes/Yard.slscene");
    }

    public Game Build(string startScene)
    {
        if (!Files.Exists("Scenes/Yard.slscene"))
        {
            Files.Add("Scenes/Yard.slscene", YardScene);
        }

        if (!Files.Exists("Trees/Keeper.slstates"))
        {
            Files.Add("Trees/Keeper.slstates", KeeperTree);
        }

        Files.Add("Tags.sltags", Tags);
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        options.Engine.Resources.Sources = new IFileSource[] { Files };
        options.TagsFile = "Tags.sltags";
        options.StartScene = startScene;
        options.Saves = SavesFolder;
        options.Seed = 7;
        return Game.Create(options);
    }

    public static Entity Find(Game game, ulong id)
    {
        return game.Names.Find(new EntityId(id));
    }

    /// <summary>Gives the keeper its state tree.</summary>
    public static void StartKeeper(Game game)
    {
        Entity keeper = Find(game, Keeper);
        game.Behaviour.Add(keeper, game.Behaviour.LoadTree("Trees/Keeper.slstates"));
    }

    /// <summary>Every line logged, one after another.</summary>
    public string Told()
    {
        System.Text.StringBuilder text = new System.Text.StringBuilder();
        for (int i = 0; i < Output.Count; i++)
        {
            text.Append(Output.GetText(i));
            text.Append('\n');
        }

        return text.ToString();
    }

    /// <summary>Frames of 1/60 s for the seconds given.</summary>
    public static void Run(Game game, float seconds)
    {
        int frames = (int)MathF.Round(seconds * 60);
        for (int i = 0; i < frames; i++)
        {
            game.Engine.Time.Advance(TimeSpan.FromSeconds(1.0 / 60));
            game.RunFrame();
        }
    }

    /// <summary>Frames of 1/60 s until the agent is in the state, at most the seconds given; the seconds it took, or -1.</summary>
    public static float RunUntilIn(Game game, Entity agent, string state, float most)
    {
        Rules.Tag tag = game.Tags.Get(state);
        int frames = (int)MathF.Round(most * 60);
        for (int i = 1; i <= frames; i++)
        {
            game.Engine.Time.Advance(TimeSpan.FromSeconds(1.0 / 60));
            game.RunFrame();
            if (game.Behaviour.IsIn(agent, tag))
            {
                return i / 60f;
            }
        }

        return -1;
    }
}
