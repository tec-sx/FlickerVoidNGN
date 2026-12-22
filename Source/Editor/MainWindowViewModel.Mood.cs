using System;
using System.IO;
using System.Text;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Assets;
using Straylight.Editor.Assets.Moods;
using Straylight.Editor.Core.Viewports;
using Straylight.Editor.Documents;

namespace Straylight.Editor;

/// <summary>
/// The View tab: the viewport draws with the mood file opened last from the content drawer, else the default mood, laid over the
/// game's mood and lens; the tab edits that file, holding the edits unsaved with the materials', or the default mood, which is
/// never saved and starts again with each scene.
/// </summary>
public sealed partial class MainWindowViewModel
{
    public const string DefaultMoodHeading = "Default mood (not saved)";

    /// <summary>Where the default mood's edited values are shown to the game, among the editor's own files.</summary>
    public const string DefaultMoodPath = "Editor/View.slmood";

    /// <summary>Where Play standalone finds the View tab's mood, in the built content, outside the source folders.</summary>
    public const string PlayMoodPath = ".play/View.slmood";

    private MoodDocument? _mood;
    private JsonObject _defaultMood = new JsonObject();

    /// <summary>Whether the keyboard is in the outliner, which makes the top bar's undo and redo work on the View tab's mood.</summary>
    public bool OutlinerFocused
    {
        get { return Focus == EditorFocus.Outliner; }
        set
        {
            if (value || OutlinerFocused)
            {
                Focus = value ? EditorFocus.Outliner : EditorFocus.Document;
            }
        }
    }

    /// <summary>The path of the mood file the viewport draws with, marked with an asterisk when it has unsaved edits.</summary>
    public string MoodHeading
    {
        get
        {
            if (_mood is null)
            {
                return DefaultMoodHeading;
            }

            if (_content.IsUnsaved(_mood.Path))
            {
                return _mood.Path + " *";
            }

            return _mood.Path;
        }
    }

    public string MoodSource
    {
        get { return _mood?.Path ?? "Default mood"; }
    }

    public string MoodStatus
    {
        get
        {
            if (_mood is null)
            {
                return "Not saved";
            }

            return _content.IsUnsaved(_mood.Path) ? "Unsaved" : "Saved";
        }
    }

    private void NotifyMood()
    {
        OnPropertyChanged(nameof(MoodHeading));
        OnPropertyChanged(nameof(MoodSource));
        OnPropertyChanged(nameof(MoodStatus));
    }

    partial void OnViewSettingsChanged(ViewSettingsViewModel value)
    {
        value.ShowPreviewStatus(Viewport.ShowCanvas);
    }

    /// <summary>Opens a mood file from the content drawer in the View tab.</summary>
    private void ShowMood(string path)
    {
        OpenMood(path);
        OutlinerTab = ViewTab;
    }

    /// <summary>
    /// Draws the viewport with the mood file, as the editor holds it (unsaved edits included), and edits it in the View tab; a file that
    /// can't be read leaves the view as it is.
    /// </summary>
    private void OpenMood(string path, bool restoring = false)
    {
        MoodDocument document;
        try
        {
            document = new MoodDocument(_content, path);
        }
        catch (Exception exception) when (exception is InvalidDataException || exception is IOException || exception is UnauthorizedAccessException)
        {
            Viewport.Status = "Can't open " + path + ": " + exception.Message;
            return;
        }

        _mood = document;
        ContentFileFinder files = new ContentFileFinder(_content);
        ViewSettingsViewModel settings = new ViewSettingsViewModel(document.Mood, false, files.Find);
        settings.Edited += document.Hold;
        if (!restoring)
        {
            ShowEnvironmentFile(path);
        }

        Viewport.Scene.View.MoodPath = path;
        settings.RestoreBrowsing(ViewSettings);
        ViewSettings = settings;
        NotifyMood();
        Viewport.Status = "Lighting the viewport with " + path + ".";
        WatchHistory();
    }

    /// <summary>Draws with the default mood: the Framework's scenes name no mood of their own, so each scene opens with it.</summary>
    private void ShowSceneMood()
    {
        _mood = null;
        _defaultMood = new JsonObject();
        Viewport.Scene.View.MoodPath = null;
        ViewSettingsViewModel settings = MakeDefaultMoodSettings();
        settings.RestoreBrowsing(ViewSettings);
        ViewSettings = settings;
        NotifyMood();
        WatchHistory();
    }

    private ViewSettingsViewModel MakeDefaultMoodSettings()
    {
        ContentFileFinder files = new ContentFileFinder(_content);
        ViewSettingsViewModel settings = new ViewSettingsViewModel(_defaultMood, true, files.Find);
        settings.Edited += ShowDefaultMood;
        return settings;
    }

    /// <summary>Shows the game the default mood's values that differ from the defaults, laid over its own.</summary>
    private void ShowDefaultMood()
    {
        byte[] contents = MoodDocument.Write(_defaultMood);
        string text = Encoding.UTF8.GetString(contents);
        Viewport.Scene.ShowFile(DefaultMoodPath, text);
        Viewport.Scene.View.MoodPath = DefaultMoodPath;
    }

    /// <summary>
    /// The mood file laid over the game's own while it plays, when the game would not light the scene so (the default mood edited, or
    /// a mood file opened, since the Framework's scenes name none), else null, so the game lights the scene with its own mood, lens,
    /// environment and clock.
    /// </summary>
    private string? FindMoodToPlay()
    {
        if (_mood is null)
        {
            if (_defaultMood.Count == 0)
            {
                return null;
            }

            return DefaultMoodPath;
        }

        return _mood.Path;
    }

    /// <summary>
    /// Writes the View tab's mood as it is now, unsaved edits included, where Play standalone reads it, and gives its path for
    /// <c>--mood</c>; null when the game lights the scene with its own (<see cref="FindMoodToPlay"/>) or it can't be written.
    /// </summary>
    private string? WritePlayMood()
    {
        string? played = FindMoodToPlay();
        if (played is null)
        {
            return null;
        }

        byte[] contents = MoodDocument.Write(ViewSettings.Mood);
        string file = Path.Combine(Viewport.Scene.BuiltContent, PlayMoodPath);
        try
        {
            string? folder = Path.GetDirectoryName(file);
            if (folder is not null)
            {
                Directory.CreateDirectory(folder);
            }

            File.WriteAllBytes(file, contents);
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
        {
            Viewport.Status = "Can't give the game the View tab's mood: " + exception.Message;
            return null;
        }

        return PlayMoodPath;
    }

    /// <summary>Shows the open mood again when its file changed other than by an edit here: discarded or changed on disk.</summary>
    private void ReopenChangedMood(string fullPath)
    {
        if (_mood is null || _content.IsUnsaved(_mood.Path))
        {
            return;
        }

        if (IsPath(_mood.Path, fullPath))
        {
            OpenMood(_mood.Path, true);
        }
    }
}
