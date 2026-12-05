using FlickerVoid.Editor.Assets;
using FlickerVoid.Editor.Assets.Setups;
using FlickerVoid.Editor.Core.Setups;
using FlickerVoid.Editor.Core.Setups.Live;
using FlickerVoid.Editor.Core.Undo;

namespace FlickerVoid.Editor;

public sealed partial class MainWindowViewModel
{
    private readonly HashSet<string> _openSetups = new(Engine.Runtime.Content.ContentManager.PathComparer);

    /// <summary>Raised to show an animation setup opened in the content browser in the setup editor.</summary>
    public event Action<string, SetupEditorViewModel>? SetupRequested;

    /// <summary>Where the setup editor's replays are saved: the editor's own folder, outside the project.</summary>
    public static string ReplayFolder
    {
        get
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(local, "FlickerVoid", "Replays");
        }
    }

    /// <summary>The setup's undo and redo steps, for its editor.</summary>
    public UndoHistory GetSetupHistory(string path) => _content.GetHistory(path);

    /// <summary>Forgets a setup whose editor closed, so undo there no longer opens it.</summary>
    public void CloseSetup(string path) => _openSetups.Remove(path);

    /// <summary>Edits the animation setup in the setup editor, its edits held unsaved like a flow graph's, its characters played live in the level.</summary>
    private void OpenSetup(string path)
    {
        SetupDocument document;
        try
        {
            document = new SetupDocument(_content, Viewport.Scene.Game.Data, path);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            Viewport.Status = $"Can't open {path}: {exception.Message}";
            return;
        }

        ContentFileFinder files = new(_content);
        SceneLiveCharacters characters = new(Viewport.Scene);
        SetupEditorViewModel editor = new(path, document.Setup, document.Hold, null, extensions => files.Find(extensions), characters, ShowStatus)
        {
            Place = Path.GetFileNameWithoutExtension(Viewport.Scene.ScenePath ?? ""),
        };

        _openSetups.Add(path);
        SetupRequested?.Invoke(path, editor);
    }

    private void ShowStatus(string text) => Viewport.Status = text;
}
