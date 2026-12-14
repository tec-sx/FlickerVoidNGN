using System.Text.Json;

using Arch.Core;

using FlickerVoid.EngineLegacy.Interaction.Interactors;
using FlickerVoid.EngineLegacy.Physics;
using FlickerVoid.EngineLegacy.Rendering;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Data;
using FlickerVoid.EngineLegacy.Runtime.Loop;
using FlickerVoid.EngineLegacy.Runtime.Scenes;
using FlickerVoid.EngineLegacy.Runtime.Serialization;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EngineLegacy.Interaction.Tests;

/// <summary>
/// A playing game with physics and interaction over data files in a temporary content folder, which the tests' builders derive from:
/// a hero whose interactor traces with <see cref="Definition"/> (unless given another), and what tests spawn around it.
/// </summary>
internal abstract class PlayedInteraction : IDisposable
{
    /// <summary>A player that traces 3 m from its eyes the way it faces, along +z; an Aim mode reaches 6 m with a thinner sphere.</summary>
    public const string Definition = """
        {
          "type": "interactor",
          "kind": "Interactor.Tag.Player",
          "defaultMode": { "tag": "Interactor.Mode.Default", "detection": { "traceRange": 3, "traceRadius": 0.2, "tickInterval": 0.05 } },
          "modes": [
            { "tag": "Interactor.Mode.Aim", "detection": { "traceRange": 6, "traceRadius": 0.05, "tickInterval": 0.05 }, "blendTime": 1 }
          ]
        }
        """;

    /// <summary>A lever whose Use is a plain press.</summary>
    public const string Lever = """
        {
          "type": "interactable",
          "offers": [ { "input": "Input.Use", "action": "Interaction.Action.Use" } ]
        }
        """;

    private readonly string _folder;
    private DataAssets? _data;

    protected PlayedInteraction()
    {
        string folderName = Guid.NewGuid().ToString("N");
        string tempPath = Path.GetTempPath();
        _folder = Path.Combine(tempPath, folderName);
        Directory.CreateDirectory(_folder);
        WithFile("Hero.fvdata", Definition);
    }

    public Game Game { get; } = new(NullLoggerFactory.Instance);

    public World World => Game.World;

    public InteractionSystem Interaction => Game.Services.GetService<InteractionSystem>()!;

    public string Folder => _folder;

    public PlayedInteraction WithFile(string path, string json)
    {
        string fullPath = Path.Combine(_folder, path);
        string? folder = Path.GetDirectoryName(fullPath);
        Directory.CreateDirectory(folder!);
        File.WriteAllText(fullPath, json);
        return this;
    }

    /// <summary>Adds rendering, physics, interaction and the data assets service, then starts play, so spawned entities activate.</summary>
    public Game Build()
    {
        ContentManager content = new(_folder);
        _data = new DataAssets(content, Game.Data);
        Game.Services.AddService(_data);
        Game.AddRendering();
        Game.AddPhysics();
        Game.AddInteraction();
        Game.Lifecycle.Play(Game.World);
        return Game;
    }

    public IReadOnlyList<Entity> Spawn(string entitiesJson)
    {
        string json = $$"""{ "entities": [ {{entitiesJson}} ] }""";
        SceneData scene = JsonSerializer.Deserialize(json, RuntimeJsonContext.Default.SceneData)!;
        return Game.Spawner.Spawn(scene, Game.World);
    }

    /// <summary>The hero at the origin facing +z, its eyes 1.6 m up.</summary>
    public Entity SpawnHero(string extra = "")
    {
        string json = $$"""{ "name": "Hero", "components": { "transform": {}, "interactor": { "definition": "Hero.fvdata" }{{extra}} } }""";
        return Spawn(json)[0];
    }

    /// <summary>An interactable box 0.5 m wide whose middle stands at eye height, <paramref name="z"/> metres ahead and <paramref name="x"/> to the side.</summary>
    public static string Box(string name, string definition, float z, float x = 0, string extra = "")
    {
        return $$"""
            { "name": "{{name}}", "components": { "transform": { "position": [{{x}}, 1.6, {{z}}] },
              "staticBody": { "collider": { "type": "box", "size": [0.5, 0.5, 0.5] } },
              "interactable": { "definition": "{{definition}}" }{{extra}} } }
            """;
    }

    /// <summary>A wall across the trace, <paramref name="z"/> metres ahead.</summary>
    public static string Wall(float z)
    {
        return $$"""
            { "name": "Wall", "components": { "transform": { "position": [0, 1.6, {{z}}] },
              "staticBody": { "collider": { "type": "box", "size": [4, 3, 0.1] } } } }
            """;
    }

    public void Send<T>(in T value)
        where T : struct
    {
        Game.Events.Send(value);
        Game.Events.Dispatch();
    }

    public List<T> Collect<T>()
        where T : struct
    {
        List<T> sent = [];
        Game.Events.Handle((in T value) => sent.Add(value));
        return sent;
    }

    public void Run(float seconds)
    {
        int steps = (int)MathF.Ceiling(seconds * 60);
        for (int step = 0; step < steps; step++)
        {
            Game.Tick(Game.Loop.FixedStep);
        }
    }

    public IReadOnlyList<ContentProblem> Check() => ContentCheck.Run(Game, _folder);

    public void Dispose()
    {
        Game.Dispose();
        _data?.Dispose();
        Directory.Delete(_folder, recursive: true);
    }
}
