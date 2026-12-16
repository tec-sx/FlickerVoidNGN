using Straylight.Editor.Core.Projects;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Persistence.Projects;

namespace Straylight.Editor.Projects;

/// <summary>
/// Compiles the project's game again and reloads its code into the edited scene, after Unreal's Live Coding: the build runs off
/// the UI thread, then the built game is loaded, the scene shown again by it (keeping its unsaved edits) and the old code
/// unloaded.
/// </summary>
public sealed class GameCompiler(EditorScene scene, string gameProject, IProjectBuilder builder, GameCode? code)
{
    /// <summary>The code the scene's game is made with; null while the project's code never loaded.</summary>
    public GameCode? Code { get; private set; } = code;

    /// <summary>
    /// Builds the game and reloads its code; throws <see cref="ProjectBuildException"/>
    /// when the build fails and what <see cref="EditorScene.Reload"/> throws when the scene can't be spawned with the new code,
    /// leaving the scene as it was.
    /// </summary>
    public async Task Compile()
    {
        string program = await Task.Run(() => builder.Build(gameProject, null));
        GameCode next = GameCode.Load(program);
        try
        {
            scene.Reload(next);
        }
        catch
        {
            next.Unload();
            throw;
        }

        GameCode? previous = Code;
        Code = next;
        previous?.Unload();
    }
}
