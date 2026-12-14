using FlickerVoid.EngineLegacy.Runtime.Loop;
using FlickerVoid.EngineLegacy.Runtime.Scenes;

namespace FlickerVoid.EditorLegacy.Core.Scenes;

/// <summary>A copy of the open scene in a game of its own (<see cref="EditorScene.Copy"/>), played apart from the level.</summary>
public sealed class SceneCopy(Game game, SceneLoader loader) : IDisposable
{
    public Game Game { get; } = game;

    public void Dispose()
    {
        loader.Dispose();
        Game.Dispose();
    }
}
