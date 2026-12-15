using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Gameplay.Physics.Tests;

/// <summary>A game in memory that loads a yard with ground, crates, a keeper, an area and a door on a hinge.</summary>
public sealed class PhysicsScenesTestsBuilder
{
    public const string YardScene = """
        {
          "entities": [
            { "id": "0000000000000001", "name": "Ground", "transform": { "position": [0, -0.5, 0] }, "rigidBody": { "shape": { "box": [20, 0.5, 20] } } },
            { "id": "0000000000000002", "name": "Crate", "transform": { "position": [0, 3, 0] }, "rigidBody": { "kind": "dynamic", "mass": 20, "shape": { "box": [0.4, 0.4, 0.4] } } },
            { "id": "0000000000000003", "name": "Second", "transform": { "position": [3, 0.4, 0] }, "rigidBody": { "kind": "dynamic", "shape": { "box": [0.4, 0.4, 0.4] }, "friction": 0.8, "restitution": 0.1 } },
            { "id": "0000000000000004", "name": "Keeper", "transform": { "position": [-3, 0.9, 0] }, "tags": [ "Role.Keeper" ], "rigidBody": { "kind": "kinematic", "layer": "character", "obstacle": true, "shape": { "capsule": [0.3, 1.8] } } },
            { "id": "0000000000000005", "name": "Yard", "transform": { "position": [-3, 1, 0] }, "trigger": { "kind": "Area.Yard", "activatedBy": "Role.Keeper", "shape": { "box": [2, 1, 2] } } },
            { "id": "0000000000000006", "name": "Door", "transform": { "position": [6.5, 1.05, 0] }, "rigidBody": { "kind": "dynamic", "mass": 40, "shape": { "box": [0.5, 1, 0.05] } }, "joint": { "type": "hinge", "point": [-0.5, 0, 0], "axis": [0, 1, 0], "min": -90, "max": 90, "target": 0 } }
          ]
        }
        """;

    public const string Tags = """
        { "tags": [ "Role.Keeper", "Area.Yard" ] }
        """;

    public const ulong Ground = 1;
    public const ulong Crate = 2;
    public const ulong Second = 3;
    public const ulong Keeper = 4;
    public const ulong Yard = 5;
    public const ulong Door = 6;

    private bool _playing = true;

    public MemoryFileSource Files { get; } = new MemoryFileSource("content");

    public MemoryFileSource SavesFolder { get; } = new MemoryFileSource("saves");

    public MemoryLogOutput Output { get; } = new MemoryLogOutput(32, 4096);

    public PhysicsScenesTestsBuilder NotPlaying()
    {
        _playing = false;
        return this;
    }

    public PhysicsScenesTestsBuilder WithScene(string path, string json)
    {
        Files.Add(path, json);
        return this;
    }

    /// <summary>The game with the yard loaded, or with the scene given instead.</summary>
    public Game Build()
    {
        return Build("Scenes/Yard.fvscene");
    }

    public Game Build(string startScene)
    {
        if (!Files.Exists("Scenes/Yard.fvscene"))
        {
            Files.Add("Scenes/Yard.fvscene", YardScene);
        }

        Files.Add("Tags.fvtags", Tags);
        GameOptions options = new GameOptions();
        options.Engine.ManualTime = true;
        options.Engine.Workers = 0;
        options.Engine.Log.Outputs = new ILogOutput[] { Output };
        options.Engine.Resources.Sources = new IFileSource[] { Files };
        options.TagsFile = "Tags.fvtags";
        options.StartScene = startScene;
        options.StartPlaying = _playing;
        options.Saves = SavesFolder;
        options.Seed = 7;
        return Game.Create(options);
    }

    /// <summary>The yard's entity of the id, such as <see cref="Crate"/>.</summary>
    public static Entity Find(Game game, ulong id)
    {
        return game.Names.Find(new EntityId(id));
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
}
