using Arch.System;

using FlickerVoid.EngineLegacy.Graphics.Devices;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Loop;
using FlickerVoid.EngineLegacy.Runtime.Scenes;

using Microsoft.Extensions.Logging;

namespace FlickerVoid.EngineLegacy.Ui.Stages;

/// <summary>The game's stages: creates them on the game's device and content and updates them each frame (a frame system and service); the game's interface draws them.</summary>
public sealed class StageSystem(IGraphicsDevice device, IContentManager content, ISceneSpawner spawner, ILoggerFactory loggerFactory) : ISystem<GameTime>, IDisposable
{
    private readonly List<Stage> _stages = [];

    public IReadOnlyList<Stage> Stages => _stages;

    public Stage Create(string scene)
    {
        Stage stage = new(device, content, spawner, scene, loggerFactory);
        _stages.Add(stage);
        return stage;
    }

    public void Initialize()
    {
    }

    public void BeforeUpdate(in GameTime t)
    {
    }

    public void Update(in GameTime t)
    {
        float seconds = (float)t.Elapsed.TotalSeconds;
        foreach (Stage stage in _stages)
        {
            stage.Update(seconds);
        }
    }

    public void AfterUpdate(in GameTime t)
    {
    }

    public void Dispose()
    {
        foreach (Stage stage in _stages)
        {
            stage.Dispose();
        }

        _stages.Clear();
    }
}
