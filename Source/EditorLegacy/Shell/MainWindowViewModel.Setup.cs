using FlickerVoid.EditorLegacy.Assets;
using FlickerVoid.EditorLegacy.Assets.Characters;
using FlickerVoid.EditorLegacy.Assets.Setups;
using FlickerVoid.EditorLegacy.Core.Setups;
using FlickerVoid.EditorLegacy.Core.Setups.Graphs;
using FlickerVoid.EditorLegacy.Core.Setups.Live;
using FlickerVoid.EditorLegacy.Core.Setups.Timelines;
using FlickerVoid.EditorLegacy.Core.Undo;
using FlickerVoid.EditorLegacy.Setups;
using FlickerVoid.EngineLegacy.Animation.Clips;

namespace FlickerVoid.EditorLegacy;

public sealed partial class MainWindowViewModel
{
    private readonly Dictionary<string, SetupEditorViewModel> _openSetups = new(EngineLegacy.Runtime.Content.ContentManager.PathComparer);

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

    /// <summary>Forgets a setup whose editor closed, so undo there no longer opens it, and lets go of its preview's copy of the level.</summary>
    public void CloseSetup(string path)
    {
        if (_openSetups.Remove(path, out SetupEditorViewModel? editor))
        {
            editor.Timelines.IsShown = false;
        }
    }

    /// <summary>Clears the unsaved marks of the open setups' timelines once their files are saved.</summary>
    private void MarkSetupsSaved()
    {
        foreach ((string path, SetupEditorViewModel editor) in _openSetups)
        {
            if (!_content.IsUnsaved(path))
            {
                editor.Timelines.MarkSaved();
            }
        }
    }

    /// <summary>Edits the animation setup in the setup editor, its edits held unsaved like a flow graph's, its characters played live in the level.</summary>
    private void OpenSetup(string path)
    {
        SceneLiveCharacters characters = new(Viewport.Scene);
        if (CreateSetupEditor(path, characters) is not { } editor)
        {
            return;
        }

        _openSetups[path] = editor;
        SetupRequested?.Invoke(path, editor);
    }

    /// <summary>The setup editor over the file, its live characters those given; null, with the problem in the status line, when it can't be read.</summary>
    private SetupEditorViewModel? CreateSetupEditor(string path, ILiveCharacters characters)
    {
        SetupDocument document;
        try
        {
            document = new SetupDocument(_content, Viewport.Scene.Game.Data, path);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            Viewport.Status = $"Can't open {path}: {exception.Message}";
            return null;
        }

        ContentFileFinder files = new(_content);
        SetupMotionMaps maps = new(_content);
        CodeMentions code = new(_codeFolder);
        SceneSetupAssets assets = new(Viewport.Scene);
        SceneTimelinePreview timelinePreview = new(Viewport.Scene);
        LayoutTimelineStandIns standIns = new(() => _layout);
        return new SetupEditorViewModel(
            path, document.Setup, document.Hold, maps, extensions => files.Find(extensions), characters, ShowStatus, code.Find, DescribePlayed, Viewport.Scene.Game.Data, assets, timelinePreview,
            standIns)
        {
            Place = Path.GetFileNameWithoutExtension(Viewport.Scene.ScenePath ?? ""),
        };
    }

    private void ShowStatus(string text) => Viewport.Status = text;

    /// <summary>The command palette's choices for the setup shown on its Timelines view: those of the timeline shown; none otherwise.</summary>
    private IReadOnlyList<Core.Menus.MenuChoice> FindSetupChoices()
    {
        if (Documents.Selected is not { } shown || !_openSetups.TryGetValue(shown.Key, out SetupEditorViewModel? editor) || !editor.IsTimelines)
        {
            return [];
        }

        return editor.Timelines.PaletteChoices;
    }

    /// <summary>A played file's length and looping as the motion map's Entry tab shows it (<c>4.20 s, loop</c>).</summary>
    private string DescribePlayed(string path)
    {
        if (path.Length == 0)
        {
            return "";
        }

        ClipSummary summary = ClipSummary.Read(_content, path);
        string detail = summary.Detail;
        if (detail.Length == 0 && path.EndsWith(ClipFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            // The source folder has no built clips; the level's content, which the editor builds, has them.
            detail = ClipSummary.ReadLength(Viewport.Scene.Content, path);
        }

        if (!summary.IsLoop)
        {
            return detail;
        }

        return detail.Length == 0 ? "loop" : $"{detail}, loop";
    }

    /// <summary>Reopens the setups previewing with the motion map an undo or redo restored, so they show it as it now is.</summary>
    private void ReopenSetupsOf(string fullPath)
    {
        foreach ((string setup, SetupEditorViewModel editor) in _openSetups.ToList())
        {
            if (editor.Setup.PreviewMotions.Any(map => IsPath(map, fullPath)))
            {
                OpenSetup(setup);
            }
        }
    }
}
