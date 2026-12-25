using System.Text;

using Avalonia.Media;

using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Assets;
using Straylight.Editor.Core.Creations;
using Straylight.Editor.Creations;

namespace Straylight.Editor;

public sealed partial class MainWindowViewModel
{
    // A creation is first seen from before it, to its left and a little above.
    private const float CreationYaw = 0.7f;
    private const float CreationPitch = -0.35f;

    /// <summary>The panel of the creation being made on its stage; null in the scene and in the Character Tool, which has its own.</summary>
    public CreationViewModel? Creation { get; private set; }

    public bool ShowsCreation
    {
        get { return _contextTabs.Contains(CreationTab); }
    }

    /// <summary>The icon of what the creator makes: the creation's own, or the character's in the Character Tool.</summary>
    public Geometry CreatorIcon
    {
        get
        {
            if (Creation is not null)
            {
                return Creation.Icon;
            }

            return LucideIcons.Character;
        }
    }

    /// <summary>The file of the creation being made, marked with an asterisk when it has unsaved edits; empty in the scene.</summary>
    public string CreatorHeading
    {
        get
        {
            string? file = Viewport.CreatorFile;
            if (file is null)
            {
                return "";
            }

            if (IsCreatorUnsaved)
            {
                return file + " *";
            }

            return file;
        }
    }

    /// <summary>The icon of the editor on top, at the start of the bottom bar: the creation's, a building's or a shape's.</summary>
    public Geometry EditorBarIcon
    {
        get
        {
            if (Viewport.IsCreating)
            {
                return CreatorIcon;
            }

            if (Viewport.IsArchitect)
            {
                return LucideIcons.Building;
            }

            return LucideIcons.Cube;
        }
    }

    /// <summary>The current editor's label: the creation's file, or the building or shape entered.</summary>
    public string EditorBarName
    {
        get
        {
            if (Viewport.IsCreating)
            {
                return CreatorHeading;
            }

            return Viewport.TopName;
        }
    }

    /// <summary>Whether the creation's files have unsaved edits, marked with an asterisk in the editor bar.</summary>
    public bool IsCreatorUnsaved
    {
        get
        {
            if (Creation is not null)
            {
                return Creation.IsUnsaved;
            }

            string? file = Viewport.CreatorFile;
            if (file is not null && _content.IsUnsaved(file))
            {
                return true;
            }

            return IsCharacterUnsaved();
        }
    }

    /// <summary>
    /// Carries on making a creation placed in the level in a copy of its file. The Character Tool makes its file alone, never in place,
    /// so this waits for the kits' creators.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanDuplicateAndEdit))]
    public void DuplicateAndEdit()
    {
    }

    private bool CanDuplicateAndEdit()
    {
        return false;
    }

    /// <summary>
    /// Makes a creation alone in the viewport on its stage: its panel in the context column, its parts in the outliner's place and what
    /// it is tried with in a bar over the view. Its panel is shown by the view its type has among the application's templates.
    /// </summary>
    private void OpenCreation(CreationViewModel creation, CreationStage stage, object? bar)
    {
        DismissTemporaryContent();
        // The game's built content may not have the file yet, as when it was just made.
        byte[] contents = _content.Read(creation.Path);
        string text = Encoding.UTF8.GetString(contents);
        stage.ShowFile(text);
        Viewport.EnterCreator(stage, creation.Path, bar);
        Viewport.Camera.LookAt(Viewport.Camera.Pivot, CreationYaw, CreationPitch, Viewport.Camera.PivotDistance);
        Viewport.FrameCreation();
        Creation = creation;
        Viewport.CreatorLeft += LeaveCreation;
        ShowContext(CreationTab);
        OutlinerTab = PartsTab;
        WatchHistory();
        NotifyCreator();
        ShowLanes();
        Viewport.Status = "Making " + creation.Path + ". Press Escape to go back to the scene.";
    }

    private void LeaveCreation()
    {
        Viewport.CreatorLeft -= LeaveCreation;
        Creation?.Dispose();
        Creation = null;
        HideContext(CreationTab);
        if (OutlinerTab == PartsTab)
        {
            OutlinerTab = SceneTab;
        }

        WatchHistory();
        NotifyCreator();
        ShowLanes();
    }

    private void NotifyCreator()
    {
        OnPropertyChanged(nameof(Creation));
        OnPropertyChanged(nameof(PartsTitle));
        OnPropertyChanged(nameof(CreatorHeading));
        OnPropertyChanged(nameof(EditorBarIcon));
        OnPropertyChanged(nameof(EditorBarName));
        OnPropertyChanged(nameof(IsCreatorUnsaved));
        OnPropertyChanged(nameof(CreatorIcon));
    }

    private bool IsPath(string path, string fullPath)
    {
        string full = _content.GetFullPath(path);
        return ContentManager.PathComparer.Equals(full, fullPath);
    }
}
