using System.Text.Json;

using Arch.Core;

using FlickerVoid.EngineLegacy.Attributes.Checks;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Data;
using FlickerVoid.EngineLegacy.Runtime.Entities;
using FlickerVoid.EngineLegacy.Runtime.Loop;
using FlickerVoid.EngineLegacy.Runtime.Scenes;
using FlickerVoid.EngineLegacy.Runtime.Serialization;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EngineLegacy.Attributes.Tests.Checks;

/// <summary>Builds a playing game with attributes and seeded checks over a Stealth attribute, with a hero of the given Stealth.</summary>
internal sealed class CheckSystemTestsBuilder : IDisposable
{
    private readonly string _folder;
    private DataAssets? _data;

    public CheckSystemTestsBuilder()
    {
        string folderName = Guid.NewGuid().ToString("N");
        string tempPath = Path.GetTempPath();
        _folder = Path.Combine(tempPath, folderName);
        Directory.CreateDirectory(_folder);
        WithFile("Attributes/Stealth.fvdata", """
            { "type": "attribute", "id": "Attribute.Skill.Stealth", "display": { "name": { "key": "Test.Stealth", "text": "Stealth" } }, "max": 10, "integer": true }
            """);
    }

    public Game Game { get; } = new(NullLoggerFactory.Instance);

    public CheckSystem Checks { get; private set; } = null!;

    public Entity Hero { get; private set; }

    public CheckSystemTestsBuilder WithFile(string path, string json)
    {
        string fullPath = Path.Combine(_folder, path);
        string? folder = Path.GetDirectoryName(fullPath);
        Directory.CreateDirectory(folder!);
        File.WriteAllText(fullPath, json);
        return this;
    }

    public CheckSystemTestsBuilder Build(int stealth = 0)
    {
        ContentManager content = new(_folder);
        _data = new DataAssets(content, Game.Data);
        Game.Services.AddService(_data);
        Game.AddAttributes(new Random(7));
        Checks = Game.Services.GetService<CheckSystem>()!;
        Game.Lifecycle.Play(Game.World);
        string json = $$"""
            { "entities": [ { "components": { "attributes": { "values": [ { "attribute": "Attribute.Skill.Stealth", "value": {{stealth}} } ] } } } ] }
            """;
        SceneData scene = JsonSerializer.Deserialize(json, RuntimeJsonContext.Default.SceneData)!;
        Hero = Game.Spawner.Spawn(scene, Game.World)[0];
        return this;
    }

    public ConditionContext Context()
    {
        WorldEntityView hero = new(Game.World, Hero);
        return new ConditionContext(Game.Facts) { Instigator = hero, Services = Game.Services };
    }

    public CheckDefinition Load(string path) => _data!.Load<CheckDefinition>(path);

    public void Dispose()
    {
        Game.Dispose();
        _data?.Dispose();
        Directory.Delete(_folder, recursive: true);
    }
}
