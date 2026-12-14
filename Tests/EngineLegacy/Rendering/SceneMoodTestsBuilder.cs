using System.Text.Json;

using FlickerVoid.EngineLegacy.Runtime.Loop;
using FlickerVoid.EngineLegacy.Runtime.Scenes;
using FlickerVoid.EngineLegacy.Runtime.Serialization;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EngineLegacy.Rendering.Tests;

/// <summary>Builds a game with rendering added, to spawn entities from scene file JSON.</summary>
internal sealed class SceneMoodTestsBuilder : IDisposable
{
    public SceneMoodTestsBuilder()
    {
        Game = new Game(NullLoggerFactory.Instance);
        Game.AddRendering();
    }

    public Game Game { get; }

    public void Spawn(string entityJson)
    {
        string sceneJson = $$"""{ "entities": [ {{entityJson}} ] }""";
        SceneData scene = JsonSerializer.Deserialize(sceneJson, RuntimeJsonContext.Default.SceneData)!;
        Game.Spawner.Spawn(scene, Game.World);
    }

    public void Dispose() => Game.Dispose();
}
