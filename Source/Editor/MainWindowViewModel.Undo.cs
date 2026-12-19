using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Undo;

namespace Straylight.Editor;

public sealed partial class MainWindowViewModel
{
    /// <summary>
    /// The history the top bar's undo and redo work on: the mood's when the keyboard is in the outliner's View tab, the Data tab's file
    /// while the keyboard is in it, in the Character Tool the file edited last (the character, a clip, a blend space or a preset), else the scene's.
    /// </summary>
    public UndoHistory? GetHistory()
    {
        if (OutlinerFocused && OutlinerTab == ViewTab)
        {
            if (_mood is null)
            {
                return null;
            }

            return _content.GetHistory(_mood.Path);
        }

        if (SidePanelFocused && SideTab == DataTab)
        {
            if (_dataPath is null)
            {
                return null;
            }

            return _content.GetHistory(_dataPath);
        }

        if (Character is not null && _characterEdited is not null)
        {
            return _content.GetHistory(_characterEdited);
        }

        return Viewport.Mode.History;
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
