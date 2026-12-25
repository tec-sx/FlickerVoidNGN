using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Assets.Characters;

namespace Straylight.Editor.Assets;

/// <summary>New character: the popover making a prototype character in the selected folder.</summary>
public sealed partial class AssetBrowserViewModel
{
    /// <summary>The New character popover while it is open; null otherwise.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusyInDrawer))]
    public partial NewCharacterViewModel? NewCharacter { get; private set; }

    /// <summary>Opens the New character popover over the selected folder.</summary>
    public void OpenNewCharacter()
    {
        Status = "";
        string folder = SelectedFolder?.Path ?? "";
        if (RefuseCode(folder) || NewCharacter is not null)
        {
            return;
        }

        NewCharacterViewModel popover = new(_content, folder);
        popover.Closed += path => CloseNewCharacter(popover, path);
        NewCharacter = popover;
    }

    private void CloseNewCharacter(NewCharacterViewModel popover, string? path)
    {
        if (NewCharacter != popover)
        {
            return;
        }

        NewCharacter = null;
        if (path is null)
        {
            return;
        }

        Status = $"{popover.FolderName}: new {popover.KindName}";
        SearchText = "";
        string folder = GetFolder(path);
        ReloadFiles(folder);
        SelectedAsset = Assets.FirstOrDefault(entry => entry.Path == path);
    }
}
