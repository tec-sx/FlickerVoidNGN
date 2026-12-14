using System.Text.Json;

using FlickerVoid.EditorLegacy.Core.Scenes;
using FlickerVoid.EditorLegacy.Persistence.Projects;
using FlickerVoid.EngineLegacy.Rendering.Lighting;
using FlickerVoid.EngineLegacy.Rendering.Serialization;

namespace FlickerVoid.EditorLegacy.Projects;

/// <summary>
/// Plays the open scene in the project's game as the viewport shows it, without saving anything: the world and, when given,
/// a lighting mood are written to <c>.play/&lt;scene&gt;.fvscene</c> and <c>.play/&lt;scene&gt;.fvmood</c> in the built content
/// folder, outside the source folders, and the game runs them with <c>--scene</c> and <c>--mood</c>. A mood given names every
/// value, so it covers the scene's environment; without one the game draws the scene's own mood and environment. The game is
/// asked to say when it shows (<c>--ready</c>), so the editor's splash can wait for it.
/// </summary>
public sealed class ScenePlayer(EditorScene scene, string program, IGameLauncher launcher)
{
    public const string PlayFolder = ".play";

    /// <summary>The project's name, which the splash shows while the game starts.</summary>
    public string Title { get; init; } = "";

    /// <summary>The image the project names for its splash; null shows the editor's star.</summary>
    public string? SplashImage { get; init; }

    /// <summary>
    /// Starts the game on the world, lit by <paramref name="mood"/> or, without one, as the scene's files light it; null when
    /// the world has no scene file to play.
    /// </summary>
    public RunningGame? Play(LightingMood? mood)
    {
        if (scene.Capture() is not { } contents)
        {
            return null;
        }

        string fileName = Path.GetFileName(scene.ScenePath)!;
        string scenePath = $"{PlayFolder}/{fileName}";
        Write(scenePath, contents);
        List<string> arguments = ["--scene", scenePath];
        if (mood is not null)
        {
            string moodPath = Path.ChangeExtension(scenePath, ".fvmood");
            byte[] moodContents = JsonSerializer.SerializeToUtf8Bytes(mood, RenderingJsonContext.Default.LightingMood);
            Write(moodPath, moodContents);
            arguments.Add("--mood");
            arguments.Add(moodPath);
        }

        arguments.Add("--ready");
        return launcher.Start(program, arguments);
    }

    private void Write(string path, byte[] contents)
    {
        string fullPath = scene.Content.GetFullPath(path);
        string folder = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(fullPath, contents);
    }
}
