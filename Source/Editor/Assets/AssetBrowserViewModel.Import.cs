using System.ComponentModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Assets.Models;
using Straylight.Editor.Core.Menus;
using FlickerVoid.Tools.Builder.Formats;

namespace Straylight.Editor.Assets;

/// <summary>Importing files from outside the content folder and importing them again, through the import popup for models.</summary>
public sealed partial class AssetBrowserViewModel
{
    /// <summary>The import popup while models are imported or reimported; null otherwise.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanReimport), nameof(IsBusyInDrawer))]
    public partial ModelImportViewModel? ModelImport { get; private set; }

    /// <summary>Raised with the kind of file to import, for the view to let the person pick files of that kind.</summary>
    public event Action<AssetImport>? ImportRequested;

    /// <summary>Import's submenu: a choice for each kind of file the content build takes from outside.</summary>
    public IReadOnlyList<MenuChoice> ImportChoices { get; }

    /// <summary>Makes what draws the import popup's preview, or null where it can't be drawn; the popup lets it go as it closes.</summary>
    public Func<IModelPreview?>? ModelPreviews { get; set; }

    /// <summary>
    /// Whether the selected file can be imported again: a glTF model, whose import settings the popup shows (copied again first
    /// when it came from outside), or any file imported from outside the content folder; never while the popup is open.
    /// </summary>
    public bool CanReimport => ModelImport is null && SelectedAsset is { } asset && (IsModel(asset.Path) || _imports.Find(asset.Path) is not null);

    /// <summary>
    /// Copies files from outside the content folder into the selected folder and remembers where they came from; a file
    /// imported again from the same place replaces its copy, and another file with a taken name gets a free one. Models open
    /// the import popup, which keeps them or puts everything back.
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

        if (RefuseWhileImporting())
        {
            return;
        }

        List<ImportedFile> files = [];
        List<string> models = [];
        string? imported = null;
        foreach (string fullPath in fullPaths)
        {
            string fileName = Path.GetFileName(fullPath);
            string path = Combine(folder, fileName);
            string? source = _imports.Find(path);
            bool sameSource = source is not null && ContentManager.PathComparer.Equals(source, fullPath);
            byte[]? previous = null;
            if (Exists(path) && !sameSource)
            {
                string name = Path.GetFileNameWithoutExtension(fileName);
                string extension = Path.GetExtension(fileName);
                path = FindFreePath(folder, name, extension);
            }
            else if (sameSource)
            {
                previous = ReadContent(path);
            }

            byte[] bytes = File.ReadAllBytes(fullPath);
            _content.Write(path, bytes);
            _imports.Set(path, fullPath);
            string? previousSource = previous is null ? null : source;
            files.Add(new ImportedFile(path, previous, previousSource));
            if (IsModel(path))
            {
                models.Add(path);
            }

            imported = path;
        }

        SearchText = "";
        if (models.Count > 0)
        {
            OpenModelImport(files, models, folder, isReimport: false);
            return;
        }

        ReloadFiles(folder);
        SelectedAsset = Assets.FirstOrDefault(entry => entry.Path == imported);
    }

    /// <summary>
    /// Imports the selected file again: copies it again from where it was imported, after it changed there, and for a model opens
    /// the import popup with the settings chosen before, which keeps the new copy or puts the old one back.
    /// </summary>
    [RelayCommand]
    public void Reimport()
    {
        Status = "";
        if (!CanReimport || SelectedAsset is not { } asset)
        {
            return;
        }

        string? source = _imports.Find(asset.Path);
        List<ImportedFile> files = [];
        string gone = "";
        if (source is not null && File.Exists(source))
        {
            byte[]? previous = ReadContent(asset.Path);
            byte[] bytes = File.ReadAllBytes(source);
            _content.Write(asset.Path, bytes);
            files.Add(new ImportedFile(asset.Path, previous, source));
        }
        else if (source is not null)
        {
            gone = $"{asset.Name} can't be imported again: {source} is gone.";
        }

        if (!IsModel(asset.Path))
        {
            Status = gone.Length > 0 ? gone : $"Imported {asset.Name} again from {source}.";
            return;
        }

        string folder = GetFolder(asset.Path);
        OpenModelImport(files, [asset.Path], folder, isReimport: true);
        if (gone.Length > 0)
        {
            Status = gone;
        }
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

    /// <summary>Refuses to change the files while the popup holds the models it imports, which it may still put back.</summary>
    private bool RefuseWhileImporting()
    {
        if (ModelImport is null)
        {
            return false;
        }

        Status = "Import or cancel the models first.";
        return true;
    }

    /// <summary>Whether the file is a glTF model, which the import popup reads.</summary>
    private static bool IsModel(string path)
    {
        return path.EndsWith(".glb", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".gltf", StringComparison.OrdinalIgnoreCase);
    }

    private static void CollectContentFolders(AssetFolder folder, List<string> paths)
    {
        foreach (AssetFolder child in folder.Children)
        {
            paths.Add(child.Path);
            CollectContentFolders(child, paths);
        }
    }

    /// <summary>The file's bytes in the content as they are, from its source in a development build; null when there is none.</summary>
    private byte[]? ReadContent(string path)
    {
        string fullPath = _content.GetSourcePath(path);
        if (!File.Exists(fullPath))
        {
            return null;
        }

        return File.ReadAllBytes(fullPath);
    }

    /// <summary>What the watching content builder is doing, which the bottom strip and the import popup show.</summary>
    public ContentBuildViewModel Build { get; }

    private void HandleBuildChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(ContentBuildViewModel.Status))
        {
            ModelImport?.ShowBuild(Build.Status);
        }
    }

    /// <summary>Shows the folder with the first model selected under the popup on the models.</summary>
    private void OpenModelImport(List<ImportedFile> files, List<string> models, string folder, bool isReimport)
    {
        AssetFolder? shown = null;
        List<string> folders = [];
        foreach (AssetFolder root in Folders)
        {
            shown ??= FindFolder(root, folder);
            if (!FindCatalog(root.Path).IsCode)
            {
                folders.Add(root.Path);
                CollectContentFolders(root, folders);
            }
        }

        string folderName = shown?.Name ?? folder[(folder.LastIndexOf('/') + 1)..];
        ModelImportContext context = new(_content, _imports) { Folders = [.. folders.Where(static path => path.Length > 0)] };
        ModelImportViewModel popup = new(context, files, models, folderName, isReimport) { Preview = ModelPreviews?.Invoke() };
        popup.Closed += HandleModelImportClosed;
        popup.PropertyChanged += HandleModelImportChanged;
        popup.ShowBuild(Build.Status);
        ModelImport = popup;
        ReloadFiles(folder);
        SelectFolder(folder);
        SelectedAsset = Assets.FirstOrDefault(entry => entry.Path == models[0]);
    }

    /// <summary>The selected tile's model shows in the popup while it is importing.</summary>
    private void FollowSelectionInImport(AssetEntry? selected)
    {
        if (ModelImport is not { } popup || selected is null)
        {
            return;
        }

        ModelImportItemViewModel? item = popup.Items.FirstOrDefault(item => item.Path == selected.Path);
        if (item is not null)
        {
            popup.Selected = item;
        }
    }

    /// <summary>Marks the tiles of the models the popup imports.</summary>
    private IReadOnlyList<AssetEntry> MarkImporting(IReadOnlyList<AssetEntry> entries)
    {
        if (ModelImport is not { } popup)
        {
            return entries;
        }

        HashSet<string> paths = [.. popup.Items.Select(static item => item.Path)];
        List<AssetEntry> marked = [];
        foreach (AssetEntry entry in entries)
        {
            if (paths.Contains(entry.Path))
            {
                marked.Add(entry with { IsImporting = true });
            }
            else
            {
                marked.Add(entry);
            }
        }

        return marked;
    }

    private void HandleModelImportChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (ModelImport is not { } popup)
        {
            return;
        }

        // A model left out of the import is taken off its tile.
        if (args.PropertyName == nameof(ModelImportViewModel.Status))
        {
            FindAssets();
            return;
        }

        if (args.PropertyName == nameof(ModelImportViewModel.Selected) && popup.Selected is { } item && SelectedAsset?.Path != item.Path)
        {
            AssetEntry? tile = Assets.FirstOrDefault(entry => entry.Path == item.Path);
            if (tile is not null)
            {
                SelectedAsset = tile;
            }
        }
    }

    private void HandleModelImportClosed(bool confirmed)
    {
        if (ModelImport is not { } popup)
        {
            return;
        }

        popup.Closed -= HandleModelImportClosed;
        popup.PropertyChanged -= HandleModelImportChanged;
        if (popup.Preview is IDisposable preview)
        {
            preview.Dispose();
        }

        string? selected = popup.Selected?.Path;
        ModelImport = null;

        // The clips may be in a new folder, and a cancelled import's files are gone.
        Refresh();
        Status = confirmed ? popup.Done : "";
        SelectedAsset = Assets.FirstOrDefault(entry => entry.Path == selected);
    }
}
