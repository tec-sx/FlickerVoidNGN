using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Menus;

namespace Straylight.Editor.Assets;

/// <summary>Importing files from outside the content folder and importing them again.</summary>
public sealed partial class AssetBrowserViewModel
{
    /// <summary>Raised with the kind of file to import, for the view to let the person pick files of that kind.</summary>
    public event Action<AssetImport>? ImportRequested;

    /// <summary>Import's submenu: a choice for each kind of file the content build takes from outside.</summary>
    public IReadOnlyList<MenuChoice> ImportChoices { get; }

    /// <summary>Whether the selected file can be imported again: any file imported from outside the content folder.</summary>
    public bool CanReimport
    {
        get
        {
            if (SelectedAsset is null)
            {
                return false;
            }

            string? source = _imports.Find(SelectedAsset.Path);
            return source is not null;
        }
    }

    /// <summary>
    /// Copies files from outside the content folder into the selected folder and remembers where they came from; a file
    /// imported again from the same place replaces its copy, and another file with a taken name gets a free one. Models
    /// stay as copied; their import popup comes back with the character tools.
    /// </summary>
    public void Import(IReadOnlyList<string> fullPaths) => Import(fullPaths, SelectedFolder?.Path ?? "");

    /// <summary>Copies files from outside the content folder into the given folder, as <see cref="Import(IReadOnlyList{string})"/>.</summary>
    public void Import(IReadOnlyList<string> fullPaths, string folder)
    {
        Status = "";
        if (RefuseCode(folder))
        {
            return;
        }

        string? imported = null;
        foreach (string fullPath in fullPaths)
        {
            string fileName = Path.GetFileName(fullPath);
            string path = Combine(folder, fileName);
            string? source = _imports.Find(path);
            bool sameSource = source is not null && ContentManager.PathComparer.Equals(source, fullPath);
            if (Exists(path) && !sameSource)
            {
                string name = Path.GetFileNameWithoutExtension(fileName);
                string extension = Path.GetExtension(fileName);
                path = FindFreePath(folder, name, extension);
            }

            byte[] bytes = File.ReadAllBytes(fullPath);
            _content.Write(path, bytes);
            _imports.Set(path, fullPath);
            imported = path;
        }

        SearchText = "";
        FindAssets();
        SelectedAsset = Assets.FirstOrDefault(entry => entry.Path == imported);
    }

    /// <summary>Imports the selected file again: copies it again from where it was imported, after it changed there.</summary>
    [RelayCommand]
    public void Reimport()
    {
        Status = "";
        AssetEntry? asset = SelectedAsset;
        if (asset is null || !CanReimport)
        {
            return;
        }

        string? source = _imports.Find(asset.Path);
        if (source is null || !File.Exists(source))
        {
            Status = asset.Name + " can't be imported again: " + source + " is gone.";
            return;
        }

        byte[] bytes = File.ReadAllBytes(source);
        _content.Write(asset.Path, bytes);
        Status = "Imported " + asset.Name + " again from " + source + ".";
    }

    private List<MenuChoice> ListImports()
    {
        List<MenuChoice> choices = [];
        foreach (AssetImport import in AssetTypes.Imports)
        {
            choices.Add(new MenuChoice(import.Name, () => ImportRequested?.Invoke(import), Icon: import.Type.Icon));
        }

        return choices;
    }

    /// <summary>What the watching content builder is doing, which the bottom strip and the import popup show.</summary>
    public ContentBuildViewModel Build { get; }
}
