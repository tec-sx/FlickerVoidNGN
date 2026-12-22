using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Menus;
using Straylight.Editor.Core.Undo;
using Straylight.Editor.Documents;

namespace Straylight.Editor;

public sealed partial class MainWindowViewModel
{
    [ObservableProperty]
    public partial EditorFocus Focus { get; set; }

    partial void OnFocusChanged(EditorFocus value)
    {
        WatchHistory();
    }

    /// <summary>The focused panel, otherwise the document shown, never the scene behind it.</summary>
    public UndoHistory? GetHistory()
    {
        string? focused = FocusedFile();
        if (!string.IsNullOrEmpty(focused))
        {
            return _content.GetHistory(focused);
        }

        if (!Documents.HasSide && Focus == EditorFocus.Outliner && OutlinerTab == ViewTab)
        {
            if (_mood is null)
            {
                return null;
            }

            return _content.GetHistory(_mood.Path);
        }

        if (!Documents.HasSide && Focus == EditorFocus.SidePanel && SideTab == DataTab)
        {
            if (_dataPath is null)
            {
                return null;
            }

            return _content.GetHistory(_dataPath);
        }

        if (Documents.Selected is not null)
        {
            return Documents.Selected.History;
        }

        if (Character is not null && _characterEdited is not null)
        {
            return _content.GetHistory(_characterEdited);
        }

        return Viewport.Mode.History;
    }

    private string? FocusedFile()
    {
        switch (Focus)
        {
            case EditorFocus.Day:
                return DayDockPath;
            case EditorFocus.Music:
                return IsMusicDockShown ? Music?.Path : null;
            case EditorFocus.Clip:
                return Character?.Clip?.Path;
            case EditorFocus.BlendSpace:
                return Character?.BlendSpace?.Path;
            case EditorFocus.CharacterSetup:
                return CharacterSetupHistoryPath();
            case EditorFocus.SidePanel when !Documents.HasSide && Character is not null:
                switch (SideTab)
                {
                    case CharacterTab:
                        return Character.Document.Path;
                    case SetupTab:
                        return CharacterSetupHistoryPath();
                    case ClipTab:
                        return Character.Clip?.Path;
                    case BlendSpaceTab:
                        return Character.BlendSpace?.Path;
                    case PresetTab:
                        return ClipDock?.Compression?.Preset?.Path;
                }

                break;
        }

        return null;
    }

    private string? CharacterSetupHistoryPath()
    {
        if (CharacterSetup is not null && CharacterSetup.IsMotionMap && _characterEdited is not null)
        {
            string full = _content.GetFullPath(_characterEdited);
            string? map = FindSetupMap(CharacterSetup, full);
            if (map is not null)
            {
                return map;
            }
        }

        return CharacterSetup?.Path;
    }

    private void AddHistoryChoices(List<MenuChoice> choices)
    {
        // The palette takes focus before it runs the choice.
        UndoHistory? history = GetHistory();
        if (history is null)
        {
            return;
        }

        if (history.CanUndo)
        {
            choices.Add(new MenuChoice("Undo", UndoHere, "Commands", "Undo", "Ctrl+Z"));
        }

        if (history.CanRedo)
        {
            choices.Add(new MenuChoice("Redo", RedoHere, "Commands", "Redo", "Ctrl+Y"));
        }

        void UndoHere()
        {
            history.Undo();
        }

        void RedoHere()
        {
            history.Redo();
        }
    }

    public string UndoTip
    {
        get
        {
            UndoHistory? history = GetHistory();
            string? step = null;
            if (history is not null)
            {
                step = history.UndoName;
            }

            return DescribeStep("Undo", step, "Ctrl+Z");
        }
    }

    public string RedoTip
    {
        get
        {
            UndoHistory? history = GetHistory();
            string? step = null;
            if (history is not null)
            {
                step = history.RedoName;
            }

            return DescribeStep("Redo", step, "Ctrl+Y");
        }
    }

    [RelayCommand(CanExecute = nameof(CanUndo))]
    public void Undo()
    {
        UndoHistory? history = GetHistory();
        if (history is not null)
        {
            history.Undo();
        }
    }

    [RelayCommand(CanExecute = nameof(CanRedo))]
    public void Redo()
    {
        UndoHistory? history = GetHistory();
        if (history is not null)
        {
            history.Redo();
        }
    }

    private bool CanUndo()
    {
        UndoHistory? history = GetHistory();
        return history is not null && history.CanUndo;
    }

    private bool CanRedo()
    {
        UndoHistory? history = GetHistory();
        return history is not null && history.CanRedo;
    }

    private static string DescribeStep(string action, string? step, string key)
    {
        if (step is null)
        {
            return action + " (" + key + "): nothing to " + action.ToLowerInvariant() + ".";
        }

        return action + " " + step + " (" + key + ").";
    }

    private void WatchHistory()
    {
        UndoHistory? history = GetHistory();
        if (history == _watchedHistory)
        {
            RefreshUndo();
            return;
        }

        if (_watchedHistory is not null)
        {
            _watchedHistory.Changed -= RefreshUndo;
        }

        _watchedHistory = history;
        if (history is not null)
        {
            history.Changed += RefreshUndo;
        }

        RefreshUndo();
    }

    private void RefreshUndo()
    {
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(UndoTip));
        OnPropertyChanged(nameof(RedoTip));
    }
}
