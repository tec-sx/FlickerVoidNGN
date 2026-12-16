using Avalonia.Media;

using CommunityToolkit.Mvvm.Input;

namespace Straylight.Editor;

public sealed partial class MainWindowViewModel
{
    /// <summary>The icon of what the creator makes: the character's in the Character Tool; the kits' creators bring their own.</summary>
    public Geometry CreatorIcon
    {
        get { return LucideIcons.Character; }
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

    /// <summary>The creation's file name, as the breadcrumb ends.</summary>
    public string CreatorFileName
    {
        get { return Path.GetFileName(Viewport.CreatorFile ?? ""); }
    }

    /// <summary>Whether the creation's files have unsaved edits, as the breadcrumb's dot shows.</summary>
    public bool IsCreatorUnsaved
    {
        get
        {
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

    private void NotifyCreator()
    {
        OnPropertyChanged(nameof(CreatorHeading));
        OnPropertyChanged(nameof(CreatorFileName));
        OnPropertyChanged(nameof(IsCreatorUnsaved));
        OnPropertyChanged(nameof(CreatorIcon));
    }

    private bool IsPath(string path, string fullPath)
    {
        string full = _content.GetFullPath(path);
        return string.Equals(full, fullPath, StringComparison.OrdinalIgnoreCase);
    }
}
