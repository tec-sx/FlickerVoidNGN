using System.ComponentModel;

using Straylight.Editor.Core.Setups.Files;
using Straylight.Editor.Assets;
using Straylight.Editor.Assets.Characters;
using Straylight.Editor.Assets.Setups;
using Straylight.Editor.Core.Setups;
using Straylight.Editor.Core.Setups.Graphs;
using Straylight.Editor.Core.Setups.Live;
using Straylight.Editor.Core.Setups.Timelines;
using Straylight.Editor.Core.Undo;
using Straylight.Editor.Documents;
using Straylight.Editor.Setups;
using Straylight.Framework.Gameplay.Animation.Clips;

namespace Straylight.Editor;

public sealed partial class MainWindowViewModel
{
    private readonly Dictionary<string, SetupEditorViewModel> _openSetups = new(ContentManager.PathComparer);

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
            editor.PropertyChanged -= HandleSetupViewChanged;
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

        if (_openSetups.TryGetValue(path, out SetupEditorViewModel? previous))
        {
            previous.PropertyChanged -= HandleSetupViewChanged;
            previous.Timelines.IsShown = false;
            editor.View = previous.View;
            editor.Graph.View.ShowAs(previous.Graph.View);
            editor.States.View.ShowAs(previous.States.View);
        }

        _openSetups[path] = editor;
        editor.PropertyChanged += HandleSetupViewChanged;
        SetupRequested?.Invoke(path, editor);
    }

    private void HandleSetupViewChanged(object? sender, PropertyChangedEventArgs args)
    {
        SetupEditorViewModel? editor = sender as SetupEditorViewModel;
        if (args.PropertyName != nameof(SetupEditorViewModel.View) || editor is null)
        {
            return;
        }

        if (editor == CharacterSetup)
        {
            WatchHistory();
            return;
        }

        EditorDocument? tab = Documents.Find(editor.Path);
        if (tab is not null)
        {
            tab.History = GetSetupHistory(editor.Path);
        }
    }

    private void FollowSetupEdit(string fullPath)
    {
        EditorDocument? tab = Documents.Selected;
        if (tab is null || !_openSetups.TryGetValue(tab.Key, out SetupEditorViewModel? editor) || !editor.IsMotionMap)
        {
            return;
        }

        if (IsPath(editor.Path, fullPath))
        {
            tab.History = GetSetupHistory(editor.Path);
            return;
        }

        string? map = FindSetupMap(editor, fullPath);
        if (map is not null)
        {
            tab.History = GetSetupHistory(map);
        }
    }

    private string? FindSetupMap(SetupEditorViewModel editor, string fullPath)
    {
        foreach (string map in editor.Setup.PreviewMotions)
        {
            if (IsPath(map, fullPath))
            {
                return map;
            }
        }

        return null;
    }

    /// <summary>The setup editor over the file, its live characters those given; null, with the problem in the status line, when it can't be read.</summary>
    private SetupEditorViewModel? CreateSetupEditor(string path, ILiveCharacters characters)
    {
        SetupTypes types = CreateSetupTypes();
        SetupDocument document;
        try
        {
            document = new SetupDocument(_content, types, path);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            Viewport.Status = $"Can't open {path}: {exception.Message}";
            return null;
        }

        ContentFileFinder files = new(_content);
        SetupMotionMaps maps = new(_content, types);
        CodeMentions code = new(_codeFolder);
        SceneSetupAssets assets = new(Viewport.Scene);
        SceneTimelinePreview timelinePreview = new SceneTimelinePreview(Viewport.Scene, ReadHeldSetup);
        LayoutTimelineStandIns standIns = new(() => _layout);
        return new SetupEditorViewModel(
            path, document.Setup, document.Hold, maps, extensions => files.Find(extensions), characters, ShowStatus, code.Find, DescribePlayed, types, assets, timelinePreview,
            standIns)
        {
            Place = Path.GetFileNameWithoutExtension(Viewport.Scene.ScenePath ?? ""),
        };
    }

    /// <summary>A setup file's unsaved contents, which the timeline preview plays; null when the content holds none.</summary>
    private byte[]? ReadHeldSetup(string path)
    {
        if (!_content.IsUnsaved(path))
        {
            return null;
        }

        return _content.Read(path);
    }

    /// <summary>The edited game's animation kinds, tags and rules, which its setups are read and written with.</summary>
    private SetupTypes CreateSetupTypes()
    {
        Straylight.Framework.Game game = Viewport.Scene.Game;
        return new SetupTypes(game.Animation.Types, game.Tags, game.Rules);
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
            if (IsPath(setup, fullPath) || FindSetupMap(editor, fullPath) is not null)
            {
                OpenSetup(setup);
            }
        }
    }
}
