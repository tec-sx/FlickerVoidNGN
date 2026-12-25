using CommunityToolkit.Mvvm.Input;

namespace Straylight.Editor;

/// <summary>The top bar: the project's and the level's names, what is unsaved and saving it all.</summary>
public sealed partial class MainWindowViewModel
{
    private const string NoLevelName = "Untitled";

    public string ProjectName
    {
        get { return Viewport.Scene.Project.Name; }
    }

    public string LevelName
    {
        get
        {
            string? scene = Viewport.Scene.ScenePath;
            if (scene is null)
            {
                return NoLevelName;
            }

            return Path.GetFileNameWithoutExtension(scene);
        }
    }

    public bool IsLevelUnsaved
    {
        get { return Viewport.Scene.IsUnsaved; }
    }

    public int UnsavedCount
    {
        get { return UnsavedPaths.Count; }
    }

    public string UnsavedText
    {
        get { return UnsavedCount + " unsaved"; }
    }

    public string UnsavedTip
    {
        get
        {
            string files = string.Join(Environment.NewLine, UnsavedPaths);
            return "Review unsaved files (Ctrl+S saves what is shown):" + Environment.NewLine + files;
        }
    }

    [RelayCommand(CanExecute = nameof(HasUnsavedChanges))]
    public void SaveEverything()
    {
        SaveAll();
    }

    private void RaiseTopBarChanged()
    {
        OnPropertyChanged(nameof(UnsavedPaths));
        SaveEverythingCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(LevelName));
        OnPropertyChanged(nameof(IsLevelUnsaved));
        OnPropertyChanged(nameof(UnsavedCount));
        OnPropertyChanged(nameof(UnsavedText));
        OnPropertyChanged(nameof(UnsavedTip));
    }
}
