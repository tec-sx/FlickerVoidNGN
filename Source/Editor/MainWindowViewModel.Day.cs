using System;
using System.ComponentModel;
using System.IO;
using System.Text;
using System.Text.Json;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Assets;
using Straylight.Editor.Assets.Environments;
using Straylight.Editor.Core.Environments;
using Straylight.Editor.Core.Undo;

namespace Straylight.Editor;

/// <summary>The Day dock: an environment's day edited under the viewport it lights, held unsaved like the other content files.</summary>
public sealed partial class MainWindowViewModel
{
    /// <summary>The environment the Day dock under the viewport edits, or null while the dock is closed.</summary>
    [ObservableProperty]
    public partial EnvironmentEditorViewModel? DayDock { get; private set; }

    /// <summary>The file of the environment in the Day dock.</summary>
    public string? DayDockPath { get; private set; }

    public bool IsDayDockOpen
    {
        get { return DayDock is not null; }
    }

    /// <summary>Raised with an environment's path and its editor when the Day dock opens one.</summary>
    public event Action<string, EnvironmentEditorViewModel>? EnvironmentRequested;

    /// <summary>The undo history of an environment file the Day dock edits.</summary>
    public UndoHistory GetEnvironmentHistory(string path)
    {
        return _content.GetHistory(path);
    }

    /// <summary>The strip's Day tab: closes the Day dock, or opens it on the environment the scene names.</summary>
    [RelayCommand]
    public void ToggleDayDock()
    {
        if (IsDayDockOpen)
        {
            CloseDayDock();
            return;
        }

        string? path = Viewport.Scene.EnvironmentOverride;
        if (path is null)
        {
            path = Viewport.Scene.FindEnvironment();
        }

        if (path is null)
        {
            Viewport.Status = "The scene names no environment: add a Scene Environment, or open an environment file in the content drawer.";
            return;
        }

        OpenEnvironment(path);
    }

    /// <summary>Closes the Day dock; its environment's edits stay held unsaved and the picture keeps its hour.</summary>
    [RelayCommand]
    public void CloseDayDock()
    {
        if (DayDock is not null)
        {
            DayDock.PropertyChanged -= HandleEnvironmentChanged;
        }

        DayDockPath = null;
        DayDock = null;
    }

    /// <summary>
    /// Edits the environment in the Day dock, its edits held unsaved, and draws the viewport with it at the dock's hour; reopened
    /// after an undo, it keeps the hour it was at.
    /// </summary>
    private void OpenEnvironment(string path)
    {
        EnvironmentDocument document;
        try
        {
            document = new EnvironmentDocument(_content, path);
        }
        catch (Exception exception) when (exception is InvalidDataException || exception is JsonException || exception is IOException || exception is UnauthorizedAccessException)
        {
            Viewport.Status = "Can't open " + path + ": " + exception.Message;
            return;
        }

        string title = Path.GetFileNameWithoutExtension(path);
        EnvironmentEditorViewModel editor = new EnvironmentEditorViewModel(title, document.Environment, document.Hold);
        if (DayDock is not null)
        {
            editor.Hour = DayDock.Hour;
            editor.Speed = DayDock.Speed;
            DayDock.PropertyChanged -= HandleEnvironmentChanged;
        }
        else
        {
            editor.Hour = Viewport.Scene.Game.Clock.Hour;
        }

        editor.PropertyChanged += HandleEnvironmentChanged;
        string? sceneEnvironment = Viewport.Scene.FindEnvironment();
        if (sceneEnvironment is not null && string.Equals(sceneEnvironment, path, StringComparison.OrdinalIgnoreCase))
        {
            Viewport.Scene.EnvironmentOverride = null;
        }
        else
        {
            Viewport.Scene.EnvironmentOverride = path;
        }

        ShowEnvironmentFile(path);
        Viewport.Scene.SetHour(editor.Hour);
        DayDockPath = path;
        DayDock = editor;
        EnvironmentRequested?.Invoke(path, editor);
    }

    partial void OnDayDockChanged(EnvironmentEditorViewModel? value)
    {
        OnPropertyChanged(nameof(IsDayDockOpen));
    }

    private void HandleEnvironmentChanged(object? sender, PropertyChangedEventArgs e)
    {
        EnvironmentEditorViewModel? editor = sender as EnvironmentEditorViewModel;
        if (editor is not null && e.PropertyName == nameof(EnvironmentEditorViewModel.Hour))
        {
            Viewport.Scene.SetHour(editor.Hour);
        }
    }

    /// <summary>
    /// An environment's, a mood's, a material's or a flow's held edits reach the game at once, as do their saves and discards; an undo of the dock's file
    /// opens the dock on it again.
    /// </summary>
    private void HandleContentChanged(string fullPath)
    {
        FollowCharacterEdit(fullPath);
        ReopenChangedMood(fullPath);
        if (Character is not null)
        {
            ShowCharacter(fullPath);
        }

        if (!IsShownInGame(fullPath))
        {
            return;
        }

        string path = Path.GetRelativePath(_content.RootDirectory, fullPath).Replace('\\', '/');
        ShowEnvironmentFile(path);
    }

    private void HandleContentRestored(string fullPath)
    {
        ReopenRestoredMood(fullPath);
        ReopenData(fullPath);
        ReopenFlows(fullPath);
        ReopenMusic(fullPath);
        ReshowCharacterSetup(fullPath);
        foreach (string setup in _openSetups.Keys.ToList())
        {
            if (IsPath(setup, fullPath))
            {
                OpenSetup(setup);
            }
        }

        ReopenSetupsOf(fullPath);
        if (Character is not null)
        {
            ShowCharacter(fullPath);
        }

        if (DayDockPath is null)
        {
            return;
        }

        string dockPath = _content.GetFullPath(DayDockPath);
        if (string.Equals(dockPath, fullPath, StringComparison.OrdinalIgnoreCase))
        {
            OpenEnvironment(DayDockPath);
        }
    }

    private static bool IsShownInGame(string fullPath)
    {
        string[] extensions = new string[] { ".slenv", ".slmood", ".slmat", ".slmaster", ".slflow", ".slcharacter", ".slblend", ".slanim", ".slmotions" };
        for (int i = 0; i < extensions.Length; i++)
        {
            if (fullPath.EndsWith(extensions[i], StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private void ShowEnvironmentFile(string path)
    {
        byte[] contents;
        try
        {
            contents = _content.Read(path);
        }
        catch (IOException)
        {
            return;
        }

        string text = Encoding.UTF8.GetString(contents);
        Viewport.Scene.ShowFile(path, text);
    }
}
